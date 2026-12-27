import type { ReactNode } from 'react';
import { extremeCount, extremeStatusText } from './extreme';
import type { QuickPreview } from './generationReview';
import { stockText } from './stockCurve';
import { chanceText, exclusionText, levelOdds, potentialOdds, skillOdds, stockOdds, type LevelOdds, type QuickOdds, type SkillOdds, type StockOdds } from './generationStatistics';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
const decimal = (value: number) => value > 0 && value < .01 ? 'menos de 0,01' : value.toLocaleString('pt-BR', { maximumFractionDigits: 2 });
const percent = (value: number) => `${(100 * value).toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`;

export function GenerationOddsTable({ odds, preview, skillNames, sample }: { odds: QuickOdds; preview?: QuickPreview; skillNames: Record<string, string>; sample?: ReactNode }) {
  return <>
    {odds.levels && <><h4>Nível</h4><LevelOddsTable levels={odds.levels} preview={preview} /></>}
    {odds.potentials.length > 0 && <><h4>Potencial</h4><PotentialOddsTable odds={odds} preview={preview} /></>}
    {odds.stock && <><h4>Estoque verdadeiro</h4><StockOddsTable stock={odds.stock} preview={preview} /></>}
    <h4>Perícias</h4><SkillOddsTable odds={odds.skills} drawnLevel={!!odds.levels} preview={preview} names={skillNames} />
    {odds.extreme && <><h4>Especialização extrema</h4>
      <p>Pedida: {number(odds.extreme.percent)}% por candidato. Efetiva: {extremeStatusText(odds.extreme)}</p>
      {preview && <p>Observada neste lote: saiu em {extremeCount(preview.candidates).drawn} de {preview.candidates.length}, cumprida em {extremeCount(preview.candidates).met}. Trava posta depois em um candidato pode impedir o evento nele, e isso não entra na efetiva.</p>}</>}
    <h4>Atributos e maestrias</h4>
    <p>Não há chance calculada para os atributos. Com variabilidade zero nada é sorteado: a mesma receita, o mesmo nível e o mesmo Potencial dão a mesma divisão. Acima de zero, os seis pesos variam juntos e os pontos são arredondados em conjunto, sem conta exata disponível aqui.</p>
    <p>As maestrias também não são sorteadas na primeira geração. A prioridade muda a divisão, não uma chance.</p>
    {sample}
  </>;
}

function SkillOddsTable({ odds, drawnLevel, preview, names }: { odds: SkillOdds; drawnLevel: boolean; preview?: QuickPreview; names: Record<string, string> }) {
  if (odds.status !== 0) return <p role="status">{odds.status === 1 ? 'As chances não foram calculadas: os limites pedidos não deixam gerar ninguém.'
    : drawnLevel ? 'As chances não foram calculadas: o nível é sorteado, e cada nível tem outro número de pontos de perícia. Com nível fixo, a conta aparece.'
    : 'As chances não foram calculadas: a receita tem plano por candidato ou resultado que depende de cada um.'}</p>;
  const { rows, generated, measured, chosen } = skillOdds(odds, preview);
  return <>
    <div className="table-review" tabIndex={0} role="region" aria-label="Probabilidades das perícias"><table>
      <thead><tr><th scope="col">Perícia</th><th scope="col">Peso · chance no 1º ponto sorteado</th><th scope="col">1 ponto ou mais</th>
        <th scope="col">No máximo</th><th scope="col">Média teórica</th>
        {preview && <><th scope="col">Observada com 1 ou mais (de {measured})</th><th scope="col" style={{ whiteSpace: 'nowrap' }}>Média observada</th></>}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.id}><th scope="row" style={{ whiteSpace: 'nowrap' }}>{names[row.id] ?? row.id}</th>
        {row.maximum === 0 ? <td colSpan={4}>excluída ou limitada a zero</td> : <><td>{number(row.weight)} · {row.firstPoint !== null ? chanceText(row.firstPoint) : odds.drawnPoints ? 'já no máximo' : 'sem sorteio'}</td><td>{chanceText(row.atLeastOne)}</td>
          <td>{chanceText(row.atMaximum)} ({row.maximum})</td><td>{decimal(row.mean)}</td></>}
        {preview && <><td>{row.observedAtLeastOne === null ? 'sem dado' : `${row.observedAtLeastOne} · ${percent(row.observedAtLeastOne / row.measured)}`}</td>
          <td>{row.observedMean === null ? 'sem dado' : decimal(row.observedMean)}</td></>}</tr>)}</tbody>
    </table></div>
    <p>O peso não é a chance final. Cada ponto é sorteado em separado, e a perícia que chega ao máximo, entre parênteses, sai do sorteio. As chances são teóricas e aproximadas: fórmula com cálculo numérico, sem simulação.</p>
    {odds.drawnPoints === 0 ? <p role="status">Nenhum ponto de perícia é sorteado: os mínimos pedidos já gastam o orçamento inteiro.</p>
      : <p>{odds.drawnPoints === 1 ? '1 ponto é sorteado' : `${number(odds.drawnPoints)} pontos são sorteados`} por ficha; mínimos pedidos entram antes.</p>}
    {preview && <p role="note">A observada descreve só esta população. Regenerar perícias ou escolher alternativas é seleção sua, não amostra neutra: não use como estimativa da chance.{chosen > 0 && ` Aqui, ${chosen} de ${generated} candidatos passaram por isso.`}</p>}
    {preview && generated !== measured && <p role="status">{generated - measured} de {generated} candidatos com perícias fixadas à mão, fora da observada.</p>}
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
    <p className="muted">{stock.curve !== undefined || stock.mixture ? `Sorteio ${stockText(stock)}. A área de cada faixa da tabela é a chance dela, e o sorteado é arredondado para inteiro.`
      : stock.mode === undefined ? `Cada número inteiro da faixa pedida tem a mesma chance: 1 em ${number(values)}.`
      : `Sorteio triangular: valores perto de ${number(stock.mode)} saem mais, e os das pontas, menos. O sorteado é arredondado para inteiro.`} As faixas da tabela só dividem os valores para leitura; não são categorias do sistema.</p>
  </>;
}

