import { focusKeys, type OptimizationFocus, type OptimizationOutcome } from './optimization.ts';

// D09-164 e D09-171: divisão sugerida dos pontos que o NPC já gastou. Só leitura; aplicar é a edição administrativa.
export type AttributePoints = { kind: number; investedPoints: number };
export type SkillPoints = { id: string; points: number };
export type RebalanceRequest = { expectedRevision: number; focus: OptimizationFocus; coherence: number; careful: boolean; keepAttributes: number[]; keepSkills: string[]; attribute?: number; mastery?: string };
export type RebalanceSuggestion = { campaignRevision: number; characterId: string; version: string; outcome: OptimizationOutcome;
  beforeInvestments: AttributePoints[]; beforeSkills: SkillPoints[]; investments: AttributePoints[]; skillPoints: SkillPoints[] };

export function parseFocus(text: (name: string) => string): OptimizationFocus | null {
  const values = focusKeys.map(key => /^\d{1,2}$/.test(text(key).trim()) ? Number(text(key)) : NaN);
  return values.every(value => value <= 10) && values.some(value => value > 0) ? Object.fromEntries(focusKeys.map((key, index) => [key, values[index]])) as OptimizationFocus : null;
}
// A resposta precisa partir da ficha que está na tela, gastar o mesmo e não mexer no que foi travado.
export function matchesRebalance(value: RebalanceSuggestion, character: string, request: RebalanceRequest, now: { investments: AttributePoints[]; skills: SkillPoints[] }): boolean {
  const total = (rows: number[]) => rows.reduce((sum, row) => sum + row, 0), whole = (row: number) => Number.isInteger(row) && row >= 0;
  const kept = <T,>(before: T[], after: T[], id: (row: T) => string | number, points: (row: T) => number, locked: (string | number)[]) => before.length === after.length && before.every((row, index) => id(row) === id(after[index]) && whole(points(after[index]))
    && (!locked.includes(id(row)) || points(row) === points(after[index]))) && total(before.map(points)) === total(after.map(points));
  const { beforeInvestments: attributes, beforeSkills: skills } = value;
  return value.characterId === character && value.campaignRevision === request.expectedRevision && value.version === 'character-rebalance-v1'
    && attributes.length === now.investments.length && attributes.every(row => now.investments.some(item => item.kind === row.kind && item.investedPoints === row.investedPoints))
    && skills.length === now.skills.length && skills.every(row => now.skills.some(item => item.id === row.id && item.points === row.points))
    && (value.investments.length === 0 && value.skillPoints.length === 0 || kept(attributes, value.investments, row => row.kind, row => row.investedPoints, request.keepAttributes) && kept(skills, value.skillPoints, row => row.id, row => row.points, request.keepSkills));
}
export type RebalanceChange = { name: string; before: number; after: number };
export function rebalanceChanges(value: RebalanceSuggestion, attributes: string[], skillName: (id: string) => string): RebalanceChange[] {
  return [...value.investments.map((row, index) => ({ name: attributes[row.kind], before: value.beforeInvestments[index].investedPoints, after: row.investedPoints })),
    ...value.skillPoints.map((row, index) => ({ name: skillName(row.id), before: value.beforeSkills[index].points, after: row.points }))].filter(row => row.before !== row.after);
}
