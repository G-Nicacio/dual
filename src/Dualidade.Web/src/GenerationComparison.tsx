import { useState } from 'react';
import { compareCandidates, comparisonLimit, type ComparisonRow } from './candidateComparison';
import type { QuickPreview, ReviewRow } from './generationReview';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
const groups = [
  { id: 'defined', title: 'Definido nesta prévia', scope: 'Sorteado, escolhido ou concedido para cada candidato. É a prévia, não a ficha confirmada.' },
  { id: 'projection', title: 'Projeção preliminar', scope: 'Calculada só com o que está definido acima, sem talentos, equipamento, capacidades ou déficit inicial. Pode mudar na ficha integral.' },
] as const;

export function GenerationComparison({ preview, selected, label }: { preview: QuickPreview; selected: ReviewRow[]; label: (property: string) => string }) {
  const [all, setAll] = useState(false);
  const comparison = compareCandidates(preview, selected);
  const name = (slot: number) => selected.find(row => row.slot === slot)?.identity?.name.trim();
  const line = (row: ComparisonRow) => <tr key={row.property}><th scope="row">{label(row.property)}</th>
    {row.cells.map((cell, i) => <td key={i}>{cell.value === null ? 'desconhecido' : row.property === 'resource:control' ? `${number(cell.value * 100)}%` : number(cell.value)}{cell.note && ` (${cell.note})`}</td>)}</tr>;
  return <details><summary>Comparar selecionados lado a lado</summary>
    {!comparison ? <p>Selecione de 2 a {comparisonLimit} candidatos para comparar. Selecionados agora: {selected.length}.</p> : <>
      <p className="muted">As colunas seguem a ordem dos candidatos, não uma classificação; valor maior não quer dizer melhor. Olhar não muda seleção, travas nem fichas.</p>
      <label className="checkbox"><input type="checkbox" checked={all} onChange={e => setAll(e.target.checked)} />Mostrar também o que é igual em todos</label>
      {groups.map(({ id, title, scope }) => {
        const shown = comparison[id].filter(row => all || row.differs);
        return <section key={id} aria-label={title}><h4>{title}</h4><p className="muted">{scope}</p>
          {shown.length === 0 ? <p>Nada difere entre os selecionados.</p> :
            <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label={`Selecionados: ${title.toLowerCase()}`}><table>
              <thead><tr><th scope="col">Propriedade</th>{comparison.slots.map(slot => <th key={slot} scope="col">Candidato {slot + 1}{name(slot) && ` · ${name(slot)}`}</th>)}</tr></thead>
              <tbody>{shown.map(line)}</tbody>
            </table></div>}
        </section>;
      })}
    </>}
  </details>;
}
