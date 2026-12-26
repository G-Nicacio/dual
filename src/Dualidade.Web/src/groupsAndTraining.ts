// Grupos de perícias (D09-049): nomeados pelo mestre, só multiplicam o peso no sorteio. Treino anterior (D09-068): chance de cada posto por família, sem gastar ponto.
export type SkillGroup = { name: string; skills: string[]; weight: number };
export type Training = { id: string; ranks: { rank: number; weight: number }[] };
export const groupSlots = [1, 2, 3];
type Row = Record<string, unknown>;
const shaped = (value: unknown, keys: string[]): value is Row => !!value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).length === keys.length && keys.every(key => Object.hasOwn(value, key));
const whole = (value: unknown, low: number, high: number): value is number => Number.isInteger(value) && value as number >= low && value as number <= high;
const order = <T,>(rows: T[], key: (row: T) => string | number) => rows.sort((a, b) => key(a) < key(b) ? -1 : key(a) > key(b) ? 1 : 0);
const distinct = (values: unknown[]) => new Set(values).size === values.length;

// Mesmas recusas do servidor. Vazio é ausência.
export function normalizeGroups(input: unknown, known: string[], excluded: string[] = []): SkillGroup[] | null | undefined {
  if (input === undefined) return undefined;
  if (!Array.isArray(input) || input.length > groupSlots.length || input.some(item => !shaped(item, ['name', 'skills', 'weight']) || typeof item.name !== 'string' || !item.name || item.name !== item.name.trim() || item.name.length > 40 || /\p{Cc}/u.test(item.name)
    || !Array.isArray(item.skills) || !item.skills.length || !distinct(item.skills) || item.skills.some(id => !known.includes(id as string) || excluded.includes(id as string)) || !whole(item.weight, 2, 100))
    || !distinct(input.map(item => item.name))) return null;
  return input.length ? order((input as SkillGroup[]).map(({ name, skills, weight }) => ({ name, skills: order([...skills], id => id), weight })), item => item.name) : undefined;
}
export function normalizeTraining(input: unknown, known: string[]): Training[] | null | undefined {
  if (input === undefined) return undefined;
  if (!Array.isArray(input) || input.some(item => !shaped(item, ['id', 'ranks']) || !known.includes(item.id as string) || !Array.isArray(item.ranks) || !item.ranks.length
    || item.ranks.some(option => !shaped(option, ['rank', 'weight']) || !whole(option.rank, 0, 5) || !whole(option.weight, 1, 1000000)) || !distinct(item.ranks.map(option => option.rank)) || item.ranks.every(option => option.rank === 0))
    || !distinct(input.map(item => item.id))) return null;
  return input.length ? order((input as Training[]).map(({ id, ranks }) => ({ id, ranks: order(ranks.map(({ rank, weight }) => ({ rank, weight })), option => option.rank) })), item => item.id) : undefined;
}
// Grupo pela metade é recusado, sem supor o que falta.
export function parseGroupsForm(value: (name: string) => string, known: string[], excluded: string[]): SkillGroup[] | null | undefined {
  const rows = groupSlots.map(slot => ({ name: value(`skill-group-${slot}-name`).trim(), weight: value(`skill-group-${slot}-weight`).trim(), skills: known.filter(id => value(`skill-group-${slot}-${id}`)) }))
    .filter(item => item.name || item.weight || item.skills.length);
  if (rows.some(item => !/^\d{1,3}$/.test(item.weight))) return null;
  return normalizeGroups(rows.map(item => ({ ...item, weight: Number(item.weight) })), known, excluded);
}
// "0:7 2:3" lê: peso 7 para não ter treino e peso 3 para o posto 2.
export function parseTrainingForm(value: (name: string) => string, known: string[]): Training[] | null | undefined {
  const rows = known.map(id => ({ id, parts: value(`training-${id}`).trim().split(/[\s,;]+/).filter(Boolean) })).filter(item => item.parts.length);
  if (rows.some(item => item.parts.some(part => !/^\d:\d{1,7}$/.test(part)))) return null;
  return normalizeTraining(rows.map(({ id, parts }) => ({ id, ranks: parts.map(part => part.split(':').map(Number)).map(([rank, weight]) => ({ rank, weight })) })), known);
}
export function groupsAndTrainingFields(groups: SkillGroup[] = [], training: Training[] = []): { fields: Record<string, string>; checked: string[] } {
  return { fields: Object.fromEntries([...groups.flatMap((item, index) => [[`skill-group-${index + 1}-name`, item.name], [`skill-group-${index + 1}-weight`, String(item.weight)]]),
    ...training.map(item => [`training-${item.id}`, item.ranks.map(option => `${option.rank}:${option.weight}`).join(' ')])]),
  checked: groups.flatMap((item, index) => item.skills.map(id => `skill-group-${index + 1}-${id}=on`)) };
}
export const groupText = ({ name, skills, weight }: SkillGroup, names: Record<string, string>) => `grupo ${name} (${skills.map(id => names[id] ?? id).join(', ')}) com peso ${weight}`;
export const trainingText = ({ id, ranks }: Training, names: Record<string, string>) => {
  const total = ranks.reduce((sum, option) => sum + option.weight, 0);
  return `treino anterior em ${names[id] ?? id}: ${ranks.map(({ rank, weight }) => `${rank ? `posto ${rank}` : 'nenhum'} em ${(100 * weight / total).toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`).join(', ')}`;
};
type Mastery = { id: string; rank: number; purchasedPoints: number };
// Só há posto além do comprado na família pedida, e o valor é um dos que o mestre digitou.
export const respectsTraining = (rows: { masteries?: Mastery[] | null }[], asked: Training[] | undefined) => rows.every(({ masteries }) => !masteries
  || masteries.every(item => item.rank === item.purchasedPoints || !!asked?.some(family => family.id === item.id && family.ranks.some(option => option.rank === item.rank - item.purchasedPoints)))
    && (asked ?? []).every(family => family.ranks.some(option => option.rank === (masteries.find(item => item.id === family.id) ? masteries.find(item => item.id === family.id)!.rank - masteries.find(item => item.id === family.id)!.purchasedPoints : 0))));
