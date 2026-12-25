import { conventionalMasteries, respectsStageLocks, stageSeeds, type QuickPreview, type ReviewRow, type StageSeed } from './generationReview.ts';

// D09-192: versões de um único indivíduo lado a lado. Nada aqui soma, pontua, ordena ou recomenda uma delas.
export const alternativeCounts = [2, 3, 4];
export type AlternativeStage = { includeSkills: boolean; includeAttributes: boolean; includeMasteries: boolean;
  lockedKinds: number[]; lockedSkills: string[]; lockedMasteries: string[] };
export type AlternativePlan = { slot: number; stage: AlternativeStage; options: { seed: string; seeds: StageSeed[] }[] };
// Seeds seguidas a partir da escolhida pelo mestre, para que a mesma comparação possa ser refeita.
export function alternativePlan(preview: QuickPreview, rows: ReviewRow[], slot: number, seed: string, count: number, stage: AlternativeStage): AlternativePlan | null {
  const row = rows.find(item => item.slot === slot && !item.discarded);
  if (!row || !alternativeCounts.includes(count) || !/^\d{1,20}$/.test(seed)) return null;
  const options: AlternativePlan['options'] = [];
  for (let i = 0; i < count; i++) {
    const next = (BigInt(seed) + BigInt(i)).toString();
    const seeds = stageSeeds(preview, [{ ...row, selected: true }], next, stage.includeSkills, stage.includeAttributes,
      stage.lockedKinds, stage.lockedSkills, stage.lockedMasteries, stage.includeMasteries);
    if (!seeds) return null;
    options.push({ seed: next, seeds });
  }
  return { slot, stage, options };
}
export type Alternative = { seed: string; preview: QuickPreview };
// null é desconhecido, nunca zero. sameAs aponta a primeira coluna idêntica: 0 é a atual, 1 é a alternativa 1.
export type AlternativeComparison = { sameAs: (number | null)[]; rows: { property: string; values: (number | null)[]; differs: boolean }[] };
export function compareAlternatives(before: QuickPreview, answers: QuickPreview[], plan: AlternativePlan): AlternativeComparison | null {
  const { includeSkills, includeAttributes, includeMasteries } = plan.stage;
  if (answers.length !== plan.options.length || answers.some((after, i) =>
    !respectsStageLocks(before, after, [plan.slot], includeSkills, plan.options[i].seeds, includeAttributes, includeMasteries))) return null;
  const candidates = [before, ...answers].map(preview => preview.candidates.find(row => row.slot === plan.slot));
  const versions = candidates.filter(row => row !== undefined);
  if (versions.length !== candidates.length) return null;
  const columns = versions.map(row => new Map<string, number>([
    ...row.attributes.map(a => [`attribute:${a.kind}`, a.invested] as const),
    ...row.skills.map(s => [`skill:${s.id}`, s.points] as const),
    // Lista presente sem a maestria é rank zero; lista ausente é desconhecida.
    ...(row.masteries == null ? [] : Object.keys(conventionalMasteries).map(id => [`mastery:${id}`, row.masteries!.find(m => m.id === id)?.rank ?? 0] as const)),
    ...Object.entries(row.provisionalResources).map(([id, value]) => [`resource:${id}`, value] as const),
  ]));
  const properties = new Set([...columns.flatMap(column => [...column.keys()]), ...Object.keys(conventionalMasteries).map(id => `mastery:${id}`)]);
  const text = versions.map(row => JSON.stringify(row));
  return {
    sameAs: text.slice(1).map((value, i) => { const first = text.indexOf(value); return first <= i ? first : null; }),
    rows: [...properties].map(property => {
      const values = columns.map(column => { const value = column.get(property); return Number.isFinite(value) ? value! : null; });
      return { property, values, differs: values.some(value => value === null || value !== values[0]) };
    }),
  };
}
