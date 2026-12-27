// Leitura da economia da campanha. Números de enum seguem Domain/Economy.cs.
export type EconomyValue = { state: number; amount: number | null };
export type Quote = { unitPrice: number; total: number; quantity: number; day: number; base: number; rarity: number; corporation: number; priceLevel: number; scarcity: number; compliance: number; logistics: number; negotiated: boolean };
export type Transaction = { id: string; sequence: number; day: number; kind: number; characterId: string; physical: number; digital: number; reason: string; quote: Quote | null };
export type Debt = { id: string; characterId: string; creditor: string; principal: number; balance: number; terms: string };
export type AssetLine = { itemId: string; name: string; value: number | null; status: string };
export type Person = { characterId: string; physical: number; digital: number; debts: Debt[]; property: AssetLine[]; borrowed: AssetLine[]; knownPropertyValue: number; propertyValueIncomplete: boolean; transactions: Transaction[] };
export type Offer = { marketId: string; market: string; country: string; channel: string; modelId: string; modelVersion: string; item: string; availability: number; legality: number; price: number | null; error: string | null };
type Country = { id: string; name: string; hyperpower: boolean; population: EconomyValue; initialPriceLevel: EconomyValue; basket: { group: string; percent: number }[] | null; description: string; revision: number };
type Index = { countryId: string; costs: { group: string; reference: number; current: number }[]; link: number; initialIndex: number; index: number; priceLevel: number; inflationPercent: number };
type Demand = { population: EconomyValue; access: EconomyValue; interest: EconomyValue; monthlyFrequency: EconomyValue; circumstance: EconomyValue; institutional: EconomyValue };
export type Market = { id: string; name: string; countryId: string; productId: string; channel: string; legality: number; stock: EconomyValue; compliance: EconomyValue; logistics: EconomyValue; idealCoverageMonths: number | null; demand: Demand | null;
  referencePrice: number | null; elasticity: number; openToPlayers: boolean; clandestine: boolean; scarcity: number | null; lastPrice: number | null; lastSales: number; lastUnmet: number; lastDemand: number | null };
export type FullEconomy = { configuration: { countries: Country[]; revision: number }; processedDay: number; mode: number; parameters: Record<string, number | null> | null; indexes: Index[] | null;
  corporations: { id: string; name: string; index: { id: string; minimum: number; maximum: number; current: number; weeklyVolatility: number; weeklyTrend: number }; active: boolean; countryId: string | null }[] | null;
  products: { id: string; modelId: string; modelVersion: string; corporationId: string | null; valuation: number; basePrice: number | null; negotiatedPrice: number | null }[] | null;
  factories: { id: string; name: string; productId: string; line: { id: string; active: boolean; monthlyRate: number; capacity: number; residual: number; restartRate: number | null }; reserve: number; countryId: string | null }[] | null;
  routes: { id: string; factoryId: string; marketId: string; percent: number; capacity: number | null; delayDays: number; open: boolean }[] | null; markets: Market[] | null;
  shipments: { id: string; marketId: string; units: number; dueDay: number }[] | null; events: { id: string; name: string; reason: string; kind: number; targetId: string; startDay: number; endDay: number | null; factor: number }[] | null;
  loans: { itemId: string; owner: string }[] | null; periods: { id: string; day: number; period: number; subject: string; detail: string }[] | null; pausedReason: string | null };
export type Economy = { day: number; people: Person[]; offers: Offer[]; full: FullEconomy | null };

export const act = { enable: 0, setMode: 1, saveParameters: 2, saveCountry: 3, saveIndex: 4, saveCorporation: 5, saveProduct: 6, saveFactory: 7, saveRoute: 8, saveMarket: 9, saveEvent: 10, endEvent: 11, advance: 12, adjustWallet: 13,
  transfer: 14, convert: 15, borrow: 16, payDebt: 17, saveLoan: 18, endLoan: 19, buy: 20, sell: 21, repair: 22, remove: 23 } as const;
export const economyCommand = 28;
export const modes = ['Manual', 'Semiautomático', 'Automático'], legalities = ['Não configurada', 'Legal', 'Restrita', 'Proibida', 'Fora do comércio'], availabilities = ['Não configurado', 'Não ofertado', 'Sem estoque', 'Em estoque', 'Poucas unidades'],
  valuations = ['Não configurado', 'Calculável', 'Negociado', 'Incalculável', 'Não se aplica'], transactionKinds = ['Compra', 'Venda', 'Reparo', 'Transferência', 'Saque ou depósito', 'Ajuste do mestre', 'Dívida assumida', 'Pagamento de dívida'],
  eventKinds = ['Procura', 'Produção', 'Custo da rota', 'Custo da cesta', 'Faixa da corporação', 'Rota fechada'], services = ['Próprio (10%)', 'Artesão (20%)', 'Especialista (30%)', 'Corporativo (40%)', 'Fator individual'], buyers = ['Loja (50%)', 'Revendedor especializado (65%)', 'Particular (80%)', 'Fator individual'],
  periods = ['Dia', 'Semana', 'Mês', 'Ano'];

export const credits = (value: number) => `${value.toLocaleString('pt-BR')} CR`;
export const signed = (value: number) => value > 0 ? `+${credits(value)}` : credits(value);

// Vazio é "ninguém configurou"; traço é "não se aplica"; zero só quando alguém digita zero.
export function parseValue(text: string): EconomyValue | null {
  const clean = text.trim();
  if (clean === '') return { state: 0, amount: null };
  if (clean === '-') return { state: 2, amount: null };
  const amount = parseNumber(clean);
  return amount === null ? null : { state: 1, amount };
}
export const showValue = (value: EconomyValue | null | undefined) => !value || value.state === 0 ? '' : value.state === 2 ? '-' : String(value.amount);
export function parseNumber(text: string): number | null {
  const clean = text.trim().replace(',', '.');
  return /^-?\d+(\.\d+)?$/.test(clean) && Number.isFinite(Number(clean)) ? Number(clean) : null;
}

// "Alimentação = 25" por linha, como o mestre lê a cesta no documento.
export function parseRows(text: string, columns: number): { name: string; values: number[] }[] | null {
  const rows = text.split('\n').map(line => line.trim()).filter(Boolean).map(line => {
    const [name, rest] = [line.slice(0, line.lastIndexOf('=')).trim(), line.slice(line.lastIndexOf('=') + 1)];
    const values = rest.split(';').map(parseNumber);
    return name && line.includes('=') && values.length === columns && values.every((v): v is number => v !== null) ? { name, values } : null;
  });
  return rows.every(row => row !== null) && new Set(rows.map(row => row!.name)).size === rows.length ? rows as { name: string; values: number[] }[] : null;
}

// Do físico primeiro é o costume da mesa; quem paga pode trocar os dois números antes de confirmar.
export const split = (total: number, physical: number) => ({ physical: Math.min(total, physical), digital: total - Math.min(total, physical) });
export const slug = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 60);
