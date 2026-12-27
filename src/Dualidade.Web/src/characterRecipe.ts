import type { Sheet } from './mesa';
import { racialFamilies, racialMasteries } from './racialAbilities.ts';
import { conventionalMasteries, originNature, type AttributeLimit, type MasteryLimit, type SkillLimit, originLevelCap, originPresets, parseGeneticsForm, parseLevelsForm, parseLimitsForm, weighsAttributes, type OriginPreset } from './generationReview.ts';
import { fromQuickTemplate, toQuickTemplate, type TemplateRecipe } from './templateLibrary.ts';
import { parseExtremeChance } from './extreme.ts';
import { parseOptimizationForm } from './optimization.ts';
import { parseVariabilityForm } from './variability.ts';

// D09-167: receita a partir de um personagem que já existe. Só monta a receita; quem grava é a biblioteca, quando o mestre salvar.
// Relíquia, Inata, Avatar, Primeiro Eco, Imortalidade, nomes e textos não têm lugar aqui, porque a receita não tem campo para eles.
export type Choice = 'keep' | 'fix' | 'range' | 'prefer' | 'draw';
export const choiceNames: Record<Choice, string> = { keep: 'Deixar como está no formulário', fix: 'Fixar o valor da ficha', range: 'Definir uma faixa de postos', prefer: 'Virar preferência', draw: 'Sortear livre' };
// Options vazio: a parte não pode vir desta ficha, e why diz o motivo.
export type RankRange = { minimum: number; maximum: number };
export type Offer = { id: string; label: string; value: string; options: Choice[]; why?: string };

const stages = ['unawareness', 'conflict', 'coexistence', 'acceptance-empty', 'assimilation-empty'];
// undefined é Humano Marcial, que na receita é a ausência de origem. String é o motivo de não caber.
export function originOf(sheet: Sheet): { preset: OriginPreset | undefined } | string {
  const own = sheet.private;
  if (!own?.racialIdentity || own.racialIdentity.origin === null) return 'A origem não está registrada na ficha.';
  // historicalClass já vem projetada pelo servidor (SheetRules.Class), com o acesso vigente. Avatar, Primeiro Eco, nível e teto não mudam a classe.
  if (own.historicalClass !== 0 && own.historicalClass !== 1) return 'A classe não está registrada na ficha.';
  const supernatural = own.historicalClass === 1;
  const { origin, nature, stage } = own.racialIdentity;
  if (origin === 0) return supernatural ? 'Humano Sobrenatural não tem origem correspondente na receita.' : { preset: undefined };
  if (origin === 1) {
    if (supernatural) return 'Híbrido Sobrenatural não tem origem correspondente na receita.';
    const preset = `hybrid-${nature === 1 ? 'demonic' : nature === 2 ? 'divine' : ''}-${stage === null ? '' : stages[stage]}`;
    return Object.hasOwn(originPresets, preset) ? { preset: preset as OriginPreset } : 'Falta a natureza ou o estágio do híbrido na ficha.';
  }
  if (origin === 2 && supernatural) return { preset: 'pure-demon' };
  if (origin === 3 && supernatural) return { preset: 'pure-goddess' };
  return origin === 4 ? 'Profano exige plano individual e não vai para template.' : 'A origem e a classe registradas não têm correspondência na receita.';
}

const invested = (sheet: Sheet, kind: number) => sheet.investments.find(item => item.kind === kind)?.investedPoints ?? 0;
const points = (sheet: Sheet, id: string) => sheet.skills.find(item => item.id === id)?.points ?? 0;
// O posto que conta é o final da ficha, comprado ou aprendido: fixar Mestre exige Mestre. O que foi aprendido lá é comprado aqui, com os pontos do NPC novo.
const rankOf = (sheet: Sheet, id: string) => sheet.masteries.find(item => item.groupId === id);
const rankText = (sheet: Sheet, id: string) => { const own = rankOf(sheet, id); return own?.rank ? `posto ${own.rank}${own.rank > own.purchasedPoints ? `, sendo ${own.rank - own.purchasedPoints} de aprendizado ou treino` : ''}` : 'sem posto'; };
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });

