// Compra do equipamento inicial no estoque da campanha: o pedido do mestre e a conferência do que voltou.
export type PurchaseRecipe = { markets: string[]; budget: number };
export type PurchasePlan = { lines: { modelId: string; version: string; name: string; marketId: string; market: string; quantity: number; total: number }[]; total: number; left: number; problem?: string };
export type PurchaseForm = { on: boolean; markets: string[]; budget: string };
export const emptyPurchase: PurchaseForm = { on: false, markets: [], budget: '' };

export function parsePurchase(form: PurchaseForm, available: string[]): { recipe: PurchaseRecipe | null; problem: string } {
  if (!form.on) return { recipe: null, problem: '' };
  const markets = form.markets.filter(id => available.includes(id)), budget = form.budget.trim().replace(/\./g, '');
  if (markets.length === 0) return { recipe: null, problem: 'Escolha ao menos um mercado para a compra.' };
  if (!/^\d{1,13}$/.test(budget) || Number(budget) > 1_000_000_000_000) return { recipe: null, problem: 'O dinheiro inicial é um número inteiro, de 0 a 1 trilhão.' };
  return { recipe: { markets, budget: Number(budget) }, problem: '' };
}
// A conta precisa fechar: as linhas somam o total, e total mais sobra é o dinheiro dado.
export const matchesPurchase = (plan: PurchasePlan | undefined, recipe: PurchaseRecipe | null) => recipe ? !!plan && plan.lines.every(line => recipe.markets.includes(line.marketId) && line.total >= 0 && line.quantity > 0)
  && plan.total === plan.lines.reduce((sum, line) => sum + line.total, 0) && plan.total + plan.left === recipe.budget && plan.left >= 0 : plan === undefined;
