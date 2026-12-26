import type { StockRange } from './generationReview.ts';

// D09-024: faixas experimentais do estoque verdadeiro, aprovadas em 25/12/2026. São atalhos editáveis: a receita guarda só os números,
// e nenhuma delas é piso, teto ou média de toda a população.
export const stockPresets = {
  'very-low': { label: 'Muito baixo', minimum: 1000, mode: 3000, maximum: 5000 },
  low: { label: 'Baixo', minimum: 5000, mode: 7000, maximum: 8000 },
  common: { label: 'Comum', minimum: 8000, mode: 10000, maximum: 12000 },
  high: { label: 'Alto', minimum: 12000, mode: 14000, maximum: 20000 },
  outlier: { label: 'Fora da curva', minimum: 20000, mode: 25000, maximum: 40000 },
  exceptional: { label: 'Excepcional', minimum: 40000, mode: 50000, maximum: 100000 },
} as const satisfies Record<string, StockRange & { label: string }>;
export type StockPreset = keyof typeof stockPresets;

export function stockPresetOf(range: StockRange | undefined): StockPreset | 'custom' | 'fixed' {
  if (!range) return 'fixed';
  if (range.curve !== undefined || range.mixture) return 'custom';
  return (Object.keys(stockPresets) as StockPreset[]).find(id => stockPresets[id].minimum === range.minimum
    && stockPresets[id].mode === range.mode && stockPresets[id].maximum === range.maximum) ?? 'custom';
}