export function characterOffers(sheet: Sheet, attributes: string[], skills: Record<string, string>): Record<'general' | 'attributes' | 'skills' | 'masteries', Offer[]> {
  const single = (id: string, label: string, value: string, why?: string): Offer => ({ id, label, value, options: why ? [] : ['keep', 'fix'], ...(why && { why }) });
  const origin = originOf(sheet), secrets = sheet.private?.secrets;
  return {
    general: [
      single('origin', 'Origem', typeof origin === 'string' ? 'não vai' : origin.preset ? originPresets[origin.preset] : 'Humano · Marcial', typeof origin === 'string' ? origin : undefined),
      single('level', 'Nível', String(sheet.level)),
      single('potential', 'Potencial', secrets ? number(secrets.potential) : 'não registrado', secrets ? undefined : 'O Potencial não está à vista.'),
      single('energyStock', 'Estoque de Energy', secrets?.energyStock == null ? 'não registrado' : number(secrets.energyStock), secrets?.energyStock == null ? 'O estoque não está registrado na ficha.' : undefined),
    ],
    attributes: sheet.attributes.map(item => {
      const spent = invested(sheet, item.kind), whole = Number.isInteger(item.base) && item.base >= 1;
      return { id: `attribute-${item.kind}`, label: attributes[item.kind], value: `${number(item.base)}, com ${number(spent)} investidos`,
        options: ['keep', ...(whole ? ['fix' as const] : []), ...(spent > 0 ? ['prefer' as const] : []), 'draw'] };
    }),
    // Vox e racial entram só com posto exato: Vox é um pedido próprio da receita, e a racial é distribuída pelo papel do NPC.
    masteries: [...Object.entries(conventionalMasteries).map(([id, label]): Offer => ({ id: `mastery-${id}`, label, value: rankText(sheet, id), options: ['keep', 'fix', 'range', ...(rankOf(sheet, id)?.rank ? ['prefer' as const] : []), 'draw'] })),
      { id: 'mastery-vox', label: 'Vox', value: rankText(sheet, 'vox'), options: ['keep', ...(rankOf(sheet, 'vox')?.rank ? ['fix' as const] : []), 'draw'] },
      ...racialFamilies.filter(item => rankOf(sheet, item.mastery)?.rank).map((item): Offer => ({ id: `mastery-${item.mastery}`, label: item.name, value: rankText(sheet, item.mastery), options: ['keep', 'fix', 'draw'] }))],
    skills: Object.entries(skills).map(([id, label]) => {
      const amount = points(sheet, id);
      return { id: `skill-${id}`, label, value: String(amount), options: ['keep', 'fix', ...(amount > 0 ? ['prefer' as const] : []), 'draw'] };
    }),
  };
}

// Lê o formulário aberto, sem conferir o conjunto: a conferência é feita depois de juntar com a ficha.
export function readRecipeForm(data: FormData, level: number, specialization: number, originPreset?: OriginPreset): TemplateRecipe | null {
  const text = (name: string) => String(data.get(name) ?? '');
  const priorities = data.getAll('skillPriority').map(String), masteries = data.getAll('masteryPriority').map(String);
  const genetics = parseGeneticsForm(text('potentialChoices'), text('stockMinimum'), text('stockMaximum'), text('stockMode'), { curve: text('stockCurve'), spread: text('stockSpread'), weight: text('stockWeight'), others: text('stockOthers') });
  const limits = parseLimitsForm(text, priorities, masteries), levelChoices = parseLevelsForm(text('levelChoices'), originLevelCap(originPreset)), variabilityOverrides = parseVariabilityForm(text);
  const extremeChance = parseExtremeChance(text('extremeChance')), optimization = parseOptimizationForm(text, Object.keys(conventionalMasteries));
  if (genetics === null || limits === null || levelChoices === null || variabilityOverrides === null || extremeChance === null || optimization === null || [text('potential'), text('energyStock'), text('variability')].some(value => value.trim() === '')) return null;
  const kinds = (names: string[]) => specialization ? names.map(name => Number(text(name))) : [];
  return { level, potential: Number(text('potential')), energyStock: Number(text('energyStock')), variability: Number(text('variability')), variabilityOverrides, specialization,
    primary: kinds(['primary1', 'primary2']), secondary: kinds(['secondary1', 'secondary2']), ...(priorities.length && { skillPriorities: priorities }), ...(masteries.length && { masteryPriorities: masteries }),
    ...(genetics && { genetics }), ...(limits && { limits }), ...(levelChoices && { levelChoices }), ...(originPreset && { originPreset }), ...(extremeChance !== undefined && { extremeChance }), ...(optimization && { optimization }) };
}

