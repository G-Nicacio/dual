import { powerNames, type PowerReference } from './powerReading.ts';

// D09-126, 169, 170, 195 e 200: índice por área de uma ficha inteira, com a parte de cada fonte. Nenhuma nota somada.
export type SheetPowerDimension = { measure: number; value: number | null; reference: number; index?: number; sheet?: number; talents?: number; protection?: number; cybernetics?: number };
export type SheetPowerReport = { attribute: number; mastery?: string; dimensions: SheetPowerDimension[]; gaps: number[] };
export type StarterPower = { seal: string; version: string; reference: PowerReference; candidates: { slot: number; name: string; report: SheetPowerReport }[] };
export type CharacterPower = { campaignRevision: number; characterId: string; version: string; fingerprint: string; reference: PowerReference; report: SheetPowerReport; grants: string[] };
export type OwnPower = { characterId: string; version: string; reference: PowerReference; dimensions: { measure: number; index?: number }[] };

export const sheetPowerVersion = 'sheet-power-v2';
export const gapNames = ['a arma na mão (o dano por ataque usa uma arma comum de um dado; veja as contas de combate)', 'a armadura vestida, porque os números dela no combate não foram informados',
  'o escudo, porque os números dele no combate não foram informados', 'talentos que dependem da cena', 'Relíquia', 'Vox', 'maestria sobrenatural', 'Primeiro Eco', 'Avatar', 'imortalidade', 'natureza não convencional', 'cibernética que precisa ser ligada e armas do corpo'] as const;

const near = (a: number, b: number) => Math.abs(a - b) < .0001;
const amount = (value: unknown): value is number => typeof value === 'number' && Number.isFinite(value) && value >= 0;
const sameReference = (a: PowerReference, b: PowerReference) => a.level === b.level && a.potential === b.potential && a.energyStock === b.energyStock;
const measures = (rows: { measure: number }[]) => JSON.stringify(rows.map(row => row.measure)) === JSON.stringify(powerNames.map((_, index) => index));

// As partes precisam somar o índice, e o índice precisa ser o do valor mostrado.
export function validReport(report: SheetPowerReport): boolean {
  return measures(report.dimensions) && report.gaps.every(gap => Object.hasOwn(gapNames, gap)) && report.attribute >= 0 && report.attribute <= 5
    && report.dimensions.every(({ value, reference, index, sheet, talents, protection, cybernetics = 0 }) => amount(reference)
      && (value === null ? index === undefined && sheet === undefined : amount(value) && (reference === 0) === (index === undefined))
      && (index === undefined || Math.abs(index - 100 * value! / reference) <= .0501 && [sheet, talents, protection, cybernetics].every(part => typeof part === 'number' && Number.isFinite(part)) && near(index, sheet! + talents! + protection! + cybernetics)));
}
export const matchesStarterPower = (value: StarterPower, seal: string, slots: number[], reference: PowerReference) => value.version === sheetPowerVersion && value.seal === seal && sameReference(value.reference, reference)
  && JSON.stringify(value.candidates.map(row => row.slot)) === JSON.stringify(slots) && value.candidates.every(row => validReport(row.report));
export const matchesCharacterPower = (value: CharacterPower, character: string, reference: PowerReference) => value.version === sheetPowerVersion && value.characterId === character && sameReference(value.reference, reference)
  && /^[0-9A-F]{64}$/.test(value.fingerprint) && validReport(value.report);
export const validOwnPower = (rows: OwnPower[], character: string) => rows.every(row => row.version === sheetPowerVersion && row.characterId === character && measures(row.dimensions) && row.dimensions.every(item => item.index === undefined || amount(item.index)));

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 1 });
export const powerIndexText = (item: { value?: number | null; index?: number }) => item.index !== undefined ? number(item.index) : item.value === null ? 'sem conta' : 'sem referência';
// Só as fontes que mudaram alguma coisa; a ficha vem sempre primeiro.
export function shareText({ index, sheet, talents, protection, cybernetics }: SheetPowerDimension): string {
  if (index === undefined) return '';
  const signed = (value: number) => `${value > 0 ? '+' : '−'}${number(Math.abs(value))}`;
  return [`ficha ${number(sheet!)}`, ...(talents ? [`talentos ${signed(talents)}`] : []), ...(protection ? [`proteção ${signed(protection)}`] : []), ...(cybernetics ? [`cibernética ${signed(cybernetics)}`] : [])].join(', ');
}
// Só estas réguas podem ser liberadas a um jogador: o servidor reconhece as dez.
export const shareable = (reference: PowerReference) => Number.isInteger(reference.level) && reference.level >= 1 && reference.level <= 10 && reference.potential === 1 && reference.energyStock === 10000;
// D09-156: ordem por uma função de cada vez, escolhida por quem lê. Quem não tem conta nessa área fica no fim, e empate mantém a ordem dos candidatos.
export const byArea = <T extends { report: SheetPowerReport }>(rows: T[], measure: number): T[] => rows.map((row, at) => ({ row, at, index: row.report.dimensions[measure]?.index ?? -1 }))
  .sort((a, b) => b.index - a.index || a.at - b.at).map(item => item.row);
