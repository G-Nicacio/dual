import type { InitialForm } from './generationReview.ts';

// D09-116: quanto resta de HP e da reserva acessível de Energy, em porcentagem. Aprovados em 25/12/2026, experimentais e editáveis.
// São atalhos de recursos: "exausto" ou "ferido" aqui não é condição de combate, lesão nem evento anterior.
export const statePresets = {
  rested: { label: 'Descansado', hp: 100, energy: 100 },
  'slightly-tired': { label: 'Levemente cansado', hp: 100, energy: 80 },
  tired: { label: 'Cansado', hp: 100, energy: 60 },
  exhausted: { label: 'Exausto', hp: 100, energy: 20 },
  wounded: { label: 'Ferido', hp: 65, energy: 100 },
  'wounded-tired': { label: 'Ferido e cansado', hp: 65, energy: 60 },
  'badly-wounded': { label: 'Muito ferido', hp: 30, energy: 50 },
  critical: { label: 'Crítico', hp: 10, energy: 10 },
} as const;
export type StatePreset = keyof typeof statePresets;

// Recurso cheio fica em branco: não há nada a declarar sobre ele.
export function presetInitial(id: StatePreset): Partial<InitialForm> {
  const { label, hp, energy } = statePresets[id], source = `Preset ${label}`;
  return { hp: '', energy: '', hpPercent: hp === 100 ? '' : String(hp), hpSource: hp === 100 ? '' : source,
    energyPercent: energy === 100 ? '' : String(energy), energySource: energy === 100 ? '' : source };
}
export function statePresetOf(form: InitialForm | undefined): StatePreset | 'custom' {
  if (form?.hp?.trim() || form?.energy?.trim()) return 'custom';
  const read = (text: string | undefined) => text?.trim() ? Number(text.replace(',', '.')) : 100;
  const hp = read(form?.hpPercent), energy = read(form?.energyPercent);
  return (Object.keys(statePresets) as StatePreset[]).find(id => statePresets[id].hp === hp && statePresets[id].energy === energy) ?? 'custom';
}
