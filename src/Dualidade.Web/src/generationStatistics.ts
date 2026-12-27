import { stockEnds, stockShare, stockText, type StockMixture } from './stockCurve.ts';
import type { ExtremeOdds } from './extreme.ts';
import { candidateLevel, metricValue, type LevelChoice, type StageSeed, type QuickGenetics, type QuickLimits, type QuickMetric, type QuickPreview, type ReviewRow } from './generationReview.ts';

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

// QA-01: o que foi pedido, o que cabe na receita e o que saiu são três coisas diferentes.
// Status: 0 cabe, 1 excluído pelos limites, 2 não dá para saber. Excluído e desconhecido nunca viram 0%.
export type QuickOdds = { campaignRevision: number; potentials: { potential: number; weight: number; status: 0 | 1 | 2; cause?: string }[]; stock?: StockOdds; skills: SkillOdds; levels?: LevelOdds[]; extreme?: ExtremeOdds };
export type LevelOdds = { level: number; weight: number; status: 0 | 1 | 2; cause?: string };
// O que tira um nível sem ser limite: falta de lugar nas maestrias. Os demais motivos seguem como limite.
const masteryCauses: Record<string, string> = { generation_vox_mastery_budget: 'o posto de Vox pedido não cabe no orçamento de maestrias', generation_mastery_limits_infeasible: 'os postos de maestria pedidos não cabem no orçamento, ou a raça não alcança a capacidade fixada', generation_training_saturated: 'o treino anterior enche as maestrias e não sobra onde gastar o orçamento' };
export const exclusionText = (cause?: string) => cause && masteryCauses[cause] ? `excluído: ${masteryCauses[cause]}` : 'excluído pelos limites';
export const refusalCause = (cause: string) => masteryCauses[cause] ?? (cause === 'generation_quick_limits_infeasible' ? 'os limites pedidos não couberam' : 'o sorteio de um candidato não fechou');
export type SkillOdds = { status: 0 | 1 | 2; drawnPoints: number; skills: { id: string; weight: number; firstPoint: number | null; maximum: number; mean: number; atLeastOne: number; atMaximum: number }[] };
export type StockOdds = { minimum: number; maximum: number; status: 0 | 1 | 2; mode?: number; curve?: number; spread?: number; mixture?: StockMixture };
export function matchesOdds(odds: QuickOdds, genetics: QuickGenetics | undefined, revision: number, levels?: LevelChoice[], extremeChance?: number): boolean {
  if (odds.extreme?.percent !== extremeChance || odds.extreme && ![0, 1, 2].includes(odds.extreme.status)) return false;
  if (JSON.stringify(odds.levels?.map(({ level, weight }) => ({ level, weight }))) !== JSON.stringify(levels)
    || odds.levels?.some(row => ![0, 1, 2].includes(row.status)) || levels && odds.skills?.status === 0) return false;
  const range = genetics?.stockRange, stock = odds.stock;
  if (range ? !stock || stockText(stock) !== stockText(range) || ![0, 1, 2].includes(stock.status) : stock !== undefined) return false;
  const skills = odds.skills, chance = (value: number) => Number.isFinite(value) && value >= 0 && value <= 1;
  if (!skills || ![0, 1, 2].includes(skills.status) || (skills.status === 0) !== (skills.skills.length > 0)
    || !Number.isInteger(skills.drawnPoints) || skills.drawnPoints < 0
    || !skills.skills.every(row => (row.firstPoint === null || skills.drawnPoints > 0 && chance(row.firstPoint)) && chance(row.atLeastOne) && chance(row.atMaximum) && row.mean >= 0 && row.mean <= row.maximum + 1e-6)) return false;
  return odds.campaignRevision === revision && odds.potentials.every(row => [0, 1, 2].includes(row.status))
    && JSON.stringify(odds.potentials.map(({ potential, weight }) => ({ potential, weight })))
      === JSON.stringify([...(genetics?.potentialChoices ?? [])].sort((a, b) => a.potential - b.potential).map(({ potential, weight }) => ({ potential, weight })));
}
export const potentialOdds = (odds: QuickOdds, preview?: QuickPreview) =>
  weightedOdds(odds.potentials, row => row.potential, preview?.candidates.map(row => row.genetics?.potential ?? null));
export const levelOdds = (levels: LevelOdds[], preview?: QuickPreview) =>
  weightedOdds(levels, row => row.level, preview?.candidates.map(row => candidateLevel(preview, row)));
