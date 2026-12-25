import { useState } from 'react';
import { factOrigins, parameterText, type Explanation } from './candidateFacts';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });

export function GenerationExplanation({ value, label }: { value: Explanation; label: (property: string) => string }) {
  const [slot, setSlot] = useState(value.candidates[0].slot);
  const row = value.candidates.find(item => item.slot === slot) ?? value.candidates[0];
  const used = [...new Set(row.facts.map(fact => fact.origin))].sort((a, b) => a - b);
  return <>
    <label>Candidato explicado<select value={row.slot} onChange={e => setSlot(Number(e.target.value))}>
      {value.candidates.map(item => <option key={item.slot} value={item.slot}>Candidato {item.slot + 1}</option>)}</select></label>
    <p className="muted">Os parâmetros são o que valia para o número na hora de gerar. Eles não dizem o que foi decisivo nem qual era a chance do resultado.</p>
    <ul>{used.map(origin => <li key={origin}><strong>{factOrigins[origin].title}:</strong> {factOrigins[origin].detail}</li>)}</ul>
    <div className="table-review generation-comparison" tabIndex={0} role="region" aria-label={`Valores do candidato ${row.slot + 1}`}><table>
      <thead><tr><th scope="col">Propriedade</th><th scope="col">Valor</th><th scope="col">Como foi definido</th><th scope="col">Parâmetros</th></tr></thead>
      <tbody>{row.facts.map(fact => <tr key={fact.property}><th scope="row">{label(fact.property)}</th><td>{number(fact.value)}</td>
        <td>{factOrigins[fact.origin].title}</td><td>{fact.parameters.map(item => parameterText(item, fact.property)).join(' · ') || (fact.origin === 0 ? 'o próprio valor' : 'nenhum')}</td></tr>)}</tbody>
    </table></div>
  </>;
}
