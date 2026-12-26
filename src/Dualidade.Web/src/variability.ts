// D09-006 e D09-143: variabilidade geral, com valor próprio opcional para atributos, perícias e maestrias.
export type VariabilityOverrides = { attributes?: number; skills?: number; masteries?: number };
export type VariabilityCategory = keyof VariabilityOverrides;
type Variable = { variability: number; variabilityOverrides?: VariabilityOverrides };
export const variabilityNames = { attributes: 'atributos', skills: 'perícias', masteries: 'maestrias' } as const satisfies Record<VariabilityCategory, string>;
export const variabilityCategories = Object.keys(variabilityNames) as VariabilityCategory[];

// Sem valor próprio, a categoria herda a geral, e zero explícito vale zero. Receita anterior a este campo sorteava todas as perícias
// e, até uma regeneração, nenhuma maestria.
const before = { skills: 1, masteries: 0 };
// Ao converter uma receita antiga, cada categoria começa no que ela já usava.
export const convertedVariability: VariabilityOverrides = before;
export function variabilityOf({ variability, variabilityOverrides }: Variable, category: VariabilityCategory): number {
  return variabilityOverrides ? variabilityOverrides[category] ?? variability : category === 'attributes' ? variability : before[category];
}
// Zero não tem o que sortear de novo. A receita antiga ainda pode regenerar maestrias, com os pesos que sempre usou.
export const canReroll = (recipe: Variable, category: VariabilityCategory): boolean =>
  category === 'masteries' && !recipe.variabilityOverrides || variabilityOf(recipe, category) > 0;

export function normalizeVariability(input: unknown): VariabilityOverrides | null | undefined {
  if (input === undefined) return undefined;
  if (input === null || typeof input !== 'object' || Array.isArray(input)) return null;
  const entries = Object.entries(input);
  if (entries.some(([key, value]) => !variabilityCategories.includes(key as VariabilityCategory) || typeof value !== 'number' || !(value >= 0 && value <= 1))) return null;
  const own = input as VariabilityOverrides;
  return Object.fromEntries(variabilityCategories.filter(key => own[key] !== undefined).map(key => [key, own[key]]));
}
// Ausente e vazio são receitas diferentes: o modo escolhido na tela diz qual das duas é. No modo antigo não há valor por categoria.
export function parseVariabilityForm(text: (name: string) => string): VariabilityOverrides | null | undefined {
  const typed = variabilityCategories.map(key => [key, text(`variability-${key}`).trim().replace(',', '.')] as const).filter(([, value]) => value !== '');
  if (text('variabilityMode') === 'legacy') return typed.length ? null : undefined;
  return normalizeVariability(Object.fromEntries(typed.map(([key, value]) => [key, Number(value)])));
}
export function variabilityFields({ variabilityOverrides: own }: Variable): Record<string, string> {
  return { variabilityMode: own ? 'own' : 'legacy', ...Object.fromEntries(variabilityCategories.map(key => [`variability-${key}`, String(own?.[key] ?? '')])) };
}
export function variabilityText(recipe: Variable, format: (value: number) => string = value => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 })): string {
  const own = variabilityCategories.filter(key => recipe.variabilityOverrides?.[key] !== undefined).map(key => `${variabilityNames[key]} ${format(recipe.variabilityOverrides![key]!)}`);
  return `${format(recipe.variability)}${!recipe.variabilityOverrides ? ' só nos atributos, como nas receitas antigas' : own.length ? ` (${own.join(', ')})` : ''}`;
}
