import type { Talent } from './mesa';
import { checkEnvelope, type ReusableSet } from './reusableSets.ts';

// D09-078: preferência do mestre por talento, na preparação da ficha integral. Números iguais aos do servidor.
export type TalentPreference = { id: string; mode: number; factor?: number };
export type TalentChance = { id: string; name: string; chance: number };
// Suggested são as preferências que vieram da escolha inteligente, não do mestre.
export type TalentPlan = { preferences: TalentPreference[]; chances: TalentChance[]; suggested?: string[]; depth?: number; pairs?: TalentPair[]; catalog?: CatalogReading };
// Catálogo inteiro: quantos o servidor avaliou e por que cada escolhido entrou. Ali não há chance exata, e chances vem vazia.
export type CatalogReading = { offered: number; eligible: number; exchanges: number; chosen: { id: string; name: string; utility?: number; basis?: number }[] };
export const basisNames = ['medido nesta ficha', 'avaliado pelo contexto, porque depende da cena', 'sem uso nesta ficha'];
export const catalogText = ({ offered, eligible, exchanges }: CatalogReading, smart: boolean) => `${offered} talentos no catálogo, ${eligible} possíveis para este candidato. `
  + (smart ? `Todos os possíveis foram avaliados${exchanges ? `, com ${exchanges} ${exchanges === 1 ? 'troca' : 'trocas'} para melhorar o pacote` : ''}. É uma busca, não a prova do melhor pacote.` : 'Sorteio ponderado entre todos os possíveis.');
// Pares que a sinergia pesou: together diz se junta ou evita os dois.
export type TalentPair = { first: string; second: string; factor: number; together: boolean };
export const pairText = ({ first, second, factor, together }: TalentPair, names: { id: string; name: string }[]) => {
  const name = (id: string) => names.find(item => item.id === id)?.name ?? id;
  return together ? `${name(first)} e ${name(second)} rendem mais juntos: pacotes com os dois pesam ${factor} vezes mais.`
    : `${name(first)} e ${name(second)} se atrapalham: pacotes sem os dois juntos pesam ${factor} vezes mais.`;
};
export const maximumSuggestion = 10;
// D09-072: pesa quem continua outro talento (positivo) ou os soltos (negativo). Automático não vai no pedido.
export const talentDepths: [number, string][] = [[0, 'Automático'], [100, 'Bem mais fundo'], [50, 'Um pouco mais fundo'], [-50, 'Um pouco mais amplo'], [-100, 'Bem mais amplo']];
export const depthText = (depth: number) => { const factor = Math.floor(1 + 9 * Math.abs(depth) / 100 + .5);
  return depth > 0 ? `Mais profundidade: talentos que continuam outros pesam ${factor} vezes mais.` : `Mais amplitude: talentos sem pré-requisito pesam ${factor} vezes mais.`; };
// Neutro é a ausência de preferência e não vai no pedido.
export const talentModes = ['Automático', 'Obrigatório', 'Preferido', 'Desfavorecido', 'Excluído'];
export const usesFactor = (mode: number) => mode === 2 || mode === 3;
export type TalentForm = Record<string, { mode: number; factor: string }>;

export type Authorization = { definition: { id: string; version: string } };
// Lista provável, pela versão escrita no catálogo e pela autorização vigente. Quem decide é o servidor, pelo conteúdo exato de cada talento.
export function generatorTalents(catalog: Talent[], authorizations: Authorization[] | null | undefined): { offered: Talent[]; withheld: Talent[] } {
  const starter = (item: Talent) => /^g09-starter-[1-4]$/.test(item.version);
  // Um talento publicado fora dos revisados já liga o catálogo inteiro no servidor.
  const whole = catalog.some(item => item.verified && item.public && !starter(item)), published = (item: Talent) => whole ? item.verified && item.public : starter(item);
  const versioned = catalog.filter(published).sort((a, b) => a.id < b.id ? -1 : 1);
  // Só efeito executado pelo sistema pede autorização; o narrativo fica com o mestre e pode ser comprado assim mesmo.
  const narrative = (item: Talent) => whole && !starter(item) && !['CJ05', 'CJ-POLIFONICO'].includes(item.id) && (item.effects ?? []).every(effect => effect.kind === 0);
  const allowed = (item: Talent) => narrative(item) || !!authorizations?.some(({ definition }) => definition.id === item.id && definition.version === item.version);
  return { offered: versioned.filter(allowed), withheld: versioned.filter(item => !allowed(item)) };
}
// Oferecidos na tela que o servidor não reconheceu: conteúdo alterado. Ficam fora do sorteio.
export const unrecognized = (plan: TalentPlan, offered: Talent[]) => plan.catalog ? [] : offered.filter(item => !plan.chances.some(row => row.id === item.id));

// Escolhas do mestre para talentos que a lista não oferece mais: autorização revogada, versão trocada ou talento retirado do catálogo.
// Elas não somem nem são enviadas pela metade. Seguram a preparação até o mestre tirar, uma a uma ou todas.
export type StrandedPreference = { id: string; name: string; mode: number; factor: string };
export const strandedPreferences = (form: TalentForm, offered: Talent[], catalog: Talent[]): StrandedPreference[] =>
  Object.entries(form).filter(([id, { mode }]) => mode !== 0 && !offered.some(item => item.id === id)).sort(([a], [b]) => a < b ? -1 : 1)
    .map(([id, { mode, factor }]) => ({ id, name: catalog.find(item => item.id === id)?.name ?? id, mode, factor }));
