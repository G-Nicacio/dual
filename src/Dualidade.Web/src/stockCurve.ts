import type { StockRange } from './generationReview.ts';

// D09-022: formas do sorteio de estoque. Curva 1 é normal, com desvio em pontos; 2 é lognormal, com desvio em porcentagem do valor mais comum.
export type StockPart = { minimum: number; maximum: number; weight: number; mode?: number };
export type StockMixture = { weight: number; others: StockPart[] };

const whole = (value: unknown, low: number, high: number): value is number => typeof value === 'number' && Number.isSafeInteger(value) && value >= low && value <= high;
const top = 1_000_000_000;
const record = (value: unknown, keys: string[]): value is Record<string, unknown> => !!value && typeof value === 'object' && !Array.isArray(value) && Object.keys(value).every(key => keys.includes(key));
const bounds = (value: Record<string, unknown>) => whole(value.minimum, 0, top) && whole(value.maximum, value.minimum, top) && (value.mode === undefined || whole(value.mode, value.minimum, value.maximum));

// Mesmas recusas do servidor.
export function normalizeStockRange(input: unknown): StockRange | null {
  if (!record(input, ['minimum', 'maximum', 'mode', 'curve', 'spread', 'mixture']) || !bounds(input)) return null;
  const { minimum, maximum, mode, curve, spread, mixture } = input as StockRange;
  if (curve === undefined ? spread !== undefined : mode === undefined || minimum === maximum || !(curve === 1 ? whole(spread, 1, top) : curve === 2 && minimum >= 1 && whole(spread, 1, 1000))) return null;
  if (mixture !== undefined && (!record(mixture, ['weight', 'others']) || !whole(mixture.weight, 1, 1_000_000) || !Array.isArray(mixture.others) || mixture.others.length < 1 || mixture.others.length > 3
    || !mixture.others.every(part => record(part, ['minimum', 'maximum', 'mode', 'weight']) && bounds(part) && whole(part.weight, 1, 1_000_000)))) return null;
  const plain = (part: { minimum: number; maximum: number; mode?: number }) => ({ minimum: part.minimum, maximum: part.maximum, ...(part.mode !== undefined && { mode: part.mode }) });
  return { ...plain({ minimum, maximum, mode }), ...(curve !== undefined && { curve, spread }), ...(mixture && { mixture: { weight: mixture.weight, others: mixture.others.map(part => ({ ...plain(part), weight: part.weight })) } }) };
}

// Campos do formulário. Outra faixa: uma por linha, "mínimo;mais comum;máximo;peso", com o mais comum podendo ficar vazio.
export function parseStockForm({ minimum, maximum, mode, curve = '', spread = '', weight = '', others = '' }: { minimum: string; maximum: string; mode: string; curve?: string; spread?: string; weight?: string; others?: string }): StockRange | null | undefined {
  const [low, high, peak, wide, own] = [minimum, maximum, mode, spread, weight].map(text => text.trim());
  if (![low, high, peak, wide, own, others.trim()].some(Boolean) && curve === '') return undefined;
  if (!/^\d+$/.test(low) || !/^\d+$/.test(high) || ![peak, wide, own].every(text => /^\d*$/.test(text)) || (curve === '') !== (wide === '') || (own === '') !== (others.trim() === '')) return null;
  const lines = others.trim() ? others.trim().split(/\r?\n/).map(line => line.split(';').map(text => text.trim())) : [];
  if (lines.some(line => line.length !== 4 || !line.every((text, at) => /^\d+$/.test(text) || at === 1 && text === ''))) return null;
  return normalizeStockRange({ minimum: Number(low), maximum: Number(high), ...(peak && { mode: Number(peak) }), ...(curve !== '' && { curve: Number(curve), spread: Number(wide) }),
    ...(lines.length && { mixture: { weight: Number(own), others: lines.map(([a, b, c, d]) => ({ minimum: Number(a), maximum: Number(c), weight: Number(d), ...(b && { mode: Number(b) }) })) } }) });
}
export const stockFields = (range: StockRange | undefined): Record<string, string> => ({ stockMinimum: String(range?.minimum ?? ''), stockMaximum: String(range?.maximum ?? ''), stockMode: String(range?.mode ?? ''),
  stockCurve: String(range?.curve ?? ''), stockSpread: String(range?.spread ?? ''), stockWeight: String(range?.mixture?.weight ?? ''),
  stockOthers: range?.mixture?.others.map(part => [part.minimum, part.mode ?? '', part.maximum, part.weight].join(';')).join('\n') ?? '' });

const number = (value: number) => value.toLocaleString('pt-BR');
const one = (part: { minimum: number; maximum: number; mode?: number }) => `${number(part.minimum)} a ${number(part.maximum)}${part.mode === undefined ? '' : `, mais perto de ${number(part.mode)}`}`;
const curveText = ({ curve, spread }: StockRange) => curve === undefined ? '' : curve === 1 ? `, curva normal com desvio de ${number(spread!)}` : `, curva lognormal com desvio de ${number(spread!)}%`;
export const stockText = (range: StockRange) => range.mixture
  ? `misturado: ${one(range)}${curveText(range)} (peso ${range.mixture.weight}); ${range.mixture.others.map(part => `${one(part)} (peso ${part.weight})`).join('; ')}` : `de ${one(range)}${curveText(range)}`;

// Função de distribuição normal padrão, com erro abaixo de 1e-7 (Abramowitz e Stegun 26.2.17).
function normal(z: number): number {
  const t = 1 / (1 + .2316419 * Math.abs(z));
  const tail = Math.exp(-z * z / 2) / Math.sqrt(2 * Math.PI) * t * (.31938153 + t * (-.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
  return z >= 0 ? 1 - tail : tail;
}
// Chance de o valor contínuo ficar abaixo de x. O sorteado é arredondado, então quem chama soma meia unidade de cada lado.
function below(part: { minimum: number; maximum: number; mode?: number; curve?: number; spread?: number }, x: number): number {
  const { minimum: a, maximum: b, mode: c, curve, spread } = part;
  if (a === b) return x >= a ? 1 : 0;
  if (c === undefined) return Math.min(1, Math.max(0, (x - a + .5) / (b - a + 1)));
  if (x <= a) return 0;
  if (x >= b) return 1;
  if (curve === undefined) return x <= c ? (x - a) ** 2 / ((b - a) * (c - a)) : 1 - (b - x) ** 2 / ((b - a) * (b - c));
  const place = curve === 1 ? (value: number) => normal((value - c) / spread!) : (value: number) => normal(Math.log(value / c) / Math.log(1 + spread! / 100));
  return Math.min(1, Math.max(0, (place(x) - place(a)) / (place(b) - place(a))));
}
export function stockShare(range: StockRange, lower: number, upper: number): number {
  const share = (part: Parameters<typeof below>[0]) => below(part, upper + .5) - below(part, lower - .5);
  if (!range.mixture) return share(range);
  const { weight, others } = range.mixture, total = others.reduce((sum, part) => sum + part.weight, weight);
  return others.reduce((sum, part) => sum + share(part) * part.weight, share(range) * weight) / total;
}
export const stockEnds = (range: StockRange) => ({ minimum: Math.min(range.minimum, ...(range.mixture?.others ?? []).map(part => part.minimum)), maximum: Math.max(range.maximum, ...(range.mixture?.others ?? []).map(part => part.maximum)) });