function weightedOdds<T extends { weight: number; status: 0 | 1 | 2 }>(choices: T[], valueOf: (row: T) => number, observed?: (number | null)[]) {
  const requested = choices.reduce((sum, row) => sum + row.weight, 0);
  const feasible = choices.reduce((sum, row) => sum + (row.status === 0 ? row.weight : 0), 0);
  // Um único desconhecido impede fechar o denominador: nenhuma efetiva é calculada.
  const known = choices.every(row => row.status !== 2);
  const drawn = observed ?? [];
  const measured = drawn.filter(value => value !== null).length;
  return { requested, feasible: known ? feasible : null, generated: drawn.length, measured,
    rows: choices.map(row => ({ ...row, requestedShare: row.weight / requested,
      effectiveShare: known && row.status === 0 ? row.weight / feasible : null,
      observed: observed && measured ? drawn.filter(value => value === valueOf(row)).length : null })) };
}

// Sorteio uniforme de inteiros: a chance de uma faixa é quantos inteiros ela tem sobre o total. Com curva ou mistura, é a área exata dela.
export function stockOdds(stock: StockOdds, preview?: QuickPreview, bandCount = 4) {
  const { minimum, maximum } = stockEnds(stock), values = maximum - minimum + 1;
  const bands = Math.min(bandCount, values), size = Math.floor(values / bands), larger = values % bands;
  const drawn = preview?.candidates.map(row => row.genetics?.energyStock ?? null) ?? [];
  const measured = drawn.filter((value): value is number => value !== null);
  return { values, generated: drawn.length, measured: measured.length, rows: Array.from({ length: bands }, (_, i) => {
    const lower = minimum + i * size + Math.min(i, larger), count = size + (i < larger ? 1 : 0), upper = lower + count - 1;
    const share = stock.mode === undefined && !stock.mixture ? count / values : stockShare(stock, lower, upper);
    return { lower, upper, count, requestedShare: share, effectiveShare: stock.status === 0 ? share : null,
      observed: measured.length ? measured.filter(value => value >= lower && value <= upper).length : null };
  }) };
}

// Só 0 e 1 exatos são impossibilidade e certeza provadas; perto deles, o texto diz que é só quase.
export const chanceText = (value: number) => value > 0 && value < .0001 ? 'menos de 0,01%' : value < 1 && value > .9999 ? 'mais de 99,99%'
  : `${(100 * value).toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`;

// Observada das perícias: quem teve a perícia fixada à mão não foi sorteado, e fica fora da conta.
export function skillOdds(odds: SkillOdds, preview?: QuickPreview) {
  const rows = odds.skills.map(row => {
    const points = (preview?.candidates ?? []).filter(candidate => !preview?.seedOverrides?.some(seed => seed.slot === candidate.slot && seed.skillPins?.length))
      .map(candidate => candidate.skills.find(skill => skill.id === row.id)?.points).filter((value): value is number => value !== undefined);
    return { ...row, measured: points.length, observedMean: points.length ? points.reduce((sum, value) => sum + value, 0) / points.length : null,
      observedAtLeastOne: points.length ? points.filter(value => value >= 1).length : null };
  });
  // Regenerar perícias ou escolher uma alternativa troca a seed delas: a ficha entrou por escolha, não por acaso.
  const chosen = (preview?.candidates ?? []).filter(candidate => preview?.seedOverrides?.some(seed => seed.slot === candidate.slot && seed.skillsSeed && seed.skillsSeed !== preview.seed && !seed.skillPins?.length)).length;
  return { rows, generated: preview?.candidates.length ?? 0, measured: rows[0]?.measured ?? 0, chosen };
}

