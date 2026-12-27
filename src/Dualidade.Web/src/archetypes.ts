import { normalizeQuickLimits } from './generationReview.ts';
import type { TemplateRecipe } from './templateLibrary.ts';

// D09-029: arquétipo é preferência de construção. Não é classe, não concede nada e não dispensa requisito.
// Ordem dos atributos: FOR 0, VEL 1, CON 2, PRE 3, INT 4, VON 5.
export type Archetype = { label: string; strength: 0 | 50 | 75; primary: number[]; secondary: number[]; skills: string[]; masteries: string[];
  lesserSkills?: string[]; lesserMasteries?: string[]; note?: string };
// Ordem dos papéis do servidor: 0 Generalista, 1 Artilharia, 2 Tanque, 3 Protetor, 4 Controlador, 5 Duelista, 6 Combatente móvel, 7 Suporte.
const archetypeRoles: Record<string, number> = { generalist: 0, brute: 5, duelist: 5, assassin: 5, tank: 2, protector: 3, marksman: 1, brawler: 5, skirmisher: 6, controller: 4, caster: 1, artillery: 1, support: 7, investigator: 0, social: 0 };
// Na mistura manda o de maior peso, e no empate o primeiro. Arquétipo próprio não diz papel: vale o que estiver no formulário.
export const roleOf = (parts: ArchetypeShare[], current?: number): number | undefined =>
  archetypeRoles[[...parts].sort((a, b) => b.weight - a.weight)[0].id] ?? current;
export const archetypes = {
  generalist: { label: 'Generalista', strength: 0, primary: [], secondary: [], skills: [], masteries: [] },
  brute: { label: 'Brutamontes', strength: 75, primary: [0, 2], secondary: [1, 5], skills: ['athletics', 'intimidation', 'instinct'], masteries: ['blunt', 'polearms'] },
  duelist: { label: 'Duelista', strength: 50, primary: [1, 3], secondary: [0, 2], skills: ['reflexes', 'acrobatics', 'perception'], masteries: ['long-blades', 'short-blades'] },
  assassin: { label: 'Assassino', strength: 75, primary: [1, 3], secondary: [0, 4], skills: ['stealth', 'sleight-of-hand', 'perception'], masteries: ['short-blades', 'crossbows'] },
  tank: { label: 'Tanque', strength: 75, primary: [2, 5], secondary: [0, 3], skills: ['athletics', 'instinct', 'intimidation'], masteries: ['shields'], lesserMasteries: ['blunt'],
    note: 'Escudos vêm em primeiro lugar e Contundentes em segundo.' },
  protector: { label: 'Protetor', strength: 50, primary: [2, 3], secondary: [0, 5], skills: ['perception', 'reflexes'], lesserSkills: ['medicine'], masteries: ['shields', 'polearms'],
    note: 'Medicina entra com peso menor, como opção de suporte.' },
  marksman: { label: 'Atirador', strength: 75, primary: [3, 1], secondary: [4, 2], skills: ['perception', 'stealth', 'reflexes'], masteries: ['bows', 'crossbows', 'firearms'] },
  brawler: { label: 'Pugilista', strength: 50, primary: [0, 1], secondary: [2, 3], skills: ['athletics', 'acrobatics', 'reflexes'], masteries: ['martial-arts'] },
  skirmisher: { label: 'Escaramuçador', strength: 50, primary: [1, 2], secondary: [3, 0], skills: ['acrobatics', 'stealth', 'reflexes'], masteries: ['short-blades', 'bows'] },
  controller: { label: 'Controlador', strength: 50, primary: [4, 5], secondary: [3, 1], skills: ['manipulation', 'knowledge', 'insight'], masteries: [],
    note: 'A maestria depende do kit. Marque a que combinar; nenhuma é obrigatória.' },
  caster: { label: 'Conjurador', strength: 75, primary: [5, 4], secondary: [2, 3], skills: ['manipulation', 'knowledge', 'instinct'], masteries: [] },
  artillery: { label: 'Artilheiro', strength: 50, primary: [4, 3], secondary: [5, 2], skills: ['manipulation', 'perception', 'knowledge'], masteries: ['firearms', 'crossbows'],
    note: 'As maestrias são da artilharia por armamentos. O gerador não adapta isso sozinho: se ela for sobrenatural, desmarque as duas.' },
  support: { label: 'Suporte', strength: 50, primary: [4, 5], secondary: [2, 3], skills: ['medicine', 'insight', 'persuasion'], masteries: [] },
  investigator: { label: 'Investigador', strength: 50, primary: [4, 3], secondary: [1, 5], skills: ['investigation', 'perception', 'insight'], masteries: [] },
  social: { label: 'Social', strength: 75, primary: [4, 5], secondary: [3, 1], skills: ['persuasion', 'deception', 'performance'], masteries: [] },
} as const satisfies Record<string, Archetype>;
export type ArchetypeId = keyof typeof archetypes;
// Id do sistema ou de um arquétipo próprio trazido para a tela, que vem em own.
export type ArchetypeShare = { id: string; weight: number };
export type OwnArchetypes = Record<string, Archetype>;
export const maximumArchetypes = 3;

