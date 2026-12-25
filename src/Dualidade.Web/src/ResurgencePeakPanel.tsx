import { useState } from 'react';
import { api } from './api';
import { matchesPeak, parsePeakWeights, peakPending, type PeakReading } from './resurgencePeak';

const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 2 });

// Só leitura, só para o mestre. O resultado some quando a campanha muda, porque já não descreve a ficha atual.
export function ResurgencePeakPanel({ campaign, revision, character, disabled }: { campaign: string; revision: number; character: string; disabled: boolean }) {
  const [weights, setWeights] = useState(() => attributes.map(() => ''));
  const [never, setNever] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [reading, setReading] = useState<PeakReading | null>(null);
  const parsed = parsePeakWeights(weights);
  const shown = reading?.campaignRevision === revision ? reading : null;
  async function read() {
    if (!parsed || !never || busy || disabled) return;
    setBusy(true); setError(''); setReading(null);
    try {
      const value = await api<PeakReading>(`/api/campaigns/${campaign}/characters/${character}/resurgence-peak-reading`, { expectedRevision: revision, neverUsedInCampaign: never, weights: parsed });
      if (!matchesPeak(value, character, revision, parsed)) throw new Error('A resposta não corresponde a esta ficha. Nada foi mostrado.');
      setReading(value);
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível calcular a prévia.'); }
    finally { setBusy(false); }
  }
  return <section aria-label="Prévia do ápice">
    <h4>Prévia do ápice</h4>
    <p className="muted">Mostra como a ficha ficaria no nível temporário do Ressurgimento. É só leitura: não ativa, não cura, não gasta a oportunidade e não muda a ficha. Naturais, perícias, maestrias e talentos ficam como estão.</p>
    <form onSubmit={e => { e.preventDefault(); void read(); }}>
      <fieldset disabled={disabled || busy}><legend>Para onde vão os pontos de atributo</legend>
        {attributes.map((name, index) => <label key={name}>Peso de {name}<input inputMode="numeric" maxLength={7} value={weights[index]}
          onChange={e => { setReading(null); setWeights(old => old.map((text, i) => i === index ? e.target.value : text)); }} /></label>)}
        <p className="muted">Digite os seis, de 0 a 1.000.000. Os pontos se dividem na proporção dos pesos; zero não recebe nenhum. Nenhum peso é suposto.</p>
        <label className="checkbox"><input type="checkbox" checked={never} onChange={e => { setReading(null); setNever(e.target.checked); }} />Confirmo que este personagem nunca usou o Ressurgimento nesta campanha, nem fora do sistema</label>
        <button type="submit" disabled={!parsed || !never}>{busy ? 'Calculando…' : 'Calcular prévia do ápice'}</button>
      </fieldset>
    </form>
    {error && <p className="error" role="alert">{error}</p>}
    {shown && <section aria-label="Resultado do ápice">
      <p role="status">Nível {shown.levelNow} para nível temporário {shown.levelAtPeak} ({shown.class === 1 ? 'Sobrenatural' : 'Marcial'}). Potencial {number(shown.potential)}. Nada foi ativado.</p>
      <table><thead><tr><th scope="col">Atributo</th><th scope="col">Natural</th><th scope="col">Investido</th><th scope="col">Valor</th><th scope="col">Modificador</th></tr></thead>
        <tbody>{shown.attributes.map(row => <tr key={row.kind}><th scope="row">{attributes[row.kind]}</th><td>{number(row.natural)}</td><td>{number(row.investedNow)} para {number(row.investedAtPeak)}</td><td>{number(row.valueNow)} para {number(row.valueAtPeak)}</td><td>{number(row.modifierNow)} para {number(row.modifierAtPeak)}</td></tr>)}</tbody></table>
      <dl><div><dt>HP máximo</dt><dd>{number(shown.hpMaximumNow)} para {number(shown.hpMaximumAtPeak)}</dd></div>
        <div><dt>Energy máxima no ápice</dt><dd>{number(shown.energyMaximumAtPeak)}, com {number(shown.protectedEnergy)} protegida do estoque de {number(shown.energyStock)}</dd></div>
        <div><dt>Integridade inicial (experimental)</dt><dd>{number(shown.experimentalIntegrity)}. O dano estrutural ainda não tem fórmula aprovada.</dd></div></dl>
      <p className="muted">HP e Energy são máximos do ápice, não valores restaurados.</p>
      <ul aria-label="O que a prévia não cobre">{shown.pending.map(code => <li key={code}>{peakPending[code] ?? `Pendência sem descrição: ${code}`}</li>)}</ul>
    </section>}
  </section>;
}
