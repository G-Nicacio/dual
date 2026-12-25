import { candidateLevel, conventionalMasteries, metricValue, valueOrigin, type QuickPreview, type ReviewRow } from './generationReview.ts';

// D09-150: selecionados lado a lado. Nada aqui soma, pontua, ordena ou recomenda um deles.
export const comparisonLimit = 6;
// defined: já existe na prévia, por sorteio, escolha ou concessão. projection: calculado a partir disso, sem talentos, equipamento ou capacidades.
export type ComparisonScope = 'defined' | 'projection';
// null é desconhecido, nunca zero.
export type ComparisonCell = { value: number | null; note?: string };
export type ComparisonRow = { property: string; cells: ComparisonCell[]; differs: boolean };
export type CandidateComparison = { slots: number[]; defined: ComparisonRow[]; projection: ComparisonRow[] };

type Candidate = QuickPreview['candidates'][number];
const resources = ['hpMaximum', 'currentHp', 'reserve', 'currentEnergy', 'protected', 'limit', 'control', 'passivePool'] as const;

function cells(preview: QuickPreview, row: Candidate): Record<ComparisonScope, Map<string, ComparisonCell>> {
  const defined = new Map<string, ComparisonCell>(), projection = new Map<string, ComparisonCell>();
  const put = (target: Map<string, ComparisonCell>, property: string, value: number | null | undefined, note?: string | false) =>
    target.set(property, { value: Number.isFinite(value) ? value! : null, ...(note ? { note } : {}) });
  const origin = (category: 'attribute' | 'skill' | 'mastery', id: string) => {
    const found = valueOrigin(preview, row.slot, category, id);
    return found !== 'automática' && found;
  };
  put(defined, 'level', candidateLevel(preview, row), !!preview.levelChoices && 'sorteado');
  put(defined, 'potential', metricValue(row, 'potential', preview), !!preview.genetics?.potentialChoices && 'sorteado');
  put(defined, 'stock', metricValue(row, 'stock', preview), !!preview.genetics?.stockRange && 'sorteado');
  for (const item of row.attributes) {
    const granted = (preview.initialNaturals ?? []).some(grant => grant.slot === row.slot && grant.kind === item.kind);
    put(defined, `natural:${item.kind}`, item.natural, granted && 'extraordinário');
    put(defined, `cost:${item.kind}`, item.cost, granted && 'extraordinário');
    put(defined, `attribute:${item.kind}`, item.invested, origin('attribute', String(item.kind)));
    put(projection, `base:${item.kind}`, item.base);
    put(projection, `modifier:${item.kind}`, item.modifier);
  }
  for (const skill of row.skills) put(defined, `skill:${skill.id}`, skill.points, origin('skill', skill.id));
  // Lista presente sem a maestria é rank zero; lista ausente é desconhecida.
  for (const id of Object.keys(conventionalMasteries))
    put(defined, `mastery:${id}`, row.masteries == null ? null : row.masteries.find(item => item.id === id)?.rank ?? 0, origin('mastery', id));
  for (const id of resources) put(projection, `resource:${id}`, row.provisionalResources[id]);
  return { defined, projection };
}

export function compareCandidates(preview: QuickPreview, rows: ReviewRow[]): CandidateComparison | null {
  const slots = rows.map(row => row.slot).sort((a, b) => a - b);
  if (slots.length < 2 || slots.length > comparisonLimit || new Set(slots).size !== slots.length || rows.some(row => row.discarded)) return null;
  const candidates = slots.map(slot => preview.candidates.find(row => row.slot === slot)).filter(row => row !== undefined);
  if (candidates.length !== slots.length) return null;
  const columns = candidates.map(row => cells(preview, row));
  const group = (scope: ComparisonScope): ComparisonRow[] => [...new Set(columns.flatMap(column => [...column[scope].keys()]))].map(property => {
    const values = columns.map(column => column[scope].get(property) ?? { value: null });
    return { property, cells: values, differs: values.some(cell => cell.value === null || cell.value !== values[0].value || cell.note !== values[0].note) };
  });
  return { slots, defined: group('defined'), projection: group('projection') };
}
