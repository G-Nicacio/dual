import { stockFields, stockText } from './stockCurve.ts';
import { racialMasteries } from './racialAbilities.ts';
import { conventionalMasteries, exportQuickTemplate, limitText, masteryName, roleNames, originPresets, parseQuickTemplate, type LevelChoice, type QuickGenetics, type QuickLimits, type OriginPreset, type QuickPreview, type QuickTemplate } from './generationReview.ts';
import { secondaryFields, secondaryText } from './secondaryTraining.ts';
import { groupsAndTrainingFields, groupText, trainingText } from './groupsAndTraining.ts';
import { optimizationFields, optimizationText, type Optimization } from './optimization.ts';
import { stockPresetOf } from './stockPresets.ts';
import { variabilityFields, variabilityText, type VariabilityOverrides } from './variability.ts';

// Mesmos nomes do servidor: cada parte é herdada ou definida por inteiro.
export const templateParts = { origin: 'Origem', level: 'Nível', potential: 'Potencial', energyStock: 'Estoque de Energy', variability: 'Variabilidade',
  specialization: 'Especialização', skillPriorities: 'Perícias prioritárias', masteryPriorities: 'Maestrias prioritárias', limits: 'Limites' } as const;
export type TemplatePart = keyof typeof templateParts;
export const partNames = Object.keys(templateParts) as TemplatePart[];
export type TemplateRecipe = { level: number; potential: number; energyStock: number; variability: number; specialization: number; primary: number[]; secondary: number[];
  skillPriorities?: string[]; masteryPriorities?: string[]; genetics?: QuickGenetics; limits?: QuickLimits; levelChoices?: LevelChoice[]; originPreset?: OriginPreset; variabilityOverrides?: VariabilityOverrides; extremeChance?: number; optimization?: Optimization };
export type TemplatePin = { templateId: string; revision: number };
export type TemplateParent = TemplatePin & { name: string | null; latestRevision: number };
// D09-158: conjuntos guardados que acompanham o template, cada um numa versão. Só referência; usar é um gesto do mestre na preparação.
export type TemplateSet = { setId: string; revision: number; name?: string; latestRevision?: number };
export const kitNames = { equipment: 'Equipamento', talents: 'Preferências de talento', archetype: 'Arquétipo próprio' } as const;
export type KitPart = keyof typeof kitNames;
export type TemplateKit = Partial<Record<KitPart, TemplateSet>>;
export const kitParts = Object.keys(kitNames) as KitPart[];
export const kitRequest = (kit: TemplateKit | undefined): TemplateKit | undefined => {
  const pins = kitParts.flatMap(part => kit?.[part] ? [[part, { setId: kit[part].setId, revision: kit[part].revision }] as const] : []);
  return pins.length ? Object.fromEntries(pins) : undefined;
};
export const setText = (set: TemplateSet) => set.name === undefined ? 'conjunto que não pôde ser lido' : `“${set.name}”, versão ${set.revision}${(set.latestRevision ?? set.revision) > set.revision ? ` (já existe a ${set.latestRevision})` : ''}`;
export type LibraryTemplate = TemplatePin & { kit?: TemplateKit; latestRevision: number; name?: string; parents: TemplateParent[]; own: TemplatePart[];
  recipe?: TemplateRecipe; sources?: Record<TemplatePart, TemplatePin>; problem?: string };
export type TemplatePage = { currentCampaignRevision: number; items: LibraryTemplate[]; unreadable: number; next: string | null };