// Pesos por grupo em cada força, iguais aos do motor. Prioridade vale 4, o peso que o gerador já usava; preferência menor vale 2.
const groups = { 0: [1, 1, 1], 50: [55, 29, 16], 75: [65, 25, 10] } as const;
const preferred = 4, lesser = 2;
const all: Archetype[] = Object.values(archetypes);
const divisor = (a: number, b: number): number => b === 0 ? a : divisor(b, a % b);
// Mesma proporção com os menores inteiros possíveis.
const reduce = (values: number[]) => { const by = values.reduce(divisor); return values.map(value => value / by); };

// Cada arquétipo divide 100 entre os seis atributos; o peso diz quanto da mistura é dele. É um orçamento só, com preferências somadas.
type Part = { weight: number; item: Archetype };
function blend(parts: Part[], score: (item: Archetype) => number) {
  return parts.reduce((sum, part) => sum + part.weight * score(part.item), 0);
}
function attributeWeights(parts: Part[]): number[] {
  return reduce(Array.from({ length: 6 }, (_, kind) => blend(parts, item => {
    const [first, second, third] = groups[item.strength];
    // Escala 600 deixa inteiros tanto o terço do equilíbrio quanto as metades dos grupos.
    return item.strength === 0 ? 100 : 3 * (item.primary.includes(kind) ? first : item.secondary.includes(kind) ? second : third);
  })));
}
const itemWeights = (parts: Part[], ids: string[], main: (item: Archetype) => readonly string[], minor: (item: Archetype) => readonly string[]) => {
  const values = reduce(ids.map(id => blend(parts, item => main(item).includes(id) ? preferred : minor(item).includes(id) ? lesser : 1)));
  return ids.map((id, index) => ({ id, weight: values[index] }));
};

