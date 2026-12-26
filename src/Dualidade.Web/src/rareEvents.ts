import { parseExtremeChance as parsePercent, validExtremeChance as validPercent } from './extreme.ts';
import { chanceText, type EquipmentItem } from './equipmentSets.ts';

// D09-094 e D09-123: eventos raros da preparação das fichas, um sorteio por NPC e só com autorização do mestre.
export { parsePercent, validPercent };
export type LegendaryRecipe = { percent: number; maximumPrice?: number };
export type LegendaryOutcome = { modelId?: string; version?: string; problem?: number };
export type InjuryRecipe = { percent: number; weights: { kind: number; weight: number }[] };
export type InjuryOutcome = { kind: number; region: string; condition: string; problem?: number };

export const legendaryRarity = 4;
export const legendaryProblems = [
  'nenhuma peça lendária foi indicada para mão, escudo ou armadura',
  'nenhuma das peças indicadas cabe nas mãos, na carga ou nos pesos deste NPC',
  'as que caberiam passam do teto de preço ou não têm preço conhecido',
];
export const injuryKinds = ['Cicatriz antiga', 'Dedo perdido', 'Olho cego', 'Perna comprometida', 'Surdez de um ouvido', 'Mão perdida', 'Braço perdido', 'Perna perdida', 'Cegueira dos dois olhos', 'Surdez dos dois ouvidos'];
// Pesos do parecer de 26/12/2026, na ordem de cima. Somam 100 e são só o ponto de partida: o mestre muda.
export const defaultInjuryWeights = [70, 10, 4, 7, 3, 2, 1, 1, 1, 1];
export const injuryProblems = [
  'o corpo dele se reconstrói, e nada registrado explica uma marca permanente',
  'a ficha já tem essa lesão ou o máximo de lesões iniciais',
  'a natureza dele não está definida, então não dá para conferir se a marca é possível',
];
// Em branco é sem teto. Preço negativo ou texto é recusado.
export function parsePriceLimit(text: string): number | undefined | null {
  const clean = text.trim().replace(',', '.');
  return clean === '' ? undefined : /^\d{1,9}(\.\d{1,2})?$/.test(clean) ? Number(clean) : null;
}
export function parseInjuryWeights(texts: string[]): InjuryRecipe['weights'] | null {
  const weights = injuryKinds.map((_, kind) => ({ kind, text: (texts[kind] ?? '').trim() }));
  return weights.every(({ text }) => /^\d{1,7}$/.test(text) && Number(text) <= 1_000_000) && weights.some(({ text }) => Number(text) > 0)
    ? weights.map(({ kind, text }) => ({ kind, weight: Number(text) })) : null;
}
// O resultado só vale se a peça relatada estiver na ficha, for uma das lendárias indicadas e for a única.
export function matchesLegendary(plan: { items: { modelId: string; version: string; placement: number }[]; legendary?: LegendaryOutcome } | undefined, asked: LegendaryRecipe | undefined,
  items: EquipmentItem[], rarityOf: (item: { modelId: string; version: string }) => number | undefined): boolean {
  const outcome = plan?.legendary;
  if (!asked) return outcome === undefined;
  if (outcome === undefined && asked.percent === 100) return false;
  const pieces = (plan?.items ?? []).filter(item => item.placement !== 0 && rarityOf(item) === legendaryRarity);
  if (outcome === undefined || outcome.problem !== undefined) return pieces.length === 0 && (outcome === undefined || legendaryProblems[outcome.problem!] !== undefined && outcome.modelId === undefined);
  return pieces.length === 1 && pieces[0].modelId === outcome.modelId && pieces[0].version === outcome.version
    && items.some(item => item.placement !== 0 && item.modelId === outcome.modelId && item.version === outcome.version);
}
export function matchesInjury(outcome: InjuryOutcome | undefined, asked: InjuryRecipe | undefined): boolean {
  if (outcome === undefined) return asked?.percent !== 100;
  return !!asked?.weights.some(item => item.kind === outcome.kind && item.weight > 0) && injuryKinds[outcome.kind] !== undefined
    && !!outcome.region && !!outcome.condition && (outcome.problem === undefined || injuryProblems[outcome.problem] !== undefined);
}
// Chance nominal de cada condição, em porcentagem por NPC: a do evento, dividida pelos pesos.
export function injuryShares(percent: number, weights: InjuryRecipe['weights']): number[] {
  const total = weights.reduce((sum, item) => sum + item.weight, 0);
  return weights.map(item => percent * item.weight / total);
}
// A efetiva é a de a marca entrar na ficha. Cai a zero em quem não pode carregá-la ou não tem mais lugar, e em parte quando a ficha já tem alguma das condições.
// O servidor diz a de cada NPC, tenha o evento saído ou não.
type InjuryRow = { priorInjury?: InjuryOutcome; priorInjuryUnavailable?: number; priorInjuryEffective?: number };
export function injuryEffectiveText(rows: InjuryRow[], percent: number): string {
  const values = rows.map(row => row.priorInjuryEffective!), full = values.filter(value => value === percent).length;
  const none = values.filter(value => value === 0).length, partial = values.filter(value => value > 0 && value < percent);
  if (full === rows.length) return 'igual à pedida em todos';
  const show = (value: number) => `${value.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}%`, [least, most] = [Math.min(...partial), Math.max(...partial)];
  return [full > 0 && `igual à pedida em ${full}`,
    partial.length > 0 && `menor em ${partial.length} (${least === most ? show(least) : `de ${show(least)} a ${show(most)}`}), que já ${partial.length === 1 ? 'tem' : 'têm'} parte dessas lesões`,
    none > 0 && `zero em ${none}, que não ${none === 1 ? 'pode' : 'podem'} receber a marca`].filter(Boolean).join('; ');
}
export const injuryAtLeastOne = (rows: InjuryRow[]): string => chanceText(1 - rows.reduce((none, row) => none * (1 - row.priorInjuryEffective! / 100), 1));
export const matchesUnavailable = (row: InjuryRow, asked: InjuryRecipe | undefined): boolean => (asked === undefined ? row.priorInjuryEffective === undefined
  : row.priorInjuryEffective !== undefined && row.priorInjuryEffective >= 0 && row.priorInjuryEffective <= asked.percent && (row.priorInjuryUnavailable === undefined || row.priorInjuryEffective === 0)
    && (row.priorInjury?.problem !== undefined || !row.priorInjury || row.priorInjuryEffective > 0)) && (row.priorInjuryUnavailable === undefined
  ? row.priorInjury?.problem === undefined || row.priorInjury.problem === 1
  : !!asked && row.priorInjuryUnavailable !== 1 && injuryProblems[row.priorInjuryUnavailable] !== undefined && (row.priorInjury === undefined || row.priorInjury.problem === row.priorInjuryUnavailable));
export const legendaryText = (outcome: LegendaryOutcome, name: (item: LegendaryOutcome) => string): string => outcome.problem === undefined
  ? `Peça lendária, pelo sorteio raro: ${name(outcome)}.` : `O sorteio de peça lendária saiu, mas não foi cumprido: ${legendaryProblems[outcome.problem]}. O NPC segue com o sorteio comum.`;
export const injuryText = (outcome: InjuryOutcome): string => outcome.problem === undefined
  ? `Lesão antiga, pelo sorteio raro: ${outcome.condition}. ${outcome.region}. É só descrição: o sistema não aplica penalidade por ela.`
  : `O sorteio de lesão antiga saiu (${injuryKinds[outcome.kind].toLowerCase()}), mas não foi registrado: ${injuryProblems[outcome.problem]}.`;
export function rareCount(outcomes: ({ problem?: number } | undefined)[]): string {
  const drawn = outcomes.filter(item => item !== undefined);
  return `saiu em ${drawn.length} de ${outcomes.length}, cumprido em ${drawn.filter(item => item!.problem === undefined).length}`;
}
