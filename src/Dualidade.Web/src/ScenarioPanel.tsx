import { useState } from 'react';
import { api } from './api';
import { equipmentPositions } from './equipmentSets';
import { opponentScenario, validOpponent, type ReferenceOpponent } from './powerReading';
import { matchesScenario, maximumTurns, parseScenario, scenarioReasons, type Scenario, type ScenarioEnergy, type ScenarioForm, type ScenarioWeapon } from './scenarioReading';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 2 });
const percent = (value: number) => value.toLocaleString('pt-BR', { style: 'percent' });
const reason = (code: string) => scenarioReasons[code] ?? `Sem conta para este caso (${code}).`;
const attack = (row: ScenarioWeapon) => row.expected === null ? reason(row.unavailable ?? '')
  : `acerta ${percent(row.hit!)}, crítico ${percent(row.critical!)}, dano dos dados de ${number(row.minimumDamage!)} a ${number(row.maximumDamage!)} antes de arredondar, média de ${number(row.expected)} por golpe contando os erros`
    + (row.expectedUpToHp === null ? '' : `, ou ${number(row.expectedUpToHp)} sem passar do HP digitado`);

const turnsOf = (count: number) => count === 1 ? '1 turno' : `${count} turnos`;
const lasting = ({ horizon }: ScenarioWeapon, count: number) => horizon === undefined ? '' : ` Em ${turnsOf(count)}, com um golpe por turno: ${number(horizon.expected)} de dano médio somado`
  + (horizon.down ? `. Chance de já ter derrubado, turno a turno: ${horizon.down.map((value, index) => `${index + 1}º ${percent(value)}`).join(', ')}.` : horizon.downUnavailable ? `. Sem chance de derrubar: ${reason(horizon.downUnavailable)}` : '.');
const energyStop = (energy: ScenarioEnergy, count: number) => energy.stop === null ? `Aguenta os ${turnsOf(count)}.`
  : `${energy.turns.length ? `Aguenta ${turnsOf(energy.turns.length)}` : 'Não aguenta nenhum turno'}. No ${energy.turns.length + 1}º, ${reason(energy.stop)}`;