export type ArchetypeResult = { recipe: TemplateRecipe; kept: string[] } | { error: string };
// Troca só as preferências: atributos, perícias e maestrias. Mínimos, máximos, exclusões e o resto da receita ficam como estão.
export function applyArchetypes(current: TemplateRecipe, asked: ArchetypeShare[], skillIds: string[], masteryIds: string[], own: OwnArchetypes = {}): ArchetypeResult {
  const known: OwnArchetypes = { ...own, ...archetypes };
  const parts = asked.flatMap(({ id, weight }) => Object.hasOwn(known, id) ? [{ weight, item: known[id] }] : []);
  if (parts.length !== asked.length || parts.length < 1 || parts.length > maximumArchetypes || new Set(asked.map(part => part.id)).size !== parts.length)
    return { error: `Escolha de 1 a ${maximumArchetypes} arquétipos diferentes.` };
  if (parts.some(part => !Number.isInteger(part.weight) || part.weight < 1 || part.weight > 100)) return { error: 'O peso de cada arquétipo é um inteiro de 1 a 100.' };
  const excluded = new Set((current.limits?.skills ?? []).filter(limit => limit.excluded).map(limit => limit.id));
  const single = parts.length === 1 ? parts[0].item : undefined;
  const skillWeights = itemWeights(parts, skillIds, item => item.skills, item => item.lesserSkills ?? []).filter(item => !excluded.has(item.id));
  const masteryWeights = itemWeights(parts, masteryIds, item => item.masteries, item => item.lesserMasteries ?? []);
  // Um arquétipo sozinho usa os campos que já existem: especialização e prioridades. A mistura precisa de um peso por item.
  const only = <T extends { id: string; weight: number }>(items: T[]) => single ? items.filter(item => item.weight === lesser) : items.some(item => item.weight !== items[0].weight) ? items : [];
  const priorities = (items: { id: string; weight: number }[]) => single ? items.filter(item => item.weight === preferred).map(item => item.id) : [];
  const attributes = Array.from({ length: 6 }, (_, kind) => {
    const { minimum, maximum } = (current.limits?.attributes ?? []).find(limit => limit.kind === kind) ?? {};
    // Generalista sozinho escreve os seis pesos iguais: é preferência por equilíbrio, não trava, e não impede a especialização extrema (D09-048, 26/12/2026).
    const weight = single && single.strength !== 0 ? undefined : attributeWeights(parts)[kind];
    return { kind, ...(minimum !== undefined && { minimum }), ...(maximum !== undefined && { maximum }), ...(weight !== undefined && { weight }) };
  }).filter(limit => Object.keys(limit).length > 1);
  const skills = skillIds.map(id => {
    const { minimum, maximum } = (current.limits?.skills ?? []).find(limit => limit.id === id) ?? {}, weight = only(skillWeights).find(item => item.id === id)?.weight;
    return { id, ...(excluded.has(id) && { excluded: true as const }), ...(minimum !== undefined && { minimum }), ...(maximum !== undefined && { maximum }), ...(weight !== undefined && { weight }) };
  }).filter(limit => Object.keys(limit).length > 1);
  // Família com faixa do mestre não vira prioridade: os dois pesos juntos não têm leitura única.
  const held = (current.limits?.masteries ?? []).filter(limit => limit.minimum !== undefined || limit.maximum !== undefined).map(limit => limit.id);
  const skillPriorities = priorities(skillWeights), masteryPriorities = priorities(masteryWeights).filter(id => !held.includes(id));
  // Peso é do arquétipo; faixa e posto fixo são do mestre e continuam.
  const bounded = new Map((current.limits?.masteries ?? []).filter(limit => limit.minimum !== undefined || limit.maximum !== undefined).map(limit => [limit.id, limit]));
  const chosenMasteries = only(masteryWeights), masteries = [...chosenMasteries.map(item => ({ ...bounded.get(item.id), ...item })), ...[...bounded.values()].filter(item => !chosenMasteries.some(own => own.id === item.id)).map(item => ({ ...item, weight: 1 }))];
  const role = roleOf(asked, current.limits?.role);
  const limits = normalizeQuickLimits({ attributes, skills, masteries, ...(role !== undefined && { role }), ...(current.limits?.secondary && { secondary: current.limits.secondary }),
    ...(current.limits?.skillGroups && { skillGroups: current.limits.skillGroups }), ...(current.limits?.training && { training: current.limits.training }), ...(current.limits?.voxRank && { voxRank: current.limits.voxRank }) }, skillPriorities, masteryPriorities);
  if (limits === null) return { error: 'Os limites do formulário não combinam com o arquétipo. Confira-os; nada foi mudado.' };
  const recipe: TemplateRecipe = { ...current, specialization: single?.strength ?? 0, primary: [...(single?.primary ?? [])], secondary: [...(single?.secondary ?? [])],
    skillPriorities: skillPriorities.length ? skillPriorities : undefined, masteryPriorities: masteryPriorities.length ? masteryPriorities : undefined, limits };
  return { recipe, kept: [...excluded].filter(id => parts.some(part => [...part.item.skills, ...(part.item.lesserSkills ?? [])].includes(id))) };
}

