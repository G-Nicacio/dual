import { masteryName } from './generationReview.ts';
import { focusKeys, type OptimizationFocus, type OptimizationOutcome } from './optimization.ts';

// D09-164 e D09-171: divisão sugerida dos pontos que o NPC já gastou. Só leitura; aplicar é a edição administrativa.
export type AttributePoints = { kind: number; investedPoints: number };
export type SkillPoints = { id: string; points: number };
export type RebalanceRequest = { expectedRevision: number; focus: OptimizationFocus; coherence: number; careful: boolean; keepAttributes: number[]; keepSkills: string[]; attribute?: number; mastery?: string;
  ranks?: true; talents?: true; keepMasteries?: string[]; keepTalents?: string[]; dropTalents?: string[]; role?: number };
export type Pin = { id: string; version: string };
// Learned é aprendizado, treino e concessão: não volta. Protected é registro antigo que não separa comprado de aprendido.
export type RankRow = { id: string; learned: number; before: number; after: number; protected: boolean };
export type RankChange = { id: string; purchasedPoints: number };
export type TalentRebalance = { choice: { before: Pin[]; after: Pin[]; protected: string[]; removed: { id: string; dependents: string[] }[]; spent: number }; investments: Pin[] };
export type RebalanceSuggestion = { campaignRevision: number; characterId: string; version: string; outcome: OptimizationOutcome;
  beforeInvestments: AttributePoints[]; beforeSkills: SkillPoints[]; investments: AttributePoints[]; skillPoints: SkillPoints[]; ranks?: { rows: RankRow[]; investments: RankChange[] }; talents?: TalentRebalance };
export type RebalanceSheet = { investments: AttributePoints[]; skills: SkillPoints[]; masteries?: { groupId: string; rank: number; purchasedPoints: number }[]; talents?: { definitionId: string; version: string }[] };

