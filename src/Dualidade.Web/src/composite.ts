import { matchesQuickTemplate, type QuickPreview, type DraftRow } from './generationReview.ts';
import { partNames, partValue, toQuickTemplate, type TemplatePart, type TemplateRecipe } from './templateLibrary.ts';

// Cota exata é contagem: o lote sai com estes números ou aparece como faltando. Peso só influencia o sorteio.
export type QuotaAxis = 'none' | 'level' | 'potential';
export type CompositeGroup = { name: string; quantity: number; recipe: TemplateRecipe; levels?: { level: number; count: number }[]; potentials?: { potential: number; count: number }[] };
export type CompositeRequest = { expectedRevision: number; seed: string; groups: CompositeGroup[] };
export type CompositePart = { level?: number; potential?: number; requested: number; seed: string; preview?: QuickPreview; error?: string };
export type CompositeGroupResult = { name: string; requested: number; generated: number; parts: CompositePart[] };
export type CompositeResult = { campaignRevision: number; seed: string; recipeVersion: string; algorithmVersion: number; requested: number; generated: number; groups: CompositeGroupResult[] };

export const maximumGroups = 8, maximumCandidates = 20;

// "valor;quantidade" por linha. Percentual, valor repetido e quantidade zero não têm contagem exata: recusa.
export function parseCounts(text: string, axis: 'level' | 'potential'): { value: number; count: number }[] | null {
  const lines = text.split('\n').map(line => line.trim()).filter(Boolean);
  const rows = lines.map(line => {
    const match = (axis === 'level' ? /^([1-9]\d?)\s*;\s*([1-9]\d?)$/ : /^(\d{1,2}(?:[.,]\d{1,6})?)\s*;\s*([1-9]\d?)$/).exec(line);
    return match ? { value: Number(match[1].replace(',', '.')), count: Number(match[2]) } : null;
  });
  if (rows.length === 0 || rows.some(row => row === null) || new Set(rows.map(row => row!.value)).size !== rows.length) return null;
  return rows as { value: number; count: number }[];
}

export function compositeRequest(groups: CompositeGroup[], seed: string, revision: number): CompositeRequest | string {
  if (!/^\d{1,20}$/.test(seed) || BigInt(seed) > 18446744073709551615n) return 'A seed do lote composto precisa ser um número inteiro de 64 bits.';
  if (groups.length === 0) return 'Adicione ao menos um grupo.';
  if (groups.length > maximumGroups) return `São até ${maximumGroups} grupos por lote.`;
  const clean = groups.map(group => ({ ...group, name: group.name.trim().normalize('NFC') }));
  if (clean.some(group => !group.name || group.name.length > 60)) return 'Cada grupo precisa de um nome de até 60 caracteres.';
  if (new Set(clean.map(group => group.name.toLocaleUpperCase('pt-BR'))).size !== clean.length) return 'Dois grupos têm o mesmo nome. O nome define a seed do grupo, então precisa ser único.';
  if (clean.some(group => !Number.isSafeInteger(group.quantity) || group.quantity < 1)) return 'Confira a quantidade de cada grupo.';
  if (clean.reduce((sum, group) => sum + group.quantity, 0) > maximumCandidates) return `O lote todo vai até ${maximumCandidates} candidatos.`;
  return { expectedRevision: revision, seed: BigInt(seed).toString(), groups: clean };
}

function partRecipe(group: CompositeGroup, part: CompositePart): TemplateRecipe {
  if (group.levels) return { ...group.recipe, level: part.level!, levelChoices: undefined };
  if (group.potentials) return { ...group.recipe, potential: part.potential!, genetics: group.recipe.genetics?.stockRange ? { stockRange: group.recipe.genetics.stockRange } : undefined };
  return group.recipe;
}
// A resposta só é mostrada se for exatamente o que foi pedido: grupos na ordem, cotas inteiras, e cada parte com prévia ou motivo.
export function matchesComposite(result: CompositeResult, request: CompositeRequest): boolean {
  if (result.campaignRevision !== request.expectedRevision || result.seed !== request.seed || result.groups.length !== request.groups.length) return false;
  const whole = result.groups.every((group, index) => {
    const asked = request.groups[index];
    const counts = asked.levels?.map(item => [item.level, item.count]) ?? asked.potentials?.map(item => [item.potential, item.count]) ?? [[0, asked.quantity]];
    const expected = counts.sort((left, right) => left[0] - right[0]);
    return group.name === asked.name && group.requested === asked.quantity && group.parts.length === expected.length
      && group.generated === group.parts.reduce((sum, part) => sum + (part.preview?.candidates.length ?? 0), 0)
      && group.parts.every((part, slot) => {
        if ((part.level ?? part.potential ?? 0) !== expected[slot][0] || part.requested !== expected[slot][1]
          || (part.level !== undefined) !== (asked.levels !== undefined) || (part.potential !== undefined) !== (asked.potentials !== undefined)
          || (part.preview === undefined) === (part.error === undefined)) return false;
        const template = toQuickTemplate(partRecipe(asked, part));
        return !part.preview || template !== null && matchesQuickTemplate(part.preview, template, part.seed, part.requested, request.expectedRevision);
      });
  });
  return whole && result.requested === result.groups.reduce((sum, group) => sum + group.requested, 0) && result.generated === result.groups.reduce((sum, group) => sum + group.generated, 0);
}

// Só o que muda entre as receitas pedidas; a cota aparece no lugar do valor que ela substitui.
export function recipeDifferences(groups: CompositeGroup[]): TemplatePart[] {
  const value = (group: CompositeGroup, part: TemplatePart) => JSON.stringify(part === 'level' && group.levels ? group.levels
    : part === 'potential' && group.potentials ? group.potentials : partValue(group.recipe, part));
  return partNames.filter(part => groups.some(group => value(group, part) !== value(groups[0], part)));
}

// Identidade da população, sem a revisão da campanha: gerar o mesmo lote de novo reencontra o rascunho já salvo em vez de criar outro.
const population = (preview: QuickPreview) => JSON.stringify({ ...draftRecipe(preview), expectedRevision: undefined });
export const partKey = (group: string, part: CompositePart) => part.preview ? JSON.stringify([group, population(part.preview)]) : '';
export const samePopulation = (left: QuickPreview, right: QuickPreview) => population(left) === population(right);
// O nome provisório leva o grupo para dentro do rascunho, que não guarda de que lote veio.
export function draftRows(group: CompositeGroupResult, part: CompositePart): DraftRow[] {
  const before = group.parts.slice(0, group.parts.indexOf(part)).reduce((sum, item) => sum + item.requested, 0);
  return part.preview!.candidates.map((row, index) => ({ slot: row.slot, favorite: false, selected: false, discarded: false, name: `${group.name} ${before + index + 1}`, description: null }));
}
// Uma parte nunca tem plano individual, trava ou seed de regeneração, então a receita do rascunho é só isto.
export function draftRecipe(preview: QuickPreview) {
  const { campaignRevision, seed, candidates, level, potential, energyStock, variability, specialization, primary, secondary, skillPriorities, masteryPriorities, genetics, limits, levelChoices, originPreset } = preview;
  return { expectedRevision: campaignRevision, seed, quantity: candidates.length, level, potential, energyStock, variability, specialization, primary, secondary,
    skillPriorities, masteryPriorities, genetics, limits, levelChoices, originPreset };
}