export function partValue(recipe: TemplateRecipe, part: TemplatePart): unknown {
  switch (part) {
    case 'origin': return recipe.originPreset ?? null;
    case 'level': return [recipe.level, recipe.levelChoices?.map(choice => [choice.level, choice.weight]) ?? null];
    case 'potential': return [recipe.potential, recipe.genetics?.potentialChoices?.map(choice => [choice.potential, choice.weight]) ?? null];
    case 'energyStock': return [recipe.energyStock, recipe.genetics?.stockRange ? stockFields(recipe.genetics.stockRange) : null];
    case 'variability': return [recipe.variability, recipe.variabilityOverrides ? [recipe.variabilityOverrides.attributes, recipe.variabilityOverrides.skills, recipe.variabilityOverrides.masteries] : null, recipe.optimization ? optimizationFields(recipe.optimization) : null];
    case 'specialization': return [recipe.specialization, recipe.primary, recipe.secondary, recipe.extremeChance ?? null];
    case 'skillPriorities': return recipe.skillPriorities ?? null;
    case 'masteryPriorities': return recipe.masteryPriorities ?? null;
    case 'limits': return recipe.limits ? [recipe.limits.attributes?.map(limit => [limit.kind, limit.minimum, limit.maximum, limit.weight]) ?? null,
      recipe.limits.skills?.map(limit => [limit.id, limit.minimum, limit.maximum, limit.weight, limit.excluded]) ?? null, recipe.limits.masteries?.map(limit => [limit.id, limit.weight]) ?? null, recipe.limits.secondary ? [recipe.limits.secondary.percent, recipe.limits.secondary.skillPoints ?? null, recipe.limits.secondary.masteryRank ?? null] : null, recipe.limits.skillGroups ?? null, recipe.limits.training ?? null, recipe.limits.voxRank ?? null] : null;
  }
}
const samePart = (left: TemplateRecipe, right: TemplateRecipe, part: TemplatePart) => JSON.stringify(partValue(left, part)) === JSON.stringify(partValue(right, part));

// A receita da biblioteca passa pela mesma conferência do template portátil; o que não passa não é usado.
export function toQuickTemplate(recipe: TemplateRecipe): QuickTemplate | null {
  return parseQuickTemplate(JSON.stringify({ format: 'dualidade.quick-template.v1', recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, ...recipe }));
}
export function recipeOf(preview: QuickPreview): TemplateRecipe | null {
  const template = parseQuickTemplate(exportQuickTemplate(preview) ?? '');
  return template && fromQuickTemplate(template);
}
export function fromQuickTemplate(template: QuickTemplate): TemplateRecipe {
  const { level, potential, energyStock, variability, specialization, primary, secondary, skillPriorities, masteryPriorities, genetics, limits, levelChoices, originPreset, variabilityOverrides, extremeChance, optimization } = template;
  return { level, potential, energyStock, variability, specialization, primary, secondary, ...(skillPriorities && { skillPriorities }), ...(masteryPriorities && { masteryPriorities }),
    ...(genetics && { genetics }), ...(limits && { limits }), ...(levelChoices && { levelChoices }), ...(originPreset && { originPreset }), ...(variabilityOverrides && { variabilityOverrides }), ...(extremeChance !== undefined && { extremeChance }), ...(optimization && { optimization }) };
}

