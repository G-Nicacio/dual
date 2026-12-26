// Conjunto de equipamento do gerador: pesos por raridade digitados pelo mestre e a biblioteca de conjuntos reutilizáveis.
import { validExtremeChance } from './extreme.ts';
import type { LegendaryRecipe } from './rareEvents.ts';
import { checkEnvelope, type ReusableSet } from './reusableSets.ts';

export type EquipmentItem = { modelId: string; version: string; placement: number; quantity: number; integrity?: number; percent?: number };
export type RarityWeight = { rarity: number; weight: number };
export type EquipmentChance = { placement: number; modelId?: string | null; version?: string | null; chance: number };
export type EquipmentRecipe = { assisted: boolean; items: EquipmentItem[]; rarityWeights?: RarityWeight[]; legendary?: LegendaryRecipe };
type Model = { id: string; version: string; name: string; rarity: number };

export const equipmentPositions = ['Mochila', 'Mão principal', 'Mão secundária', 'Escudo', 'Armadura'];
export const rarityName = (rarity: number) => `Raridade ${rarity}${rarity === 0 ? ' (comum)' : rarity === 4 ? ' (lendária)' : ''}`;
const modelOf = (item: { modelId?: string | null; version?: string | null }, models: Model[]) => models.find(model => model.id === item.modelId && model.version === item.version);
export const modelName = (item: { modelId?: string | null; version?: string | null }, models: Model[]) => modelOf(item, models)?.name ?? `${item.modelId} (${item.version})`;

// Só o que ocupa posição é sorteado; a mochila é obrigatória e não usa peso.
export const drawnRarities = (items: EquipmentItem[], models: Model[]) =>
  [...new Set(items.filter(item => item.placement !== 0).flatMap(item => modelOf(item, models)?.rarity ?? []))].sort((left, right) => left - right);

// Campo em branco não vira zero nem 1: enquanto faltar um peso, não há sorteio.
export function parseWeights(raw: Record<number, string>, needed: number[]): RarityWeight[] | null {
  const weights = needed.map(rarity => ({ rarity, text: raw[rarity]?.trim() ?? '' }));
  return needed.length && weights.every(({ text }) => /^\d{1,7}$/.test(text) && Number(text) <= 1_000_000) ? weights.map(({ rarity, text }) => ({ rarity, weight: Number(text) })) : null;
}

// Em branco é a máxima do modelo. Zero, sinal, texto ou valor acima da máxima não viram outra coisa: null segura a adição.
export function parseIntegrity(text: string, maximum: number): { integrity?: number } | null {
  const value = text.trim();
  if (!value) return {};
  // Até 15 algarismos o número digitado é o número enviado. Com mais, o navegador poderia trocar o final sem avisar.
  if (!/^\d+([.,]\d+)?$/.test(value) || value.replace(/[.,]/, '').replace(/^0+/, '').length > 15) return null;
  const integrity = Number(value.replace(',', '.'));
  return integrity > 0 && integrity <= maximum ? { integrity } : null;
}
// Todos os algarismos que o número tem: integridade 0 é peça destruída, e um valor positivo minúsculo não pode parecer zero.
export function exactNumber(value: number): string {
  const [digits, exponent] = String(value).split('e-');
  if (digits.includes('e+')) return value.toLocaleString('pt-BR');
  const [whole, fraction] = (exponent ? `0.${'0'.repeat(Number(exponent) - 1)}${digits.replace('.', '')}` : digits).split('.');
  return Number(whole).toLocaleString('pt-BR') + (fraction ? `,${fraction}` : '');
}
export const pieceIntegrity = (item: { integrity: number; maximumIntegrity?: number | null }) => `Integridade ${exactNumber(item.integrity)}${item.maximumIntegrity == null ? '' : ` de ${exactNumber(item.maximumIntegrity)}`}`;
export const integrityText = (item: { integrity?: number }) => item.integrity === undefined ? '' : ` · Integridade inicial ${exactNumber(item.integrity)}`;
// Cada peça da ficha precisa ter a integridade pedida; sem pedido, a ficha não pode dizer que ela começa gasta.
export const matchesIntegrity = (made: { modelId: string; version: string; placement: number; integrity: number; maximumIntegrity?: number | null }[], asked: EquipmentItem[]) => made.every(item => {
  const wanted = asked.find(row => row.modelId === item.modelId && row.version === item.version && row.placement === item.placement)?.integrity;
  return wanted === undefined ? item.maximumIntegrity == null : item.integrity === wanted && (item.maximumIntegrity == null || item.maximumIntegrity > wanted);
});

