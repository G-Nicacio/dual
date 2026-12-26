import { chanceText } from './equipmentSets.ts';

// D09-048: especialização extrema, evento raro que só existe em receita que o mestre autoriza. Chance em porcentagem, por candidato.
export type ExtremeOutcome = { kind?: number; free: number; points?: number; problem?: number };
export type ExtremeOdds = { percent: number; status: 0 | 1 | 2 };
type Row = { slot: number; attributes: { kind: number; invested: number }[]; extreme?: ExtremeOutcome };
export const problemText = [
  'sobraram poucos pontos livres, e nenhum número inteiro fica entre 90% e 98% deles',
  'os mínimos, os máximos ou os pesos da receita não deixam nenhum atributo receber essa parte',
  'os valores fixados neste candidato não deixam o atributo sorteado receber essa parte',
];
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });

export const validExtremeChance = (value: unknown): value is number => typeof value === 'number' && value > 0 && value <= 100;
// Em branco não autoriza. Zero é recusado, em vez de lido como "sem evento".
export function parseExtremeChance(text: string): number | undefined | null {
  const clean = text.trim().replace(',', '.');
  if (clean === '') return undefined;
  const value = /^\d{1,3}(\.\d{1,4})?$/.test(clean) ? Number(clean) : NaN;
  return validExtremeChance(value) ? value : null;
}
// A resposta só vale se o evento relatado estiver mesmo na ficha, e se nenhum aparecer sem autorização.
export function respectsExtreme(rows: Row[], chance: number | undefined): boolean {
  return rows.every(({ attributes, extreme }) => {
    if (extreme === undefined) return chance !== 100;
    const { kind, free, points, problem } = extreme;
    if (chance === undefined || !Number.isInteger(free)) return false;
    if (problem !== undefined) return problemText[problem] !== undefined && points === undefined;
    const favored = attributes.find(item => item.kind === kind);
    return favored !== undefined && Number.isInteger(points) && points! >= free * .9 && points! <= free * .98 && favored.invested >= points!;
  });
}
export function extremeText({ kind, free, points, problem }: ExtremeOutcome, attributes: string[]): string {
  return problem === undefined ? `Especialização extrema: ${attributes[kind!]} recebeu ${number(points!)} de ${number(free)} pontos livres (${number(Math.round(1000 * points! / free) / 10)}%).`
    : `Especialização extrema sorteada${kind === undefined ? '' : ` para ${attributes[kind]}`}, mas não cumprida: ${problemText[problem]}. O candidato segue comum.`;
}
export function extremeCount(rows: Row[]): { drawn: number; met: number } {
  return { drawn: rows.filter(row => row.extreme).length, met: rows.filter(row => row.extreme && row.extreme.problem === undefined).length };
}
// Chance de sair ao menos uma vez em um lote. É conta teórica, não cota: o lote pode sair sem nenhum.
export const atLeastOne = (percent: number, quantity: number): string => chanceText(1 - (1 - percent / 100) ** quantity);
export const extremeStatusText = ({ percent, status }: ExtremeOdds): string => status === 0 ? `${number(percent)}%, igual à pedida: o evento cabe na receita, sem contar travas de um candidato.`
  : status === 1 ? 'nenhuma: se o evento sair, ele não cabe nesta receita, e o candidato segue comum.'
  : 'não calculada: depende do nível, do Potencial ou do candidato que sair.';
