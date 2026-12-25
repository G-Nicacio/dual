import type { QuickPreview } from './generationReview';
import { potentialOdds, stockOdds, type QuickOdds, type StockOdds } from './generationStatistics';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
const percent = (value: number) => `${(100 * value).toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`;

export function GenerationOddsTable({ odds, preview }: { odds: QuickOdds; preview?: QuickPreview }) {
  return <>
    {odds.potentials.length > 0 && <><h4>Potencial</h4><PotentialOddsTable odds={odds} preview={preview} /></>}
    {odds.stock && <><h4>Estoque verdadeiro</h4><StockOddsTable stock={odds.stock} preview={preview} /></>}
  </>;
}

function StockOddsTable({ stock, preview }: { stock: StockOdds; preview?: QuickPreview }) {
  const { rows, values, generated, measured } = stockOdds(stock, preview);
  return <>
    <div className="table-review" tabIndex={0} role="region" aria-label="Probabilidades do estoque"><table>
      <thead><tr><th scope="col">Faixa de estoque</th><th scope="col">Pedida (de {number(values)} valores)</th><th scope="col">Efetiva</th>
        {preview && <th scope="col">Observada (de {measured} sorteados)</th>}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.lower}><th scope="row">{row.lower === row.upper ? number(row.lower) : `${number(row.lower)} a ${number(row.upper)}`}</th>
        <td>{number(row.count)} · {percent(row.requestedShare)}</td>
        <td>{row.effectiveShare === null ? 'não calculada' : percent(row.effectiveShare)}</td>
        {preview && <td>{row.observed === null ? 'sem dado' : `${row.observed} · ${percent(row.observed / measured)}`}</td>}</tr>)}</tbody>
    </table></div>
    {stock.status === 0 && <p>O estoque é sorteado em separado do Potencial, e nenhum limite desta receita o restringe. Por isso a efetiva é igual à pedida.</p>}
    {stock.status === 1 && <p role="status">A efetiva não foi calculada: os limites pedidos não deixam gerar ninguém, seja qual for o estoque.</p>}
    {stock.status === 2 && <p role="status">A efetiva não foi calculada: o resultado depende do plano ou do sorteio de cada candidato.</p>}
    {preview && generated !== measured && <p role="status">{generated - measured} de {generated} candidatos sem estoque registrado, fora da conta.</p>}
    <p className="muted">Cada número inteiro da faixa pedida tem a mesma chance: 1 em {number(values)}. As faixas da tabela só dividem os valores para leitura; não são categorias do sistema.</p>
  </>;
}

function PotentialOddsTable({ odds, preview }: { odds: QuickOdds; preview?: QuickPreview }) {
  const { rows, requested, feasible, generated, measured } = potentialOdds(odds, preview);
  const excluded = rows.some(row => row.status === 1);
  return <>
    <div className="table-review" tabIndex={0} role="region" aria-label="Probabilidades do Potencial"><table>
      <thead><tr><th scope="col">Potencial</th><th scope="col">Pedida (peso de {number(requested)})</th>
        <th scope="col">Efetiva{feasible !== null && feasible > 0 && ` (peso de ${number(feasible)})`}</th>
        {preview && <th scope="col">Observada (de {measured} sorteados)</th>}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.potential}><th scope="row">{number(row.potential)}</th>
        <td>{row.weight} · {percent(row.requestedShare)}</td>
        <td>{row.status === 1 ? 'excluído pelos limites' : row.effectiveShare === null ? 'não calculada' : `${row.weight} · ${percent(row.effectiveShare)}`}</td>
        {preview && <td>{row.observed === null ? 'sem dado' : `${row.observed} · ${percent(row.observed / measured)}`}</td>}</tr>)}</tbody>
    </table></div>
    {feasible === 0 && <p role="status">Nenhum dos Potenciais pedidos cabe nos limites: esta receita não gera ninguém.</p>}
    {excluded && feasible !== 0 && <p role="status">A efetiva vale para as gerações aceitas. O sorteio não desvia do que foi excluído: se um Potencial excluído sair para qualquer candidato, a geração inteira é recusada.</p>}
    {feasible === null && <p role="status">A efetiva não foi calculada: em pelo menos um Potencial, o resultado depende do plano ou do sorteio de cada candidato.</p>}
    {preview && generated !== measured && <p role="status">{generated - measured} de {generated} candidatos sem Potencial registrado, fora da conta.</p>}
    <p className="muted">Pedida e efetiva são exatas, por candidato. {preview ? 'Observada conta todos os gerados nesta população, inclusive os descartados; em lotes pequenos ela se afasta bastante da efetiva.' : 'Nada foi gerado por esta consulta.'}</p>
  </>;
}
