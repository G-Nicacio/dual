import { focusKeys, focusNames } from './optimization.ts';

// D09-105: o que o mestre acha que uma técnica particular faz pela ficha. É leitura dele, não efeito: não entra em combate, custo, índice de poder ou sorteio.
export type TechniqueReading = { techniqueId: string; source: string; axes: { axis: number; level: number; note?: string }[] };
export const readingLevels = ['Não contribui', 'Contribui pouco', 'Contribui bastante', 'É o ponto central'];
const axes = focusKeys.map(key => focusNames[key]);
export const readingAxes = axes;

// Eixo em branco é "não avaliado", e não "não contribui".
export function parseReading(techniqueId: string, source: string, level: (axis: number) => string, note: (axis: number) => string): TechniqueReading | string {
  const typed = axes.map((_, axis) => ({ axis, text: level(axis), note: note(axis).trim() }));
  if (typed.some(row => !row.text && row.note)) return 'Há observação em um item sem avaliação. Escolha quanto contribui ou apague a observação.';
  const rated = typed.filter(row => row.text !== '');
  if (!rated.length) return 'Avalie pelo menos um item.';
  return { techniqueId, source: source.trim(), axes: rated.map(row => ({ axis: row.axis, level: Number(row.text), ...(row.note && { note: row.note }) })) };
}
export function readingText(reading: TechniqueReading | undefined): string {
  if (!reading) return 'O mestre ainda não avaliou esta técnica.';
  const missing = axes.filter((_, axis) => !reading.axes.some(row => row.axis === axis));
  return `Avaliação do mestre, ${reading.axes.length} de ${axes.length} itens: ${reading.axes.map(row => `${axes[row.axis]}, ${readingLevels[row.level].toLowerCase()}${row.note ? ` (${row.note})` : ''}`).join('; ')}.`
    + (missing.length ? ` Não avaliado: ${missing.join(', ')}.` : '') + ` Fonte: ${reading.source}.`;
}
// A Relíquia dá acesso à técnica da alma original dela.
export const relicReading = (relicId: string, relics: { id: string; originalSoulId: string }[], ownership: { techniqueId: string; soulId: string }[], readings: TechniqueReading[]) => {
  const soul = relics.find(relic => relic.id === relicId)?.originalSoulId, technique = ownership.find(item => item.soulId === soul)?.techniqueId;
  return readings.find(item => item.techniqueId === technique);
};