// O que cada parte faz ao salvar sobre estas bases: vem delas, difere delas, ou elas divergem entre si e o valor atual decide.
export type PartPlan = { part: TemplatePart; from: 'base' | 'own' | 'conflict' };
export function planParts(recipe: TemplateRecipe, bases: TemplateRecipe[]): PartPlan[] {
  return partNames.map(part => ({ part, from: bases.length === 0 ? 'own'
    : bases.some(base => !samePart(base, bases[0], part)) ? 'conflict' : samePart(recipe, bases[0], part) ? 'base' : 'own' }));
}
// Trazer versões novas das bases: o que o template define continua dele, o resto muda. Bases que divergem não têm resposta única.
export function rebase(template: LibraryTemplate, bases: TemplateRecipe[]): { recipe: TemplateRecipe; changed: TemplatePart[] } | { conflict: TemplatePart[] } | null {
  const { recipe, own } = template;
  if (!recipe || bases.length === 0) return null;
  const inherited = partNames.filter(part => !own.includes(part));
  const conflict = inherited.filter(part => bases.some(base => !samePart(base, bases[0], part)));
  if (conflict.length) return { conflict };
  const pick = (part: TemplatePart) => own.includes(part) ? recipe : bases[0];
  const potentialChoices = pick('potential').genetics?.potentialChoices, stockRange = pick('energyStock').genetics?.stockRange;
  const next = toQuickTemplate({ level: pick('level').level, levelChoices: pick('level').levelChoices, potential: pick('potential').potential, energyStock: pick('energyStock').energyStock,
    variability: pick('variability').variability, variabilityOverrides: pick('variability').variabilityOverrides, optimization: pick('variability').optimization, specialization: pick('specialization').specialization, primary: pick('specialization').primary, secondary: pick('specialization').secondary, extremeChance: pick('specialization').extremeChance,
    skillPriorities: pick('skillPriorities').skillPriorities, masteryPriorities: pick('masteryPriorities').masteryPriorities, limits: pick('limits').limits, originPreset: pick('origin').originPreset,
    ...(potentialChoices || stockRange ? { genetics: { ...(potentialChoices && { potentialChoices }), ...(stockRange && { stockRange }) } } : {}) });
  if (!next) return null;
  const merged = fromQuickTemplate(next);
  return { recipe: merged, changed: partNames.filter(part => !samePart(recipe, merged, part)) };
}

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
export function partText(recipe: TemplateRecipe, part: TemplatePart, attributes: string[], skills: Record<string, string>): string {
  const names = (ids: string[] | undefined, table: Record<string, string>) => ids?.map(id => table[id] ?? id).join(', ') ?? 'nenhuma';
  switch (part) {
    case 'origin': return recipe.originPreset ? originPresets[recipe.originPreset] : 'Humano · Marcial';
    case 'level': return recipe.levelChoices ? `sorteado (${recipe.levelChoices.map(item => `N${item.level} peso ${item.weight}`).join(', ')})` : String(recipe.level);
    case 'potential': return recipe.genetics?.potentialChoices ? `sorteado (${recipe.genetics.potentialChoices.map(item => `${number(item.potential)} peso ${item.weight}`).join(', ')})` : number(recipe.potential);
    case 'energyStock': return recipe.genetics?.stockRange ? `sorteado ${stockText(recipe.genetics.stockRange)}` : number(recipe.energyStock);
    case 'variability': return variabilityText(recipe, number) + (recipe.optimization ? `; escolha inteligente: ${optimizationText(recipe.optimization, attributes, conventionalMasteries)}` : '');
    case 'specialization': return (recipe.specialization === 0 ? 'equilibrada' : `${recipe.specialization}%, primários ${recipe.primary.map(kind => attributes[kind]).join(' e ')}, secundários ${recipe.secondary.map(kind => attributes[kind]).join(' e ')}`)
      + (recipe.extremeChance === undefined ? '' : `, com ${number(recipe.extremeChance)}% de chance de ser extrema`);
    case 'skillPriorities': return names(recipe.skillPriorities, skills);
    case 'masteryPriorities': return names(recipe.masteryPriorities, conventionalMasteries);
    case 'limits': return [...(recipe.limits?.attributes ?? []).map(limit => `${attributes[limit.kind]} ${limitText(limit)}`),
      ...(recipe.limits?.skills ?? []).map(limit => `${skills[limit.id] ?? limit.id} ${limitText(limit)}`),
      ...(recipe.limits?.masteries ?? []).map(limit => `${masteryName(limit.id)} ${limitText(limit)}`),
      ...(recipe.limits?.secondary ? [secondaryText(recipe.limits.secondary)] : []), ...(recipe.limits?.skillGroups ?? []).map(item => groupText(item, skills)), ...(recipe.limits?.training ?? []).map(item => trainingText(item, conventionalMasteries)),
      ...(recipe.limits?.voxRank ? [`maestria de Vox no posto ${recipe.limits.voxRank}`] : []), ...(recipe.limits?.role === undefined ? [] : [`papel ${roleNames[recipe.limits.role]}`])].join(', ') || 'nenhum';
  }
}