export function chanceText(chance: number): string {
  if (chance === 0) return '0%';
  if (chance < .0001) return 'menos de 0,01%';
  if (chance < 1 && chance > .9999) return 'mais de 99,99%';
  return chance.toLocaleString('pt-BR', { style: 'percent', maximumFractionDigits: 2 });
}

// A prévia precisa trazer as chances de tudo que foi indicado, uma vez cada, fechando 100% por posição.
export function matchesChances(chances: EquipmentChance[] | null | undefined, selection: { assisted: boolean; items: EquipmentItem[]; rarityWeights?: RarityWeight[] }, advised = false): boolean {
  if (!selection.assisted || !selection.rarityWeights && !advised) return !chances;
  const drawn = selection.items.filter(item => item.placement !== 0), places = [...new Set(drawn.map(item => item.placement))];
  const key = (item: { placement: number; modelId?: string | null; version?: string | null }) => JSON.stringify([item.placement, item.modelId ?? null, item.version ?? null]);
  return Array.isArray(chances) && chances.every(item => Number.isFinite(item.chance) && item.chance >= 0 && item.chance <= 1 + 1e-9)
    && JSON.stringify(chances.map(key).sort()) === JSON.stringify([...drawn.map(key), ...places.map(placement => key({ placement }))].sort())
    && places.every(placement => Math.abs(chances.filter(item => item.placement === placement).reduce((sum, item) => sum + item.chance, 0) - 1) < 1e-6);
}

// D09-095: peça da mochila que às vezes vem. Só as que saíram; sem fits, passaria da carga confortável e ficou de fora.
export type OccasionalPiece = { modelId: string; version: string; percent: number; fits: boolean };
const percentText = (value: number) => `${value.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}%`;
export const occasionalText = (item: { percent?: number }) => item.percent === undefined ? '' : ` · às vezes, ${percentText(item.percent)} por NPC`;
export function matchesOccasional(drawn: OccasionalPiece[] | null | undefined, made: { modelId: string; version: string; placement: number }[], items: EquipmentItem[]): boolean {
  const pin = (item: { modelId: string; version: string }) => JSON.stringify([item.modelId, item.version]), out = drawn ?? [], carried = made.filter(item => item.placement === 0).map(pin);
  const asked = items.filter(item => item.percent !== undefined);
  return out.every(item => asked.some(row => pin(row) === pin(item) && row.percent === item.percent) && item.fits === carried.includes(pin(item)))
    && new Set(out.map(pin)).size === out.length && asked.every(row => out.some(item => pin(item) === pin(row)) || !carried.includes(pin(row)));
}

// Peso que a escolha inteligente deu a armas indicadas: só com ela ligada, só em arma sorteável, de 2 a 10 vezes.
export type EquipmentAdvice = { placement: number; modelId: string; version: string; factor: number };
export const matchesAdvice = (advice: EquipmentAdvice[] | null | undefined, selection: { assisted: boolean; items: EquipmentItem[] }, smart: boolean) => !advice
  || smart && selection.assisted && advice.length > 0 && new Set(advice.map(item => JSON.stringify([item.placement, item.modelId, item.version]))).size === advice.length
    && advice.every(item => Number.isInteger(item.factor) && item.factor >= 2 && item.factor <= 10
      && selection.items.some(choice => (item.placement === 1 || item.placement === 2) && choice.placement === item.placement && choice.modelId === item.modelId && choice.version === item.version));

export const checkSet = (value: ReusableSet<EquipmentRecipe>) => checkEnvelope(value, recipe => typeof recipe.assisted === 'boolean' && Array.isArray(recipe.items) && recipe.items.length >= 1 && recipe.items.length <= 12
  && recipe.items.every(item => typeof item.modelId === 'string' && typeof item.version === 'string' && !!equipmentPositions[item.placement] && Number.isInteger(item.quantity) && item.quantity >= 1
    && (item.integrity === undefined || Number.isFinite(item.integrity) && item.integrity > 0) && (item.percent === undefined || item.placement === 0 && validExtremeChance(item.percent)))
  && !recipe.rarityWeights?.some(item => !Number.isInteger(item.rarity) || !Number.isInteger(item.weight) || item.weight < 0)
  && (recipe.legendary === undefined || recipe.assisted && validExtremeChance(recipe.legendary.percent) && (recipe.legendary.maximumPrice === undefined || recipe.legendary.maximumPrice >= 0)), 'equipamento');