function LevelOddsTable({ levels, preview }: { levels: LevelOdds[]; preview?: QuickPreview }) {
  const { rows, requested, feasible, generated, measured } = levelOdds(levels, preview);
  return <>
    <div className="table-review" tabIndex={0} role="region" aria-label="Probabilidades do nível"><table>
      <thead><tr><th scope="col">Nível</th><th scope="col">Pedida (peso de {number(requested)})</th>
        <th scope="col">Efetiva{feasible !== null && feasible > 0 && ` (peso de ${number(feasible)})`}</th>
        {preview && <th scope="col">Observada (de {measured} sorteados)</th>}</tr></thead>
      <tbody>{rows.map(row => <tr key={row.level}><th scope="row">{row.level}</th>
        <td>{row.weight} · {percent(row.requestedShare)}</td>
        <td>{row.status === 1 ? exclusionText(row.cause) : row.effectiveShare === null ? 'não calculada' : `${row.weight} · ${percent(row.effectiveShare)}`}</td>
        {preview && <td>{row.observed === null ? 'sem dado' : `${row.observed} · ${percent(row.observed / measured)}`}</td>}</tr>)}</tbody>
    </table></div>
    {feasible === 0 && <p role="status">Nenhum dos níveis pedidos cabe nesta receita: ela não gera ninguém.</p>}
    {rows.some(row => row.status === 1) && feasible !== 0 && <p role="status">O sorteio não desvia do nível excluído: se ele sair para qualquer candidato, a geração inteira é recusada.</p>}
    {feasible === null && <p role="status">A efetiva não foi calculada: {rows.some(row => row.status === 2 && row.cause === 'generation_training_saturated')
      ? 'dependendo do treino anterior que sair, as maestrias enchem e o candidato é recusado.' : 'há nível que cabe com um Potencial e não com outro. “Conferir limites sem gerar” mostra cada par.'}</p>}
    {preview && generated !== measured && <p role="status">{generated - measured} de {generated} candidatos sem nível registrado, fora da conta.</p>}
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
        <td>{row.status === 1 ? exclusionText(row.cause) : row.effectiveShare === null ? 'não calculada' : `${row.weight} · ${percent(row.effectiveShare)}`}</td>
        {preview && <td>{row.observed === null ? 'sem dado' : `${row.observed} · ${percent(row.observed / measured)}`}</td>}</tr>)}</tbody>
    </table></div>
    {feasible === 0 && <p role="status">Nenhum dos Potenciais pedidos cabe nos limites: esta receita não gera ninguém.</p>}
    {excluded && feasible !== 0 && <p role="status">A efetiva vale para as gerações aceitas. O sorteio não desvia do que foi excluído: se um Potencial excluído sair para qualquer candidato, a geração inteira é recusada.</p>}
    {feasible === null && <p role="status">A efetiva não foi calculada: em pelo menos um Potencial, o resultado depende do {odds.levels ? 'nível sorteado' : 'plano ou do sorteio de cada candidato'}.</p>}
    {preview && generated !== measured && <p role="status">{generated - measured} de {generated} candidatos sem Potencial registrado, fora da conta.</p>}
    <p className="muted">Pedida e efetiva são exatas, por candidato. {preview ? 'Observada conta todos os gerados nesta população, inclusive os descartados; em lotes pequenos ela se afasta bastante da efetiva.' : 'Nada foi gerado por esta consulta.'}</p>
  </>;
}