export const withoutPreference = (form: TalentForm, id: string): TalentForm => Object.fromEntries(Object.entries(form).filter(([key]) => key !== id));

// null: falta um fator, ou há escolha para talento indisponível. undefined: nenhuma preferência, e o pedido sai igual ao de antes.
export function parsePreferences(form: TalentForm, talents: Talent[]): TalentPreference[] | null | undefined {
  if (strandedPreferences(form, talents, []).length > 0) return null;
  const rows = talents.flatMap(({ id }) => form[id]?.mode ? [{ id, ...form[id] }] : []);
  if (rows.length === 0) return undefined;
  if (rows.some(row => usesFactor(row.mode) && !(/^\d{1,4}$/.test(row.factor.trim()) && Number(row.factor) >= 2 && Number(row.factor) <= 1000))) return null;
  return rows.map(({ id, mode, factor }) => ({ id, mode, ...(usesFactor(mode) && { factor: Number(factor) }) }));
}

// A resposta repete as preferências e traz uma chance por talento; juntas, somam os pontos gastos, porque cada talento custa 1.
export function matchesTalentPlan(plan: TalentPlan | null | undefined, preferences: TalentPreference[] | undefined, talents: { id: string }[], points: number, smart = false, depth?: number, synergy = false): boolean {
  if (!plan) return !preferences && depth === undefined;
  if (plan.catalog) {
    const { offered, eligible, chosen } = plan.catalog, key = (rows: TalentPreference[]) => JSON.stringify(rows.map(({ id, mode, factor }) => [id, mode, factor ?? null])), has = (id: string) => talents.some(item => item.id === id);
    return plan.depth === depth && plan.chances.length === 0 && key(plan.preferences) === key(preferences ?? []) && eligible <= offered && talents.length <= eligible && talents.length <= points
      && chosen.length === talents.length && chosen.every(item => has(item.id) && (item.basis === undefined || smart && basisNames[item.basis] !== undefined))
      && plan.preferences.every(item => item.mode === 1 ? has(item.id) : item.mode !== 4 || !has(item.id));
  }
  const pairs = plan.pairs ?? [];
  if ((plan.pairs != null) !== (smart && synergy) || pairs.some(pair => pair.first >= pair.second || !Number.isInteger(pair.factor) || pair.factor < 2 || pair.factor > maximumSuggestion
    || typeof pair.together !== 'boolean' || [pair.first, pair.second].some(id => !plan.chances.some(item => item.id === id)))) return false;
  if (plan.depth !== depth) return false;
  const suggested = plan.suggested ?? [], own = plan.preferences.filter(item => !suggested.includes(item.id));
  if (!preferences && !suggested.length && plan.pairs == null && depth === undefined || suggested.length > 0 && !smart || new Set(suggested).size !== suggested.length || plan.preferences.length !== own.length + suggested.length
    || plan.preferences.some(item => suggested.includes(item.id) && (item.mode !== 2 || !item.factor || item.factor > maximumSuggestion))) return false;
  if (JSON.stringify(own.map(({ id, mode, factor }) => [id, mode, factor ?? null])) !== JSON.stringify((preferences ?? []).map(({ id, mode, factor }) => [id, mode, factor ?? null]))) return false;
  const chance = (id: string) => plan.chances.find(item => item.id === id)?.chance;
  return plan.chances.every(item => Number.isFinite(item.chance) && item.chance >= 0 && item.chance <= 1) && new Set(plan.chances.map(item => item.id)).size === plan.chances.length
    && Math.abs(plan.chances.reduce((sum, item) => sum + item.chance, 0) - points) < 1e-6 && talents.length === points && talents.every(item => (chance(item.id) ?? 0) > 0)
    && own.every(item => item.mode === 1 ? chance(item.id) === 1 && talents.some(talent => talent.id === item.id) : item.mode !== 4 || chance(item.id) === 0);
}

// Preferências guardadas para reusar. Trazer um conjunto troca a escolha inteira: o que ele não cita volta para automático.
export type TalentRecipe = { preferences: TalentPreference[] };
export const formOf = ({ preferences }: TalentRecipe): TalentForm => Object.fromEntries(preferences.map(({ id, mode, factor }) => [id, { mode, factor: factor === undefined ? '' : String(factor) }]));
export const preferenceText = ({ id, mode, factor }: TalentPreference, catalog: Talent[]) =>
  `${catalog.find(item => item.id === id)?.name ?? id}: ${talentModes[mode].toLowerCase()}${factor === undefined ? '' : `, ${factor} vezes`}`;
export const checkTalentSet = (value: ReusableSet<TalentRecipe>) => checkEnvelope(value, ({ preferences }) => Array.isArray(preferences) && preferences.length > 0
  && new Set(preferences.map(item => item.id)).size === preferences.length
  && preferences.every(({ id, mode, factor }) => typeof id === 'string' && Number.isInteger(mode) && mode >= 1 && mode <= 4
    && (usesFactor(mode) ? Number.isInteger(factor) && factor! >= 2 && factor! <= 1000 : factor === undefined)), 'preferências de talento');