export function parseFocus(text: (name: string) => string): OptimizationFocus | null {
  const values = focusKeys.map(key => /^\d{1,2}$/.test(text(key).trim()) ? Number(text(key)) : NaN);
  return values.every(value => value <= 10) && values.some(value => value > 0) ? Object.fromEntries(focusKeys.map((key, index) => [key, values[index]])) as OptimizationFocus : null;
}
// A resposta precisa partir da ficha que está na tela, gastar o mesmo e não mexer no que foi travado.
export function matchesRebalance(value: RebalanceSuggestion, character: string, request: RebalanceRequest, now: RebalanceSheet): boolean {
  const total = (rows: number[]) => rows.reduce((sum, row) => sum + row, 0), whole = (row: number) => Number.isInteger(row) && row >= 0;
  const kept = <T,>(before: T[], after: T[], id: (row: T) => string | number, points: (row: T) => number, locked: (string | number)[]) => before.length === after.length && before.every((row, index) => id(row) === id(after[index]) && whole(points(after[index]))
    && (!locked.includes(id(row)) || points(row) === points(after[index]))) && total(before.map(points)) === total(after.map(points));
  const { beforeInvestments: attributes, beforeSkills: skills } = value;
  return value.characterId === character && value.campaignRevision === request.expectedRevision && value.version === 'character-rebalance-v1'
    && attributes.length === now.investments.length && attributes.every(row => now.investments.some(item => item.kind === row.kind && item.investedPoints === row.investedPoints))
    && skills.length === now.skills.length && skills.every(row => now.skills.some(item => item.id === row.id && item.points === row.points))
    && (value.investments.length === 0 && value.skillPoints.length === 0 || kept(attributes, value.investments, row => row.kind, row => row.investedPoints, request.keepAttributes) && kept(skills, value.skillPoints, row => row.id, row => row.points, request.keepSkills))
    && matchesRanks(value.ranks, request, now.masteries ?? []) && matchesTalents(value.talents, request, now.talents ?? []);
}
// Um posto é um ponto: a soma dos comprados não muda, o aprendido fica na família dele e o travado ou protegido não sai do lugar.
function matchesRanks(ranks: RebalanceSuggestion['ranks'], request: RebalanceRequest, now: NonNullable<RebalanceSheet['masteries']>): boolean {
  if (!request.ranks || !ranks) return !request.ranks && !ranks;
  const { rows, investments } = ranks, total = (key: 'before' | 'after') => rows.reduce((sum, row) => sum + row[key], 0), own = (id: string) => now.find(item => item.groupId === id);
  return new Set(rows.map(row => row.id)).size === rows.length && total('before') === total('after') && now.every(item => item.rank === 0 || rows.some(row => row.id === item.groupId))
    && rows.every(row => row.before === (own(row.id)?.purchasedPoints ?? 0) && Number.isInteger(row.after) && row.after >= 0 && (row.protected || row.learned + row.before === (own(row.id)?.rank ?? 0) && row.learned + row.after <= 5)
      && (row.before === row.after || !row.protected && !request.keepMasteries?.includes(row.id)))
    && (investments.length === 0 ? rows.every(row => row.before === row.after) : JSON.stringify(investments.map(item => [item.id, item.purchasedPoints])) === JSON.stringify(rows.filter(row => !row.protected).map(row => [row.id, row.after])));
}
function matchesTalents(talents: TalentRebalance | undefined, request: RebalanceRequest, now: NonNullable<RebalanceSheet['talents']>): boolean {
  if (!request.talents || !talents) return !request.talents && !talents;
  const { choice, investments } = talents, ids = (rows: Pin[]) => rows.map(row => row.id), after = ids(choice.after), gone = ids(choice.before).filter(id => !after.includes(id));
  // Todo talento da ficha é comprado ou protegido, e tudo que sai aparece num pacote antes da confirmação.
  return JSON.stringify([...ids(choice.before), ...choice.protected].sort()) === JSON.stringify(now.map(item => item.definitionId).sort()) && choice.before.every(row => now.some(item => item.definitionId === row.id && item.version === row.version))
    && new Set(after).size === after.length && !after.some(id => choice.protected.includes(id)) && (request.keepTalents ?? []).every(id => after.includes(id)) && !(request.dropTalents ?? []).some(id => after.includes(id))
    && JSON.stringify([...new Set(choice.removed.flatMap(item => [item.id, ...item.dependents]))].sort()) === JSON.stringify([...gone].sort())
    && (investments.length === 0 || JSON.stringify(investments) === JSON.stringify(choice.after));
}
// O pedido da edição leva só o que mudou.
export const rebalanceEdit = (value: RebalanceSuggestion) => ({ ...(value.investments.length && { investments: value.investments, skillPoints: value.skillPoints }),
  ...(value.ranks?.investments.length && { masteryInvestments: value.ranks.investments }), ...(talentsMoved(value) && { talentInvestments: value.talents!.choice.after }) });
export const talentsMoved = ({ talents }: RebalanceSuggestion) => !!talents && JSON.stringify(talents.choice.before) !== JSON.stringify(talents.choice.after);
export const removalText = ({ id, dependents }: { id: string; dependents: string[] }, name: (id: string) => string) =>
  `Sai ${name(id)}${dependents.length ? `, e com ele ${dependents.map(name).join(', ')}, que ${dependents.length > 1 ? 'dependem' : 'depende'} dele` : ''}.`;
export type RebalanceChange = { name: string; before: number; after: number };
export function rebalanceChanges(value: RebalanceSuggestion, attributes: string[], skillName: (id: string) => string): RebalanceChange[] {
  return [...value.investments.map((row, index) => ({ name: attributes[row.kind], before: value.beforeInvestments[index].investedPoints, after: row.investedPoints })),
    ...value.skillPoints.map((row, index) => ({ name: skillName(row.id), before: value.beforeSkills[index].points, after: row.points })),
    ...(value.ranks?.rows ?? []).map(row => ({ name: `Maestria ${masteryName(row.id)}`, before: row.learned + row.before, after: row.learned + row.after }))].filter(row => row.before !== row.after);
}
