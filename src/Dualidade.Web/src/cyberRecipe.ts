// Receita de cibernética do gerador: o que o mestre digita, e a conferência do que voltou.
export type CyberRecipe = { quality: number; maximumRarity: number; maximumImplants: number; architectures?: number[]; purposes?: number[]; maximumPrice?: number; maximumLegendary?: number; percent?: number; approveOrigin?: boolean; system?: { modelId: string; rarity?: number } };
export type CyberPiece = { modelId: string; name: string; rarity: number; price: number };
export type CyberOutcome = { problem?: string; plan?: { system: CyberPiece; implants: CyberPiece[]; totalPrice: number; integrationUsed: number; integrationMaximum: number; charge: number; quickhacks: { id: string; version: string; name: string }[]; notEvaluated: string[]; mindPending?: boolean } };
export type CyberForm = { on: boolean; quality: string; rarity: number; implants: string; architecture: string; purposes: number[]; price: string; legendary: string; percent: string; approve: boolean; system: string; systemRarity: string };
export const emptyCyber: CyberForm = { on: false, quality: '0', rarity: 0, implants: '3', architecture: '', purposes: [], price: '', legendary: '1', percent: '', approve: false, system: '', systemRarity: '' };

const whole = (text: string, maximum: number) => /^\d{1,3}$/.test(text.trim()) && Number(text) <= maximum ? Number(text) : null;
const decimal = (text: string) => { const clean = text.trim().replace(',', '.'); return /^\d{1,12}(\.\d{1,4})?$/.test(clean) ? Number(clean) : null; };
// Nulo: desligado ou inválido. O texto diz qual dos dois.
export function parseCyber(form: CyberForm): { recipe: CyberRecipe | null; problem: string } {
  if (!form.on) return { recipe: null, problem: '' };
  const fail = (problem: string) => ({ recipe: null, problem });
  const quality = whole(form.quality, 100), implants = whole(form.implants, 60), legendary = whole(form.legendary, 61);
  if (quality === null) return fail('A qualidade da busca vai de 0 a 100.');
  if (implants === null) return fail('Os implantes vão de 0 a 60.');
  if (legendary === null) return fail('As peças lendárias vão de 0 a 61.');
  const price = form.price.trim() ? decimal(form.price) : undefined, percent = form.percent.trim() ? decimal(form.percent) : undefined;
  if (price === null) return fail('O teto de preço da cibernética não pode ser negativo.');
  if (percent === null || percent === 0 || percent !== undefined && percent > 100) return fail('A chance de cibernética vai de mais de 0 a 100%, com até quatro casas.');
  if (form.system !== '' && form.systemRarity !== '' && Number(form.systemRarity) > form.rarity) return fail('A raridade do sistema escolhido passa da raridade máxima.');
  return { problem: '', recipe: { quality, maximumRarity: form.rarity, maximumImplants: implants, ...(form.architecture !== '' && { architectures: [Number(form.architecture)] }), ...(form.purposes.length > 0 && { purposes: form.purposes }),
    ...(price !== undefined && { maximumPrice: price }), ...(legendary !== 1 && { maximumLegendary: legendary }), ...(percent !== undefined && { percent }), ...(form.approve && { approveOrigin: true }),
    ...(form.system !== '' && { system: { modelId: form.system, ...(form.systemRarity !== '' && { rarity: Number(form.systemRarity) }) } }) } };
}
// Confere o que voltou contra o que foi pedido, antes de oferecer a confirmação.
export function matchesCyber(outcome: CyberOutcome | undefined, recipe: CyberRecipe | null) {
  if (!recipe) return outcome === undefined;
  if (!outcome) return recipe.percent !== undefined;
  if (!outcome.plan) return !!outcome.problem;
  const { plan } = outcome, pieces = [plan.system, ...plan.implants];
  return !outcome.problem && plan.implants.length <= recipe.maximumImplants && pieces.every(piece => piece.rarity <= recipe.maximumRarity)
    && pieces.filter(piece => piece.rarity === 4).length <= (recipe.maximumLegendary ?? 1) && plan.integrationUsed <= plan.integrationMaximum
    && plan.totalPrice === pieces.reduce((sum, piece) => sum + piece.price, 0) && (recipe.maximumPrice === undefined || plan.totalPrice <= recipe.maximumPrice)
    && (!recipe.system || plan.system.modelId === recipe.system.modelId && (recipe.system.rarity ?? plan.system.rarity) === plan.system.rarity);
}

export const cyberProblems: Record<string, string> = {
  generation_cyber_unavailable: 'nada no catálogo cabe na raridade, no preço e nos filtros pedidos',
  cyber_innate_active: 'técnica inata ativa é incompatível com sistema operacional',
  cyber_origin_incompatible: 'esta origem não aceita cibernética',
  cyber_origin_requires_gm: 'esta origem precisa da sua autorização',
  cyber_quickhack_pool_short: 'o catálogo não tem operações suficientes para o sistema sorteado'
};
export function cyberTally(outcomes: (CyberOutcome | undefined)[]) {
  const reasons = new Map<string, number>(), drawn = outcomes.filter(outcome => outcome !== undefined);
  for (const outcome of drawn) if (!outcome.plan) { const reason = cyberProblems[outcome.problem ?? ''] ?? 'o conjunto sorteado foi recusado'; reasons.set(reason, (reasons.get(reason) ?? 0) + 1); }
  return { drawn: drawn.length, installed: drawn.filter(outcome => outcome.plan).length, refused: [...reasons].map(([reason, count]) => ({ reason, count })) };
}
