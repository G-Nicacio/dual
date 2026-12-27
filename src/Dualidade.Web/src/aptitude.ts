// Aptidão de aprendizado: nomes, distribuição do sorteio e conferência do que voltou. A ordem segue o servidor.
export const aptitudes = ['Baixa', 'Convencional', 'Talentosa', 'Prodígio', 'Gênio'];
export const aptitudeFactors = [.5, 1, 1.5, 2, 3];
export const defaultWeights = ['15', '60', '20', '4', '1'];
export type AptitudeChoice = { masteryId: string; aptitude: number };
export type AptitudeForm = { on: boolean; weights: string[] };
export const emptyAptitude: AptitudeForm = { on: false, weights: defaultWeights };

export function parseAptitudeWeights(form: AptitudeForm): { weights: number[] | null; problem: string } {
  if (!form.on) return { weights: null, problem: '' };
  const typed = form.weights.map(w => w.trim().replace(',', '.'));
  if (!typed.every(w => /^\d{1,3}(\.\d{1,2})?$/.test(w))) return { weights: null, problem: 'As chances de aptidão são porcentagens com até duas casas.' };
  // Soma em centésimos: em ponto flutuante, 33,33 + 66,67 não fecha.
  const cents = typed.map(w => Math.round(Number(w) * 100));
  return cents.reduce((sum, c) => sum + c, 0) === 10000 ? { weights: cents.map(c => c / 100), problem: '' } : { weights: null, problem: 'As chances de aptidão precisam somar 100%.' };
}
// Só vale o que foi pedido: aptidão sem pedido, repetida ou com chance zero é resposta errada.
export const matchesAptitudes = (rows: AptitudeChoice[] | undefined, weights: number[] | null) => weights
  ? !!rows && rows.length > 0 && new Set(rows.map(r => r.masteryId)).size === rows.length && rows.every(r => (weights[r.aptitude] ?? 0) > 0) : rows === undefined;
export const masteryLabel = (names: { id: string; name: string }[], id: string) => names.find(m => m.id === id)?.name ?? id;
