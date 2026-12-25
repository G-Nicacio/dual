// Leitura do ápice (D09-180): só mostra o que o servidor calculou. Nada aqui ativa, grava ou restaura.
export type PeakWeight = { kind: number; weight: number };
export type PeakAttribute = { kind: number; natural: number; investedNow: number; investedAtPeak: number; valueNow: number; valueAtPeak: number; modifierNow: number; modifierAtPeak: number; weight: number };
export type PeakReading = { characterId: string; campaignRevision: number; class: number; levelNow: number; levelAtPeak: number; potential: number; attributeBudget: number; attributes: PeakAttribute[];
  hpMaximumNow: number; hpMaximumAtPeak: number; energyStock: number; protectedEnergy: number; energyMaximumAtPeak: number; experimentalIntegrity: number; pending: string[]; activationAvailable: boolean };

export const peakPending: Record<string, string> = {
  resurgence_kit_evaluator_pending: 'O arsenal do personagem não foi avaliado. A distribuição segue só os pesos digitados, sem dizer que é a melhor.',
  resurgence_arsenal_and_limit_pending: 'O arsenal permitido e o limite de vazão no ápice ainda não estão resolvidos.',
  resurgence_power_index_pending: 'O Índice de Poder do ápice não foi calculado.',
  resurgence_peak_and_bot_required: 'A ativação continua bloqueada até o ápice completo e o bot estarem prontos e autorizados.',
};

// Em branco não vira zero nem 1. Tudo zero não diz para onde vão os pontos.
export function parsePeakWeights(raw: string[]): PeakWeight[] | null {
  const texts = raw.map(text => text.trim());
  if (texts.length !== 6 || texts.some(text => !/^\d{1,7}$/.test(text) || Number(text) > 1_000_000) || texts.every(text => Number(text) === 0)) return null;
  return texts.map((text, kind) => ({ kind, weight: Number(text) }));
}

export function matchesPeak(value: PeakReading, characterId: string, revision: number, weights: PeakWeight[]): boolean {
  const numbers = [value.levelNow, value.levelAtPeak, value.attributeBudget, value.hpMaximumNow, value.hpMaximumAtPeak, value.energyStock, value.protectedEnergy, value.energyMaximumAtPeak, value.experimentalIntegrity];
  return value.characterId === characterId && value.campaignRevision === revision && value.activationAvailable === false && numbers.every(Number.isFinite) && Array.isArray(value.pending)
    && Array.isArray(value.attributes) && JSON.stringify(value.attributes.map(row => ({ kind: row.kind, weight: row.weight }))) === JSON.stringify(weights)
    && value.attributes.every(row => [row.natural, row.investedNow, row.investedAtPeak, row.valueNow, row.valueAtPeak, row.modifierNow, row.modifierAtPeak].every(Number.isFinite));
}