// Campos não controlados do formulário da receita. Origem, nível e especialização são estado da tela e não entram aqui.
export function recipeFormValues(recipe: TemplateRecipe): { fields: Record<string, string>; checked: string[] } {
  const fields: Record<string, string> = { potential: String(recipe.potential), energyStock: String(recipe.energyStock), variability: String(recipe.variability), ...variabilityFields(recipe), ...optimizationFields(recipe.optimization), extremeChance: String(recipe.extremeChance ?? '').replace('.', ','),
    levelChoices: recipe.levelChoices?.map(item => `${item.level};${item.weight}`).join('\n') ?? '',
    potentialChoices: recipe.genetics?.potentialChoices?.map(item => `${item.potential};${item.weight}`).join('\n') ?? '',
    ...stockFields(recipe.genetics?.stockRange),
    stockPreset: stockPresetOf(recipe.genetics?.stockRange) };
  if (recipe.specialization) Object.assign(fields, { primary1: String(recipe.primary[0]), primary2: String(recipe.primary[1]), secondary1: String(recipe.secondary[0]), secondary2: String(recipe.secondary[1]) });
  const bounds = (prefix: string, limit: { minimum?: number; maximum?: number; weight?: number }) => {
    if (limit.minimum !== undefined) fields[`${prefix}-min`] = String(limit.minimum);
    if (limit.maximum !== undefined) fields[`${prefix}-max`] = String(limit.maximum);
    if (limit.weight !== undefined) fields[`${prefix}-weight`] = String(limit.weight);
  };
  recipe.limits?.attributes?.forEach(limit => bounds(`limit-attribute-${limit.kind}`, limit));
  recipe.limits?.skills?.forEach(limit => bounds(`limit-skill-${limit.id}`, limit));
  recipe.limits?.masteries?.forEach(limit => {
    if (Object.hasOwn(racialMasteries, limit.id)) fields[`limit-mastery-${limit.id}-exact`] = String(limit.minimum);
    else bounds(`limit-mastery-${limit.id}`, limit);
  });
  const extra = groupsAndTrainingFields(recipe.limits?.skillGroups, recipe.limits?.training);
  Object.assign(fields, secondaryFields(recipe.limits?.secondary), extra.fields, recipe.limits?.voxRank && { 'vox-rank': String(recipe.limits.voxRank) }, { role: String(recipe.limits?.role ?? '') });
  return { fields, checked: [...(recipe.skillPriorities ?? []).map(id => `skillPriority=${id}`), ...(recipe.masteryPriorities ?? []).map(id => `masteryPriority=${id}`),
    ...(recipe.limits?.skills ?? []).filter(limit => limit.excluded).map(limit => `limit-skill-${limit.id}-excluded=on`), ...extra.checked] };
}
// Preenche o que o template define e esvazia o que ele não define. A seed é do lote, não do template: fica como está.
export function fillRecipeForm(form: HTMLFormElement, recipe: TemplateRecipe) {
  const { fields, checked } = recipeFormValues(recipe);
  for (const control of Array.from(form.elements)) {
    if (!(control instanceof HTMLInputElement || control instanceof HTMLTextAreaElement || control instanceof HTMLSelectElement) || !control.name) continue;
    if (control instanceof HTMLInputElement && control.type === 'checkbox') {
      if (control.name === 'skillPriority' || control.name === 'masteryPriority' || control.name.startsWith('limit-')) control.checked = checked.includes(`${control.name}=${control.value}`);
    } else if (Object.hasOwn(fields, control.name)) control.value = fields[control.name];
    else if (control.name.startsWith('limit-')) control.value = '';
  }
}

// O que não passa na conferência local fica na lista, com o motivo, mas não pode ser usado.
export function checkTemplate(item: LibraryTemplate): LibraryTemplate {
  const usable = item.recipe !== undefined && item.problem === undefined && toQuickTemplate(item.recipe) !== null && partNames.every(part => item.sources?.[part] !== undefined);
  return usable ? item : { ...item, recipe: undefined, problem: item.problem ?? 'template_revision_unreadable' };
}
