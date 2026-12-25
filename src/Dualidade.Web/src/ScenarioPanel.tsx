import { useState } from 'react';
import { api } from './api';
import { equipmentPositions } from './equipmentSets';
import { matchesScenario, parseScenario, scenarioReasons, type Scenario, type ScenarioForm, type ScenarioWeapon } from './scenarioReading';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 2 });
const percent = (value: number) => value.toLocaleString('pt-BR', { style: 'percent' });
const reason = (code: string) => scenarioReasons[code] ?? `Sem conta para este caso (${code}).`;
const attack = (row: ScenarioWeapon) => row.expected === null ? reason(row.unavailable ?? '')
  : `acerta ${percent(row.hit!)}, crítico ${percent(row.critical!)}, dano dos dados de ${number(row.minimumDamage!)} a ${number(row.maximumDamage!)} antes de arredondar, média de ${number(row.expected)} por golpe contando os erros`
    + (row.expectedUpToHp === null ? '' : `, ou ${number(row.expectedUpToHp)} sem passar do HP digitado`);

// Só leitura. Quem usa dá uma chave por preparação: outra ficha integral, outro painel vazio.
export function ScenarioPanel({ path, seal, selection, candidates, disabled }: { path: string; seal: string; selection: object; disabled: boolean;
  candidates: { slot: number; name: string; equipment?: { items: { modelId: string; version: string; placement: number }[] } }[] }) {
  const [form, setForm] = useState<ScenarioForm>({ defense: '', hp: '', attack: '' });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [reading, setReading] = useState<Scenario | null>(null);
  const change = (part: Partial<ScenarioForm>) => { setReading(null); setError(''); setForm(old => ({ ...old, ...part })); };
  async function read() {
    if (busy || disabled) return;
    const scenario = parseScenario(form); setReading(null);
    if (typeof scenario === 'string') { setError(scenario); return; }
    setBusy(true); setError('');
    try {
      const value = await api<Scenario>(`${path}/starter-scenario`, { seal, selection, scenario });
      if (!matchesScenario(value, seal, scenario, candidates)) throw new Error('A resposta não corresponde a estas fichas. Nada foi mostrado.');
      setReading(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível fazer as contas.'); }
    finally { setBusy(false); }
  }
  return <section aria-label="Contas de combate"><h5>Contas de combate (opcional)</h5>
    <p className="muted">Mostra como estas fichas se sairiam em um golpe, com as mesmas contas do combate. É só leitura: não rola dado, não dá nota, não ordena ninguém e não muda o que será criado. Todos os números são seus; nenhum é suposto.</p>
    <form onSubmit={e => { e.preventDefault(); void read(); }}><fieldset disabled={busy || disabled}><legend>Contra o quê</legend>
      <label>Defesa do alvo<input inputMode="numeric" maxLength={7} value={form.defense} onChange={e => change({ defense: e.target.value })} /></label>
      <label>HP atual do alvo (opcional)<input inputMode="numeric" maxLength={7} value={form.hp} onChange={e => change({ hp: e.target.value })} /></label>
      <label>Bônus total de quem ataca o NPC<input maxLength={8} value={form.attack} onChange={e => change({ attack: e.target.value })} /></label>
      <button type="submit">{busy ? 'Calculando…' : 'Fazer as contas'}</button>
    </fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {reading && <div role="group" aria-label="Resultado das contas">
      {reading.candidates.map(({ slot, name, report }) => <article key={slot} aria-label={`Contas do candidato ${slot + 1}`}>
        <h6>{name}</h6><p>HP máximo {number(report.hpMaximum)} · Movimento {number(report.movementMetres)} m, antes da carga</p>
        {report.weapons?.length === 0 && <p>Sem arma nas mãos: não há golpe para calcular.</p>}
        {!!report.weapons?.length && <ul aria-label="Ataque">{report.weapons.map(row => <li key={JSON.stringify([row.modelId, row.version, row.placement, row.attribute])}>
          {row.name} ({equipmentPositions[row.placement]}, {attributes[row.attribute]}): {attack(row)}.{row.needsAmmunition && ' Precisa de munição, que não foi conferida.'}</li>)}</ul>}
        {report.defenses ? <ul aria-label="Defesa">
          <li>Parado: {number(report.defenses.passive)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.passive)} dos golpes`}</li>
          <li>Esquiva: {number(report.defenses.dodge)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.dodge)}`}</li>
          <li>Aparo: {number(report.defenses.parry)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.parry)}`}. Exige postura e contra-ataque definido</li>
          <li>Bloqueio: {report.defenses.block === null ? 'sem conta, porque o bônus do escudo vem do perfil de combate' : number(report.defenses.block)}. Bloquear reduz o dano, não evita o golpe</li>
        </ul> : <p>{reason(report.defensesUnavailable ?? '')}</p>}
      </article>)}
      <p className="muted">Um golpe com crítico comum, sem Crimson, alvo ao alcance, sem condição, Eco, Vox, resistência, armadura do alvo, cobertura ou bônus do perfil de combate. A média não prevê um combate inteiro.</p>
    </div>}
  </section>;
}
