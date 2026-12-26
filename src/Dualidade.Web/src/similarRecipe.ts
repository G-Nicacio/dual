import type { QuickPreview } from './generationReview.ts';
import { fromQuickTemplate, recipeOf, toQuickTemplate, type TemplateRecipe } from './templateLibrary.ts';

// D09-168: gerar parecidos não é duplicar, nem alternativa, nem template. São pessoas novas, com seed nova, perto deste NPC.
// Vão os números: nível, Potencial, estoque, atributos e perícias dentro da margem, e maestria como preferência. Nome, planos, travas, Relíquia e identidade não vão.
export function similarRecipe(preview: QuickPreview, slot: number, margin: number): { recipe: TemplateRecipe } | { error: string } {
  const row = preview.candidates.find(item => item.slot === slot), own = recipeOf(preview);
  if (!row) return { error: 'Escolha um NPC da prévia.' };
  if (!own) return { error: 'Este NPC tem plano individual, como Relíquia ou Avatar. Um parecido precisaria copiar o que é só dele.' };
  if (!Number.isInteger(margin) || margin < 0 || margin > 100) return { error: 'A margem vai de 0 a 100, em número inteiro.' };
  const near = (value: number, low: number, high: number, least = 0) => { const reach = Math.max(least, Math.round(value * margin / 100)); return { minimum: Math.max(low, value - reach), maximum: Math.min(high, value + reach) }; };
  const potential = row.genetics?.potential ?? preview.potential, stock = row.genetics?.energyStock ?? preview.energyStock;
  // Perícia vai de 0 a 10: a margem é dessa escala, senão quem tem 1 ponto nunca variaria.
  const skillReach = Math.round(margin / 10);
  const range = near(stock, 0, 1_000_000_000);
  const next: TemplateRecipe = { level: row.level ?? preview.level, potential, energyStock: stock, variability: own.variability, ...(own.variabilityOverrides && { variabilityOverrides: own.variabilityOverrides }),
    specialization: 0, primary: [], secondary: [], ...(own.originPreset && { originPreset: own.originPreset }),
    ...(margin > 0 && Number.isInteger(stock) && range.minimum < range.maximum && { genetics: { stockRange: { ...range, mode: stock } } }),
    limits: {
      // O peso são os pontos do NPC: o sorteio volta para perto do centro da margem.
      attributes: [...row.attributes].sort((a, b) => a.kind - b.kind).map(item => ({ kind: item.kind, ...near(item.base, 0, 1_000_000_000), weight: Math.max(1, item.invested) })),
      skills: [...row.skills].sort((a, b) => a.id < b.id ? -1 : 1).map(item => ({ id: item.id, minimum: Math.max(0, item.points - skillReach), maximum: Math.min(10, item.points + skillReach), ...(item.points + skillReach > 0 && { weight: Math.max(1, item.points) }) })),
      ...(row.masteries?.some(item => item.rank > 0) && { masteries: row.masteries.filter(item => item.rank > 0).map(item => ({ id: item.id, weight: item.rank * 20 })).sort((a, b) => a.id < b.id ? -1 : 1) }),
    } };
  const checked = toQuickTemplate(next);
  return checked ? { recipe: fromQuickTemplate(checked) } : { error: 'A receita parecida não é válida. Nada foi mudado.' };
}
