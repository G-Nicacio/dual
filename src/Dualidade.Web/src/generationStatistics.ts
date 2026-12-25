import { metricValue, type QuickMetric, type QuickPreview, type ReviewRow } from './generationReview.ts';

// The screen is bounded to 20 candidates and finite, bounded engine values.
// Quantiles use linear interpolation at (n - 1) * p; whiskers are observed extremes.
export function distribution(preview: QuickPreview, rows: ReviewRow[], metric: QuickMetric, binCount: number) {
  if (!Number.isInteger(binCount) || binCount < 2 || binCount > 12) throw new Error('Número de intervalos inválido.');
  const values = rows.map(row => {
    const candidate = preview.candidates.find(c => c.slot === row.slot);
    return candidate ? metricValue(candidate, metric, preview) : null;
  }).filter((value): value is number => value !== null).sort((a, b) => a - b);
  const n = values.length;
  if (!n) return { total: rows.length, measured: 0, summary: null, bins: [] };
  const quantile = (p: number) => {
    const position = (n - 1) * p;
    const i = Math.floor(position);
    return values[i] + (values[Math.ceil(position)] - values[i]) * (position - i);
  };
  const min = values[0], max = values[n - 1];
  const mean = values.reduce((sum, value) => sum + value, 0) / n;
  const summary = { min, max, mean, p05: quantile(.05), p25: quantile(.25), median: quantile(.5),
    p75: quantile(.75), p95: quantile(.95), deviation: Math.sqrt(values.reduce((sum, value) => sum + (value - mean) ** 2, 0) / n) };
  const width = (max - min) / binCount;
  const bins = min === max ? [{ lower: min, upper: max, count: n }] : Array.from({ length: binCount }, (_, i) => ({
    lower: min + i * width, upper: i === binCount - 1 ? max : min + (i + 1) * width, count: 0,
  }));
  if (min !== max) for (const value of values) {
    // Boundary assignment uses the very same edges shown in the UI: [lower, upper), last closed.
    const bin = bins.findIndex((item, i) => value < item.upper || i === bins.length - 1);
    bins[bin].count++;
  }
  return { total: rows.length, measured: n, summary, bins };
}

export function pairedMetrics(preview: QuickPreview, rows: ReviewRow[], x: QuickMetric, y: QuickMetric) {
  const points = rows.flatMap(row => {
    const candidate = preview.candidates.find(c => c.slot === row.slot);
    if (!candidate) return [];
    const a = metricValue(candidate, x, preview), b = metricValue(candidate, y, preview);
    return a === null || b === null ? [] : [{ slot: row.slot, x: a, y: b }];
  });
  const n = points.length;
  const result = { points, total: rows.length };
  if (n < 2) return { ...result, correlation: null, reason: 'insufficient_pairs' as const };
  const mx = points.reduce((sum, point) => sum + point.x, 0) / n;
  const my = points.reduce((sum, point) => sum + point.y, 0) / n;
  const xx = points.reduce((sum, point) => sum + (point.x - mx) ** 2, 0);
  const yy = points.reduce((sum, point) => sum + (point.y - my) ** 2, 0);
  if (xx === 0 || yy === 0) return { ...result, correlation: null, reason: 'constant_metric' as const };
  const xy = points.reduce((sum, point) => sum + (point.x - mx) * (point.y - my), 0);
  return { ...result, correlation: Math.max(-1, Math.min(1, xy / Math.sqrt(xx * yy))), reason: null };
}
