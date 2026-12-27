import { aptitudeFactors, aptitudes, defaultWeights, masteryLabel, type AptitudeChoice, type AptitudeForm } from './aptitude';

export function AptitudeWeights({ weights, onChange }: { weights: string[]; onChange: (next: string[]) => void }) {
  return <fieldset><legend>Chance de cada aptidão, em %</legend>
    <div className="sheet-grid">{aptitudes.map((name, i) => <label key={name}>{name} ({aptitudeFactors[i].toLocaleString('pt-BR')}×)<input inputMode="decimal" value={weights[i]} onChange={e => onChange(weights.map((w, j) => j === i ? e.target.value : w))} /></label>)}</div>
    <button type="button" onClick={() => onChange(defaultWeights)}>Voltar à distribuição padrão</button></fieldset>;
}
export function AptitudePanel({ form, problem, disabled, onChange }: { form: AptitudeForm; problem: string; disabled: boolean; onChange: (next: AptitudeForm) => void }) {
  return <details><summary>Aptidões de aprendizado</summary><fieldset disabled={disabled}>
    <label className="checkbox"><input type="checkbox" checked={form.on} onChange={e => onChange({ ...form, on: e.target.checked })} />Sortear as aptidões destes NPCs</label>
    {form.on && <AptitudeWeights weights={form.weights} onChange={weights => onChange({ ...form, weights })} />}</fieldset>
    {problem && <p role="alert">{problem}</p>}
    <p className="muted">Cada maestria é sorteada uma vez, e só o mestre vê. Sem sorteio, a ficha nasce sem aptidão e você registra depois.</p>
  </details>;
}
export function AptitudePlanView({ rows, names }: { rows: AptitudeChoice[]; names: { id: string; name: string }[] }) {
  return <details><summary>Aptidões sorteadas ({rows.length})</summary><ul>{rows.map(r => <li key={r.masteryId}>{masteryLabel(names, r.masteryId)}: {aptitudes[r.aptitude]}</li>)}</ul></details>;
}