// Só leitura. Quem usa dá uma chave por preparação: outra ficha integral, outro painel vazio.
export function ScenarioPanel({ path, seal, selection, candidates, disabled }: { path: string; seal: string; selection: object; disabled: boolean;
  candidates: { slot: number; name: string; equipment?: { items: { modelId: string; version: string; placement: number }[] } }[] }) {
  const [form, setForm] = useState<ScenarioForm>({ defense: '', hp: '', attack: '', turns: '', cost: '', upkeep: '', vox: false });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [reading, setReading] = useState<Scenario | null>(null);
  const change = (part: Partial<ScenarioForm>) => { setReading(null); setError(''); setForm(old => ({ ...old, ...part })); };
  const [level, setLevel] = useState(''), [potential, setPotential] = useState('1'), [filled, setFilled] = useState('');
  // Oponente de referência (D09-129): quem gasta os pontos do nível por igual, sem equipamento. Só preenche os campos, que continuam editáveis.
  async function fill() {
    if (busy || disabled) return;
    setFilled(''); setError('');
    const asked = { level: Number(level), potential: Number(potential.replace(',', '.')), energyStock: 0 };
    if (!/^\d{1,2}$/.test(level.trim()) || asked.level < 1 || asked.level > 10 || !(asked.potential >= .1 && asked.potential <= 10)) { setError('O oponente de referência vai do nível 1 ao 10, com Potencial de 0,1 a 10.'); return; }
    setBusy(true);
    try {
      const value = await api<ReferenceOpponent>('/api/generation/reference-opponent', asked);
      if (value.level !== asked.level || value.potential !== asked.potential || !validOpponent(value)) throw new Error('A resposta não corresponde ao oponente pedido. Nada foi preenchido.');
      change(opponentScenario(value));
      setFilled(`Preenchido com um oponente de nível ${value.level} e Potencial ${number(value.potential)}: parado ${number(value.passive)}, esquiva ${number(value.dodge)}, bloqueio ${number(value.block)}. A defesa usada é a maior entre parado e esquiva.`);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível preencher.'); }
    finally { setBusy(false); }
  }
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
    <p className="muted">Mostra como estas fichas se sairiam em um golpe, com as mesmas contas do combate. É só leitura: não rola dado, não dá nota, não ordena ninguém e não muda o que será criado. Digite os números, ou parta de um oponente de referência e ajuste.</p>
    <fieldset disabled={busy || disabled}><legend>Partir de um oponente de referência (opcional)</legend><div className="actions">
      <label>Nível do oponente<input inputMode="numeric" maxLength={2} value={level} onChange={e => setLevel(e.target.value)} /></label>
      <label>Potencial do oponente<input inputMode="decimal" maxLength={5} value={potential} onChange={e => setPotential(e.target.value)} /></label>
      <button type="button" onClick={() => void fill()}>Preencher os campos</button></div>
      <p className="muted">É uma ficha do nível pedido com os pontos divididos por igual, sem equipamento. Serve de régua, não de inimigo típico.</p>
      <p className="muted" role="status">{filled}</p></fieldset>
    <form onSubmit={e => { e.preventDefault(); void read(); }}><fieldset disabled={busy || disabled}><legend>Contra o quê</legend>
      <label>Defesa do alvo<input inputMode="numeric" maxLength={7} value={form.defense} onChange={e => change({ defense: e.target.value })} /></label>
      <label>HP atual do alvo (opcional)<input inputMode="numeric" maxLength={7} value={form.hp} onChange={e => change({ hp: e.target.value })} /></label>
      <label>Bônus total de quem ataca o NPC<input maxLength={8} value={form.attack} onChange={e => change({ attack: e.target.value })} /></label>
      <label>Turnos seguidos (opcional, até {maximumTurns})<input inputMode="numeric" maxLength={2} value={form.turns} onChange={e => change({ turns: e.target.value })} /></label>
      <label>Custo de Energy por turno (opcional)<input inputMode="numeric" maxLength={7} value={form.cost} onChange={e => change({ cost: e.target.value })} /></label>
      <label>Manutenção por turno, a partir do segundo (opcional)<input inputMode="numeric" maxLength={7} value={form.upkeep} onChange={e => change({ upkeep: e.target.value })} /></label>
      <label><input type="checkbox" checked={form.vox} onChange={e => change({ vox: e.target.checked })} />Esse custo é de Vox</label>
      <button type="submit">{busy ? 'Calculando…' : 'Fazer as contas'}</button>
    </fieldset></form>
    {error && <p className="error" role="alert">{error}</p>}
    {reading && <div role="group" aria-label="Resultado das contas">
      {reading.candidates.map(({ slot, name, report }) => <article key={slot} aria-label={`Contas do candidato ${slot + 1}`}>
        <h6>{name}</h6><p>HP máximo {number(report.hpMaximum)} · Movimento {number(report.movementMetres)} m, antes da carga</p>
        {report.weapons?.length === 0 && <p>Sem arma nas mãos: não há golpe para calcular.</p>}
        {!!report.weapons?.length && <ul aria-label="Ataque">{report.weapons.map(row => <li key={JSON.stringify([row.modelId, row.version, row.placement, row.attribute])}>
          {row.name} ({equipmentPositions[row.placement]}, {attributes[row.attribute]}): {attack(row)}.{lasting(row, reading.scenario.horizon?.turns ?? 1)}{row.needsAmmunition && ' Precisa de munição, que não foi conferida.'}</li>)}</ul>}
        {report.defenses ? <ul aria-label="Defesa">
          <li>Parado: {number(report.defenses.passive)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.passive)} dos golpes`}</li>
          <li>Esquiva: {number(report.defenses.dodge)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.dodge)}`}</li>
          <li>Aparo: {number(report.defenses.parry)}{report.defenses.evasion && `, escapa de ${percent(report.defenses.evasion.parry)}`}. Exige postura e contra-ataque definido</li>
          <li>Bloqueio: {report.defenses.block === null ? 'sem conta, porque o bônus do escudo no combate não foi informado na peça' : number(report.defenses.block)}. Bloquear reduz o dano, não evita o golpe</li>
        </ul> : <p>{reason(report.defensesUnavailable ?? '')}</p>}
        {report.energy && <><p>Energy: começa com {report.energy.start === null ? 'valor não registrado' : number(report.energy.start)}. {energyStop(report.energy, reading.scenario.horizon!.turns)}</p>
          {report.energy.turns.length > 0 && <ul aria-label="Energy por turno">{report.energy.turns.map(row => <li key={row.turn}>{row.turn}º turno: gasta {number(row.cost)}{row.maintenance > 0 && ` + ${number(row.maintenance)} de manutenção`}, sobra {number(row.balance)}</li>)}</ul>}</>}
      </article>)}
      <p className="muted">Um golpe com crítico comum, sem Crimson, alvo ao alcance, sem condição, Eco, Vox, resistência, armadura do alvo, cobertura ou bônus do perfil de combate. A média não prevê um combate inteiro. Nos vários turnos, o alvo não se cura nem muda de defesa. Os custos digitados são os de referência: a conta aplica o Controle e a sobrecarga desta ficha, repetindo sempre a mesma capacidade.</p>
    </div>}
  </section>;
}
