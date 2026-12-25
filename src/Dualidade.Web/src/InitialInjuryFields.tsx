import { maximumInjuries, type InitialInjury } from './generationReview';

// D09-117. Só o que o mestre escreve: sem sorteio, lista pronta ou penalidade sugerida.
export function InitialInjuryFields({ slot, injuries, disabled, onChange }: { slot: number; injuries: InitialInjury[]; disabled: boolean; onChange: (injuries: InitialInjury[]) => void }) {
  const change = (index: number, part: Partial<InitialInjury>) => onChange(injuries.map((row, i) => i === index ? { ...row, ...part } : row));
  return <>
    {injuries.map((row, index) => { const name = `${index + 1} do candidato ${slot + 1}`; return <fieldset key={index} disabled={disabled}><legend>Lesão inicial {name}</legend>
      <label>Região da lesão {name}<input maxLength={100} value={row.region} onChange={e => change(index, { region: e.target.value })} /></label>
      <label>Condição da lesão {name}<input maxLength={300} value={row.condition} onChange={e => change(index, { condition: e.target.value })} /></label>
      <label>Fonte da lesão {name}<input maxLength={300} value={row.source} onChange={e => change(index, { source: e.target.value })} /></label>
      <label className="checkbox"><input type="checkbox" checked={!!row.neurological} onChange={e => change(index, { neurological: e.target.checked })} />Lesão {name} é neurológica</label>
      <button type="button" onClick={() => onChange(injuries.filter((_, i) => i !== index))}>Remover lesão {name}</button>
    </fieldset>; })}
    <button type="button" disabled={disabled || injuries.length >= maximumInjuries} onClick={() => onChange([...injuries, { region: '', condition: '', source: '' }])}>Adicionar lesão ao candidato {slot + 1}</button>
    <p className="muted">A lesão vai para o registro da ficha como você descrever. Ela não tira HP nem aplica penalidade sozinha, e déficit de HP não cria lesão. Classificação para regeneração continua sendo feita na ficha.</p>
  </>;
}
