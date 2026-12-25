import { useState } from 'react';
import { alternativeCounts, type Alternative, type AlternativeComparison } from './generationAlternatives';
import type { ReviewRow } from './generationReview';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
const change = (value: number, current: number) => value === current ? '' : ` (${value > current ? '+' : '−'}${number(Math.abs(value - current))})`;
export type AlternativeProposal = { slot: number; options: Alternative[]; comparison: AlternativeComparison };

export function GenerationAlternatives({ rows, slot, count, disabled, proposal, label, onSlot, onCount, onCompare, onChoose, onDiscard }: {
  rows: ReviewRow[]; slot: string; count: number; disabled: boolean; proposal: AlternativeProposal | null; label: (property: string) => string;
  onSlot: (slot: string) => void; onCount: (count: number) => void; onCompare: () => void; onChoose: (index: number) => void; onDiscard: () => void;
}) {
  const [all, setAll] = useState(false);
  const active = rows.filter(row => !row.discarded);
  const shown = proposal?.comparison.rows.filter(row => all || row.differs) ?? [];
  return <details><summary>Comparar alternativas do mesmo candidato</summary>
    <p className="muted">Sorteia versões de um único candidato, com as categorias e travas marcadas acima. Genética, valores naturais, nome, descrição e origem são os mesmos em todas. Nada muda até você escolher, e os outros candidatos não são afetados.</p>
    <label>Candidato a comparar<select value={active.some(row => String(row.slot) === slot) ? slot : ''} onChange={e => onSlot(e.target.value)}>
      <option value="">Escolha um candidato</option>
      {active.map(row => <option key={row.slot} value={row.slot}>Candidato {row.slot + 1}{row.identity?.name && ` · ${row.identity.name}`}</option>)}
    </select></label>
    <label>Quantas alternativas<select value={count} onChange={e => onCount(Number(e.target.value))}>{alternativeCounts.map(n => <option key={n} value={n}>{n}</option>)}</select></label>
    <p className="muted">Usa a seed de regeneração e as seguintes, uma para cada alternativa.</p>
    <button type="button" disabled={disabled || !active.some(row => String(row.slot) === slot)} onClick={onCompare}>Comparar sem aplicar</button>
    {proposal && <section aria-label="Alternativas do mesmo candidato">
      <p role="status">{proposal.options.length} alternativas do candidato {proposal.slot + 1}. A versão atual ainda não mudou.</p>
      <p className="muted">As colunas seguem a ordem das seeds, não uma classificação. A diferença entre parênteses é em relação à versão atual; valor maior não quer dizer melhor. Talentos, equipamento e Índice de Poder não são comparados aqui: seguem desconhecidos nesta prévia.</p>
      {proposal.comparison.sameAs.map((same, i) => same !== null && <p key={i}>A alternativa {i + 1} saiu igual à {same === 0 ? 'versão atual' : `alternativa ${same}`}.</p>)}
      <label className="checkbox"><input type="checkbox" checked={all} onChange={e => setAll(e.target.checked)} />Mostrar também o que não muda</label>
      {shown.length === 0 ? <p>Nenhuma diferença numérica entre as versões.</p> :
        <div className="table-review generation-alternatives" tabIndex={0} role="region" aria-label="Comparação das alternativas"><table>
          <caption>Versões do candidato {proposal.slot + 1}</caption>
          <thead><tr><th scope="col">Propriedade</th><th scope="col">Atual</th>{proposal.options.map((option, i) => <th key={option.seed} scope="col">Alternativa {i + 1} (seed {option.seed})</th>)}</tr></thead>
          <tbody>{shown.map(row => <tr key={row.property}><th scope="row">{label(row.property)}</th>
            {row.values.map((value, i) => <td key={i}>{value === null ? 'desconhecido' : `${number(value)}${i && row.values[0] !== null ? change(value, row.values[0]) : ''}`}</td>)}</tr>)}</tbody>
        </table></div>}
      <div className="actions">
        {proposal.options.map((option, i) => <button key={option.seed} type="button" disabled={disabled} onClick={() => onChoose(i)}>Ficar com a alternativa {i + 1}</button>)}
        <button type="button" onClick={onDiscard}>Manter a versão atual</button>
      </div>
    </section>}
  </details>;
}