// Reconhece um arquétipo inteiro pelas preferências da receita. Mistura e ajuste à mão não recebem nome.
export function archetypeOf(recipe: Pick<TemplateRecipe, 'specialization' | 'primary' | 'secondary' | 'skillPriorities' | 'masteryPriorities' | 'limits'>): string | undefined {
  const same = (a: readonly (string | number)[] = [], b: readonly (string | number)[] = []) => a.length === b.length && a.every(value => b.includes(value));
  if (recipe.limits?.attributes?.some(limit => limit.weight !== undefined)) return undefined;
  const weighted = (items: { id: string; weight?: number }[] = []) => items.filter(item => item.weight !== undefined).map(item => `${item.id}:${item.weight}`);
  return all.find(item => item.strength !== 0 && item.strength === recipe.specialization && same(item.primary, recipe.primary) && same(item.secondary, recipe.secondary)
    && same(item.skills, recipe.skillPriorities) && same(item.masteries, recipe.masteryPriorities)
    && same((item.lesserSkills ?? []).map(id => `${id}:${lesser}`), weighted(recipe.limits?.skills)) && same((item.lesserMasteries ?? []).map(id => `${id}:${lesser}`), weighted(recipe.limits?.masteries)))?.label;
}

// D09-035: arquétipo do mestre, guardado por campanha e com versões. A receita é a mesma dos quinze, sem nome nem nota.
export type ArchetypeRecipe = { strength: number; primary: number[]; secondary: number[]; skills: string[]; masteries: string[]; lesserSkills?: string[]; lesserMasteries?: string[] };
export function archetypeProblem(recipe: ArchetypeRecipe, skillIds: string[], masteryIds: string[]): string {
  const kinds = [...recipe.primary, ...recipe.secondary], count = recipe.strength === 0 ? 0 : 2;
  if (![0, 50, 75].includes(recipe.strength) || recipe.primary.length !== count || recipe.secondary.length !== count || new Set(kinds).size !== kinds.length || kinds.some(kind => !Number.isInteger(kind) || kind < 0 || kind > 5))
    return 'Escolha dois atributos principais e dois secundários, todos diferentes, ou força equilibrada sem nenhum.';
  const listed = (main: string[], lesser: string[] | undefined, known: string[]) => lesser?.length !== 0 && new Set([...main, ...(lesser ?? [])]).size === main.length + (lesser?.length ?? 0) && [...main, ...(lesser ?? [])].every(id => known.includes(id));
  if (!listed(recipe.skills, recipe.lesserSkills, skillIds) || !listed(recipe.masteries, recipe.lesserMasteries, masteryIds)) return 'Uma perícia ou maestria está repetida ou não existe.';
  return recipe.strength === 0 && recipe.skills.length + recipe.masteries.length + (recipe.lesserSkills?.length ?? 0) + (recipe.lesserMasteries?.length ?? 0) === 0 ? 'Sem nenhuma preferência já existe o Generalista. Marque ao menos uma.' : '';
}
export const ownArchetype = (recipe: ArchetypeRecipe, label: string): Archetype => ({ label, strength: recipe.strength as Archetype['strength'], primary: recipe.primary, secondary: recipe.secondary, skills: recipe.skills, masteries: recipe.masteries,
  ...(recipe.lesserSkills && { lesserSkills: recipe.lesserSkills }), ...(recipe.lesserMasteries && { lesserMasteries: recipe.lesserMasteries }) });