export function applyCharacter(current: TemplateRecipe, sheet: Sheet, choices: Record<string, Choice>, skillLabels: Record<string, string>, ranges: Record<string, RankRange> = {}): { recipe: TemplateRecipe } | { error: string } {
  const offers = Object.values(characterOffers(sheet, [], skillLabels)).flat();
  const taken = Object.entries(choices).filter(([, choice]) => choice !== 'keep');
  if (taken.length === 0) return { error: 'Escolha pelo menos uma parte da ficha.' };
  if (taken.some(([id, choice]) => !offers.find(offer => offer.id === id)?.options.includes(choice))) return { error: 'Uma das escolhas não vale para esta ficha. Confira e tente de novo.' };
  const chosen = (id: string) => choices[id] ?? 'keep';
  const next: TemplateRecipe = { ...current };
  let { potentialChoices, stockRange } = current.genetics ?? {};
  if (chosen('origin') === 'fix') next.originPreset = (originOf(sheet) as { preset: OriginPreset | undefined }).preset;
  if (chosen('level') === 'fix') { next.level = sheet.level; next.levelChoices = undefined; }
  if (chosen('potential') === 'fix') { next.potential = sheet.private!.secrets.potential; potentialChoices = undefined; }
  if (chosen('energyStock') === 'fix') { next.energyStock = sheet.private!.secrets.energyStock!; stockRange = undefined; }
  next.genetics = potentialChoices || stockRange ? { ...(potentialChoices && { potentialChoices }), ...(stockRange && { stockRange }) } : undefined;

  // A escolha troca tudo o que o formulário dizia daquele item: limite, peso e prioridade.
  const attributes: AttributeLimit[] = [...(current.limits?.attributes ?? []).filter(limit => chosen(`attribute-${limit.kind}`) === 'keep'), ...sheet.attributes.flatMap((item): AttributeLimit[] => {
    const choice = chosen(`attribute-${item.kind}`);
    return choice === 'fix' ? [{ kind: item.kind, minimum: item.base, maximum: item.base }] : choice === 'prefer' ? [{ kind: item.kind, weight: invested(sheet, item.kind) }] : [];
  })].sort((a, b) => a.kind - b.kind);
  const skills: SkillLimit[] = [...(current.limits?.skills ?? []).filter(limit => chosen(`skill-${limit.id}`) === 'keep'), ...Object.keys(skillLabels).flatMap((id): SkillLimit[] => {
    const choice = chosen(`skill-${id}`), amount = points(sheet, id);
    return choice === 'fix' ? [{ id, minimum: amount, maximum: amount }] : choice === 'prefer' ? [{ id, weight: amount }] : [];
  })].sort((a, b) => a.id < b.id ? -1 : 1);
  const families = Object.keys(conventionalMasteries), preferred = [...(current.masteryPriorities ?? []).filter(id => chosen(`mastery-${id}`) === 'keep'), ...families.filter(id => chosen(`mastery-${id}`) === 'prefer')].sort();
  next.masteryPriorities = preferred.length ? preferred : undefined;
  const groups: MasteryLimit[] = [...(current.limits?.masteries ?? []).filter(limit => chosen(`mastery-${limit.id}`) === 'keep'), ...[...families, ...Object.keys(racialMasteries)].flatMap((id): MasteryLimit[] => {
    const choice = chosen(`mastery-${id}`), rank = rankOf(sheet, id)?.rank ?? 0;
    return choice === 'fix' ? [{ id, weight: 1, minimum: rank, maximum: rank }] : choice === 'range' ? [{ id, weight: 1, ...(ranges[`mastery-${id}`] ?? { minimum: rank, maximum: 5 }) }] : [];
  })].sort((a, b) => a.id < b.id ? -1 : 1);
  if (groups.some(limit => limit.minimum !== undefined && limit.maximum !== undefined && limit.minimum > limit.maximum)) return { error: 'Numa das faixas de maestria o posto mínimo passa do máximo.' };
  const racial = racialFamilies.find(item => chosen(`mastery-${item.mastery}`) === 'fix');
  if (racial && originNature(next.originPreset) !== racial.nature) return { error: `${racial.name} não cabe na origem da receita. Fixe a origem da ficha junto, ou não leve este posto.` };
  const voxRank = chosen('mastery-vox') === 'fix' ? rankOf(sheet, 'vox')!.rank : chosen('mastery-vox') === 'draw' ? undefined : current.limits?.voxRank;
  // Quem distribui posto racial é o papel do NPC: sem nenhum no formulário, vale Generalista.
  const role = current.limits?.role ?? (racial ? 0 : undefined);
  next.limits = attributes.length || skills.length || groups.length || role !== undefined || current.limits?.secondary || current.limits?.skillGroups || current.limits?.training || voxRank ? { ...(attributes.length && { attributes }), ...(skills.length && { skills }), ...(groups.length && { masteries: groups }), ...(current.limits?.secondary && { secondary: current.limits.secondary }),
    ...(current.limits?.skillGroups && { skillGroups: current.limits.skillGroups }), ...(current.limits?.training && { training: current.limits.training }), ...(voxRank && { voxRank }), ...(role !== undefined && { role }) } : undefined;
  const priorities = current.skillPriorities?.filter(id => chosen(`skill-${id}`) === 'keep');
  next.skillPriorities = priorities?.length ? priorities : undefined;

  if (next.specialization && weighsAttributes(next.limits)) return { error: 'A especialização do formulário já define o peso dos seis atributos. Deixe-a em Equilibrado ou não use preferência de atributo.' };
  const cap = originLevelCap(next.originPreset);
  if (next.level > cap) return { error: `O template desta origem vai até o nível ${cap}. Deixe o nível como está no formulário, com um valor até ${cap}.` };
  const checked = toQuickTemplate(next);
  return checked ? { recipe: fromQuickTemplate(checked) } : { error: 'A receita que resultaria não é válida. Confira os campos do formulário. Nada foi mudado.' };
}