// D09-188: qual limite não coube. Só o que o servidor testou; "single" é um limite que, retirado sozinho, faz o grupo caber.
export type LimitRef = { side: 0 | 1 | 2; attribute?: number; skill?: string };
export type LimitConflict = { group: 0 | 1; singles: LimitRef[]; fitsWithoutMinimums: boolean; fitsWithoutCeilings: boolean };
export type PinConflict = { group: 0 | 1; limits: LimitRef[] };
export type PinCheck = { slot: number; status: 0 | 1 | 2; conflicts: PinConflict[] };
export type LimitCheck = { campaignRevision: number; potentials: { potential: number; status: 0 | 1 | 2; conflicts: LimitConflict[]; level?: number; cause?: string }[]; pinned?: PinCheck[] };
const askedIn = (limits: QuickLimits) => (ref: LimitRef, group: 0 | 1) => {
  if (group === 0) {
    const limit = limits.attributes?.find(item => item.kind === ref.attribute);
    return ref.skill === undefined && (ref.side === 0 ? limit?.minimum : ref.side === 1 ? limit?.maximum : undefined) !== undefined;
  }
  const limit = limits.skills?.find(item => item.id === ref.skill);
  return ref.attribute === undefined && (ref.side === 0 ? limit?.minimum : ref.side === 1 ? limit?.maximum : limit?.excluded) !== undefined;
};
export function matchesLimitCheck(check: LimitCheck, limits: QuickLimits, potentials: number[], revision: number, levels?: LevelChoice[]): boolean {
  const asked = askedIn(limits);
  return check.campaignRevision === revision
    && JSON.stringify(check.potentials.map(row => [row.level ?? null, row.potential]))
      === JSON.stringify((levels?.map(item => item.level) ?? [null]).flatMap(level => [...potentials].sort((a, b) => a - b).map(potential => [level, potential])))
    && check.potentials.every(row => [0, 1, 2].includes(row.status) && (row.status === 1) === (row.conflicts.length > 0 || row.cause !== undefined && row.status !== 2) && !(row.cause !== undefined && row.conflicts.length)
      && row.conflicts.every(conflict => [0, 1].includes(conflict.group) && conflict.singles.every(ref => asked(ref, conflict.group))));
}
export function conflictText(conflict: LimitConflict, name: (ref: LimitRef) => string): string {
  const group = conflict.group === 0 ? 'Atributos' : 'Perícias';
  const ceilings = conflict.group === 0 ? 'nenhum máximo' : 'nenhum máximo nem exclusão';
  if (conflict.singles.length) {
    const list = conflict.singles.map(ref => `${['mínimo de', 'máximo de', 'exclusão de'][ref.side]} ${name(ref)}`).join(', ');
    return conflict.singles.length === 1 ? `${group}: não cabem. Retirar só este limite resolve o grupo: ${list}.`
      : `${group}: não cabem. Retirar só um destes, qualquer um, resolve o grupo: ${list}.`;
  }
  const { fitsWithoutMinimums: low, fitsWithoutCeilings: high } = conflict;
  return `${group}: não cabem, e retirar um limite só não resolve. ${low && high ? `Caberiam sem nenhum mínimo, ou sem ${ceilings}.`
    : low ? 'Caberiam sem nenhum mínimo.' : high ? `Caberiam sem ${ceilings}.` : 'Há conflito nos mínimos e também nos máximos.'}`;
}

// Valores fixados num só candidato contra os limites. Cada limite listado já não cabe sozinho com esses valores; a lista não diz o que mudar.
export function pinCheckFor(check: LimitCheck, limits: QuickLimits, slot: number, revision: number): PinCheck | null {
  const asked = askedIn(limits);
  const row = check.pinned?.length === 1 ? check.pinned[0] : undefined;
  return check.campaignRevision === revision && row?.slot === slot && [0, 1, 2].includes(row.status) && (row.status === 1) === (row.conflicts.length > 0)
    && row.conflicts.every(conflict => [0, 1].includes(conflict.group) && conflict.limits.every(ref => asked(ref, conflict.group))) ? row : null;
}
export function pinConflictText(conflict: PinConflict, limits: QuickLimits, preview: QuickPreview, seed: StageSeed, name: (ref: LimitRef) => string): string[] {
  const group = conflict.group === 0 ? 'Atributos' : 'Perícias';
  if (!conflict.limits.length) return [`${group}: cada limite cabe sozinho com os valores fixados, mas não todos juntos.`];
  return conflict.limits.map(ref => {
    const limit = conflict.group === 0 ? limits.attributes?.find(item => item.kind === ref.attribute) : limits.skills?.find(item => item.id === ref.skill);
    const asked = ref.side === 2 ? `${name(ref)}: excluída` : `${name(ref)}: ${ref.side === 0 ? 'mínimo' : 'máximo'} ${ref.side === 0 ? limit?.minimum : limit?.maximum}`;
    const pin = conflict.group === 0 ? seed.attributePins?.find(item => item.kind === ref.attribute)?.invested : seed.skillPins?.find(item => item.id === ref.skill)?.points;
    const natural = conflict.group === 0 ? preview.candidates.find(row => row.slot === seed.slot)?.attributes.find(item => item.kind === ref.attribute)?.natural : 0;
    return pin === undefined || natural === undefined ? `${asked}. Não cabe com os outros valores fixados.`
      : `${asked}, e o valor fixado é ${(natural + pin).toLocaleString('pt-BR', { maximumFractionDigits: 4 })}.`;
  });
}
