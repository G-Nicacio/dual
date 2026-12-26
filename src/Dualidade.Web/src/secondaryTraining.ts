import { parseExtremeChance as parsePercent, validExtremeChance as validPercent } from './extreme.ts';

// Competência fora do foco (D09-058 e 065): chance por candidato e quanto ele sabe, sempre digitados. Pelo menos uma das duas quantidades.
export type SecondaryTraining = { percent: number; skillPoints?: number; masteryRank?: number };
export type SecondaryOutcome = { skillId?: string; masteryId?: string };
const whole = (value: unknown, most: number) => value === undefined || Number.isInteger(value) && value as number >= 1 && value as number <= most;

export function normalizeSecondary(input: unknown): SecondaryTraining | null | undefined {
  if (input === undefined) return undefined;
  if (!input || typeof input !== 'object' || Array.isArray(input) || Object.keys(input).some(key => !['percent', 'skillPoints', 'masteryRank'].includes(key))) return null;
  const { percent, skillPoints, masteryRank } = input as Record<string, unknown>;
  if (!validPercent(percent) || !whole(skillPoints, 10) || !whole(masteryRank, 5) || skillPoints === undefined && masteryRank === undefined) return null;
  return { percent, ...(skillPoints !== undefined && { skillPoints: skillPoints as number }), ...(masteryRank !== undefined && { masteryRank: masteryRank as number }) };
}
// Tudo em branco é "não pedida". Pela metade é recusada, sem supor o que falta.
export function parseSecondaryForm(value: (name: string) => string): SecondaryTraining | null | undefined {
  const [percent, skill, mastery] = ['secondaryChance', 'secondarySkill', 'secondaryMastery'].map(name => value(name).trim());
  if (!percent && !skill && !mastery) return undefined;
  if ([skill, mastery].some(text => text && !/^\d{1,2}$/.test(text))) return null;
  return normalizeSecondary({ percent: parsePercent(percent), ...(skill && { skillPoints: Number(skill) }), ...(mastery && { masteryRank: Number(mastery) }) });
}
export const secondaryFields = (value: SecondaryTraining | undefined): Record<string, string> => ({ secondaryChance: value ? String(value.percent).replace('.', ',') : '',
  secondarySkill: String(value?.skillPoints ?? ''), secondaryMastery: String(value?.masteryRank ?? '') });

type Row = { secondary?: SecondaryOutcome; skills: { id: string; points: number }[]; masteries?: { id: string; rank: number }[] | null };
// Só aparece se foi pedida, fora do foco, e com pelo menos o que foi pedido.
export const respectsSecondary = (rows: Row[], asked: SecondaryTraining | undefined, skillFocus: string[] = [], masteryFocus: string[] = []) => rows.every(({ secondary, skills, masteries }) => !secondary
  || !!asked && (secondary.skillId === undefined || asked.skillPoints !== undefined && !skillFocus.includes(secondary.skillId) && (skills.find(item => item.id === secondary.skillId)?.points ?? 0) >= asked.skillPoints)
    && (secondary.masteryId === undefined || asked.masteryRank !== undefined && !masteryFocus.includes(secondary.masteryId) && (masteries?.find(item => item.id === secondary.masteryId)?.rank ?? 0) >= asked.masteryRank));

export const secondaryText = ({ percent, skillPoints, masteryRank }: SecondaryTraining) => `competência secundária em ${percent.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}% dos sorteios, com pelo menos `
  + [skillPoints !== undefined && `${skillPoints} em uma perícia`, masteryRank !== undefined && `posto ${masteryRank} em uma maestria`].filter(Boolean).join(' e ');
export function secondaryOutcomeText(outcome: SecondaryOutcome, asked: SecondaryTraining, skills: Record<string, string>, masteries: Record<string, string>): string {
  const found = [outcome.skillId && (skills[outcome.skillId] ?? outcome.skillId), outcome.masteryId && (masteries[outcome.masteryId] ?? outcome.masteryId)].filter(Boolean);
  const missing = [asked.skillPoints !== undefined && !outcome.skillId && 'perícia', asked.masteryRank !== undefined && !outcome.masteryId && 'maestria'].filter(Boolean);
  return [found.length && `Competência secundária: ${found.join(' e ')}.`, missing.length && `A competência secundária saiu no sorteio, mas não coube em ${missing.join(' nem em ')}; o resto segue normal.`].filter(Boolean).join(' ');
}
