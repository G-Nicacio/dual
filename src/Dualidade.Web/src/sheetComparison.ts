import { equipmentPositions, exactNumber } from './equipmentSets.ts';
import { injuryText } from './generationReview.ts';

// D09-150: fichas integrais já preparadas, lado a lado. Tudo aqui é da própria ficha: sem chance, cenário, soma, nota ou ordem.
// Potencial e estoque verdadeiro ficam na comparação da prévia, para o estoque não dividir tabela com a Energy acessível.
export const preparedLimit = 6;
type Pin = { modelId: string; version: string; placement: number };
export type PreparedSheet = {
  slot: number; name: string; level?: number; hp: number | null; energy: number | null;
  spent: { attributes: number; skills: number; masteries: number; talents: number };
  talents: { id: string; name: string; version: string }[];
  equipment?: { items: (Pin & { name: string; quantity: number; integrity: number })[]; weightKg: number; comfortableKg: number; transportKg: number; totalPrice: number | null; handsUsed: number };
  vox?: { learned: { pin: { id: string; version: string }; name: string; grade: number }[] };
  initialState?: { hp?: { amount: number } | null; energy?: { amount: number } | null; injuries?: { region: string; condition: string; neurological?: boolean }[] | null };
  initialDeficits?: { hp?: { amount: number } | null; energy?: { amount: number } | null };
} & Partial<Record<keyof typeof outside, unknown>>;
export type PreparedRow = { key: string; label: string; cells: string[]; differs: boolean };
export type PreparedComparison = { slots: number[]; sheet: PreparedRow[]; talents: PreparedRow[]; equipment: PreparedRow[] | null; vox: PreparedRow[] | null; outside: string[][] };

// O que é texto livre do mestre ou concessão especial não cabe em uma célula: a tela só diz onde ler.
const outside = {
  initialNaturals: 'atributo natural extraordinário', initialInnate: 'Inata narrativa', initialAcceptanceCapacities: 'registro de Aceitação', initialRelic: 'Relíquia', initialProfane: 'Profano',
  avatarAcquisition: 'Avatar', initialFirstEcho: 'Primeiro Eco', immortality: 'Imortalidade', cybernetics: 'cibernética',
};
const unknown = 'desconhecido', absent = 'não tem';
const number = (value: number | null | undefined) => typeof value === 'number' && Number.isFinite(value) ? value.toLocaleString('pt-BR', { maximumFractionDigits: 4 }) : unknown;
const row = (key: string, label: string, cells: string[]): PreparedRow => ({ key, label, cells, differs: cells.some(cell => cell === unknown || cell !== cells[0]) });

// Uma linha por item que alguém tem, na ordem em que aparece. Versão diferente é outro item.
function owned<T>(sheets: T[][], key: (item: T) => string, label: (item: T) => string, cell: (item: T) => string): PreparedRow[] {
  const known = new Map<string, string>();
  for (const items of sheets) for (const item of items) if (!known.has(key(item))) known.set(key(item), label(item));
  return [...known].map(([id, text]) => row(id, text, sheets.map(items => { const found = items.filter(item => key(item) === id); return found.length ? found.map(cell).join('; ') : absent; })));
}

export function comparePrepared(all: PreparedSheet[], chosen: number[], draftLevel: number): PreparedComparison | null {
  const slots = [...new Set(chosen)].sort((a, b) => a - b);
  const sheets = slots.map(slot => all.find(item => item.slot === slot)).filter(item => item !== undefined);
  if (slots.length < 2 || slots.length > preparedLimit || sheets.length !== slots.length) return null;
  const line = (key: string, label: string, read: (sheet: PreparedSheet) => number | null | undefined) => row(key, label, sheets.map(sheet => number(read(sheet))));
  const missing = (sheet: PreparedSheet, key: 'hp' | 'energy') => (sheet.initialDeficits ?? sheet.initialState)?.[key];
  const deficit = (key: 'hp' | 'energy', label: string) => sheets.some(sheet => missing(sheet, key))
    ? [row(`deficit:${key}`, label, sheets.map(sheet => missing(sheet, key) ? number(missing(sheet, key)!.amount) : 'nenhum'))] : [];
  const carried = sheets.map(sheet => sheet.equipment), known = sheets.map(sheet => sheet.vox);
  const load = (key: string, label: string, read: (plan: NonNullable<PreparedSheet['equipment']>) => string) => row(key, label, carried.map(plan => plan ? read(plan) : unknown));
  return {
    slots,
    sheet: [
      line('level', 'Nível', sheet => sheet.level ?? draftLevel),
      line('hp', 'HP atual', sheet => sheet.hp), ...deficit('hp', 'Déficit inicial de HP'),
      line('energy', 'Energy atual', sheet => sheet.energy), ...deficit('energy', 'Déficit inicial de Energy'),
      ...(sheets.some(sheet => sheet.initialState?.injuries) ? [row('injuries', 'Lesões iniciais', sheets.map(sheet => sheet.initialState?.injuries?.map(injuryText).join('; ') ?? 'nenhuma'))] : []),
      line('attributes', 'Pontos gastos em atributos', sheet => sheet.spent.attributes), line('skills', 'Pontos gastos em perícias', sheet => sheet.spent.skills),
      line('masteries', 'Pontos gastos em maestrias', sheet => sheet.spent.masteries), line('talents', 'Pontos gastos em talentos', sheet => sheet.spent.talents),
    ],
    talents: owned(sheets.map(sheet => sheet.talents), item => JSON.stringify([item.id, item.version]), item => `${item.name} (${item.version})`, () => 'tem'),
    // Sem plano de equipamento em nenhuma ficha não há o que comparar, e isso não quer dizer mochila vazia.
    equipment: carried.every(plan => !plan) ? null : [
      ...owned(carried.map(plan => plan?.items ?? []), item => JSON.stringify([item.modelId, item.version, item.placement]), item => `${item.name} (${item.version}), ${equipmentPositions[item.placement]}`,
        item => `${number(item.quantity)} un., Integridade ${exactNumber(item.integrity)}`).map(item => row(item.key, item.label, item.cells.map((cell, index) => carried[index] ? cell : unknown))),
      load('weight', 'Carga', plan => `${number(plan.weightKg)} de ${number(plan.transportKg)} kg${plan.weightKg > plan.comfortableKg ? ', acima da confortável' : ''}`),
      load('hands', 'Mãos ocupadas', plan => number(plan.handsUsed)), load('price', 'Preço de referência', plan => number(plan.totalPrice)),
    ],
    // Ficha sem preparo de Vox é desconhecida, mesmo quando as outras foram preparadas e não aprenderam nenhum.
    vox: known.every(plan => !plan) ? null : known.some(plan => !plan) && known.every(plan => !plan?.learned.length) ? [row('vox', 'Vox aprendidos', known.map(plan => plan ? 'nenhum' : unknown))] : owned(known.map(plan => plan?.learned ?? []), item => JSON.stringify([item.pin.id, item.pin.version]), item => `${item.name}, Grau ${item.grade}`, () => 'aprendido')
      .map(item => row(item.key, item.label, item.cells.map((cell, index) => known[index] ? cell : unknown))),
    outside: sheets.map(sheet => Object.entries(outside).filter(([key]) => { const value = sheet[key as keyof typeof outside]; return Array.isArray(value) ? value.length > 0 : value != null; }).map(([, label]) => label)),
  };
}
