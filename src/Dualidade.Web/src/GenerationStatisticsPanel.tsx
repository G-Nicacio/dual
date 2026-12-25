import { useState } from 'react';
import { metrics, type QuickMetric, type QuickPreview, type ReviewRow } from './generationReview';
import { distribution, pairedMetrics } from './generationStatistics';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
const label = (metric: QuickMetric) => metrics.find(item => item.id === metric)?.label ?? metric;
const scale = (value: number, min: number, max: number, start: number, end: number) =>
  min === max ? (start + end) / 2 : start + (value - min) / (max - min) * (end - start);

export function GenerationStatisticsPanel({ result, selected, active }: { result: QuickPreview; selected: ReviewRow[]; active: ReviewRow[] }) {
  const [scope, setScope] = useState<'selected' | 'active'>('selected');
  const [metric, setMetric] = useState<QuickMetric>('hp');
  const [other, setOther] = useState<QuickMetric>('energy');
  const [bins, setBins] = useState(5);
  const rows = scope === 'selected' ? selected : active;
  const stats = distribution(result, rows, metric, bins);
  const pair = pairedMetrics(result, rows, metric, other);
  const s = stats.summary;
  const peak = Math.max(1, ...stats.bins.map(bin => bin.count));
  const xMin = Math.min(...pair.points.map(point => point.x)), xMax = Math.max(...pair.points.map(point => point.x));
  const yMin = Math.min(...pair.points.map(point => point.y)), yMax = Math.max(...pair.points.map(point => point.y));
  const x = (value: number) => s ? scale(value, s.min, s.max, 18, 302) : 18;
  return <section className="panel" aria-label="Estatísticas da população">
    <h3>Distribuição e correlação</h3>
    <p className="muted">Amostra da prévia parcial, não probabilidade de geração, IP ou previsão de combate. Descartados nunca entram.</p>
    <label>População analisada<select value={scope} onChange={e => setScope(e.target.value as 'selected' | 'active')}>
      <option value="selected">Selecionados</option><option value="active">Todos os ativos</option></select></label>
    <label>Métrica principal<select value={metric} onChange={e => setMetric(e.target.value as QuickMetric)}>{metrics.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
    <label>Intervalos do histograma<select value={bins} onChange={e => setBins(Number(e.target.value))}>{[3, 5, 8, 12].map(n => <option key={n} value={n}>{n}</option>)}</select></label>
    <p role="status">{stats.measured}/{stats.total} observações disponíveis · {stats.total - stats.measured} indisponíveis.</p>
    {s ? <>
      <p>Desvio padrão populacional: {number(s.deviation)} · Percentis interpolados: P5 {number(s.p05)} · P25 {number(s.p25)} · P50 {number(s.median)} · P75 {number(s.p75)} · P95 {number(s.p95)}.</p>
      <h4>Histograma — {label(metric)}</h4>
      <div className="table-review" tabIndex={0} role="region" aria-label="Frequências do histograma"><table><thead><tr><th scope="col">Intervalo</th><th scope="col">Frequência</th><th scope="col">Proporção medida</th></tr></thead><tbody>
        {stats.bins.map((bin, index) => <tr key={index}><th scope="row">{number(bin.lower)} a {number(bin.upper)}{index === stats.bins.length - 1 ? ' (inclusive)' : ' (limite superior excluído)'}</th>
          <td>{bin.count} <meter min={0} max={peak} value={bin.count} aria-label={`Frequência ${bin.count}`} /></td><td>{number(100 * bin.count / stats.measured)}%</td></tr>)}
      </tbody></table></div>
      <h4>Boxplot — extremos observados</h4>
      <svg viewBox="0 0 320 64" width="100%" role="img" aria-label={`Mínimo ${number(s.min)}, P25 ${number(s.p25)}, mediana ${number(s.median)}, P75 ${number(s.p75)}, máximo ${number(s.max)}`}>
        <line x1={x(s.min)} y1="32" x2={x(s.max)} y2="32" stroke="currentColor" />
        <line x1={x(s.min)} x2={x(s.min)} y1="20" y2="44" stroke="currentColor" />
        <line x1={x(s.max)} x2={x(s.max)} y1="20" y2="44" stroke="currentColor" />
        <rect x={x(s.p25)} y="16" width={Math.max(1, x(s.p75) - x(s.p25))} height="32" fill="currentColor" fillOpacity="0.15" stroke="currentColor" />
        <line x1={x(s.median)} x2={x(s.median)} y1="16" y2="48" stroke="currentColor" strokeWidth="2" />
      </svg>
      <p>Mínimo {number(s.min)} · P25 {number(s.p25)} · Mediana {number(s.median)} · P75 {number(s.p75)} · Máximo {number(s.max)}.</p>
    </> : <p>Nenhuma observação para o histograma ou boxplot.</p>}
    <h4>Dispersão e correlação de Pearson</h4>
    <label>Métrica secundária<select value={other} onChange={e => setOther(e.target.value as QuickMetric)}>{metrics.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label>
    <p>{pair.points.length}/{pair.total} pares completos. {pair.correlation !== null ? `r = ${number(pair.correlation)}` : pair.reason === 'constant_metric' ? 'Correlação indefinida: métrica constante.' : 'Correlação indefinida: menos de dois pares.'}</p>
    {pair.points.length > 0 && <>
      <p>Eixo X: {label(metric)} · Eixo Y: {label(other)}</p>
      <svg viewBox="0 0 320 190" width="100%" role="img" aria-label={`Dispersão de ${label(metric)} e ${label(other)}; valores na tabela seguinte`}>
        <path d="M24 12 V166 H306" stroke="currentColor" fill="none" />
        {pair.points.map(point => <circle key={point.slot} cx={scale(point.x, xMin, xMax, 28, 302)} cy={scale(point.y, yMin, yMax, 162, 16)} r="4" fill="currentColor" fillOpacity="0.7"><title>Candidato {point.slot + 1}: {number(point.x)}, {number(point.y)}</title></circle>)}
      </svg>
      <div className="table-review" tabIndex={0} role="region" aria-label="Pares da dispersão"><table><thead><tr><th scope="col">Candidato</th><th scope="col">{label(metric)}</th><th scope="col">{label(other)}</th></tr></thead><tbody>
        {pair.points.map(point => <tr key={point.slot}><th scope="row">{point.slot + 1}</th><td>{number(point.x)}</td><td>{number(point.y)}</td></tr>)}
      </tbody></table></div>
    </>}
    <p className="muted">Correlação não implica causalidade. Com amostras pequenas, o valor pode ser pouco representativo. Intervalos e percentis descrevem apenas observações disponíveis.</p>
  </section>;
}
