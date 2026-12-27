// D09-188 e D09-193: estimativa contada em gerações reais, para o que não tem fórmula: atributos com variabilidade, maestrias e escolha inteligente.
export type SampleCount = { value: number; count: number };
export type SampleOdds = { campaignRevision: number; version: string; asked: number; accepted: number; attributes: { kind: number; values: SampleCount[] }[]; skills: { id: string; values: SampleCount[] }[]; masteries: { id: string; values: SampleCount[] }[]; refused?: { error: string; count: number }[] };

const whole = (value: unknown): value is number => Number.isInteger(value) && (value as number) >= 0;
// Com Vox pedido, a resposta traz também a linha dele, e todos os aceitos têm exatamente esse posto.
export function matchesSample(value: SampleOdds, revision: number, skills: string[], conventional: string[], voxRank?: number): boolean {
  const masteries = voxRank === undefined ? conventional : [...conventional, 'vox'];
  const counted = (rows: { values: SampleCount[] }[], maximum: number) => rows.every(({ values }) => values.every((item, index) => whole(item.value) && item.value <= maximum && whole(item.count) && item.count > 0 && (index === 0 || values[index - 1].value < item.value))
    && values.reduce((sum, item) => sum + item.count, 0) === value.accepted);
  const listed = (rows: { id: string }[], ids: string[]) => rows.length === ids.length && ids.every(id => rows.some(row => row.id === id));
  return value.version === 'quick-sample-v1' && value.campaignRevision === revision && whole(value.asked) && value.asked > 0 && whole(value.accepted) && value.accepted <= value.asked
    && value.attributes.length === 6 && value.attributes.every((row, kind) => row.kind === kind) && listed(value.skills, skills) && listed(value.masteries, masteries)
    && (voxRank === undefined || value.masteries.every(row => row.id !== 'vox' || row.values.every(item => item.value === voxRank)))
    && (value.refused ?? []).every(row => typeof row.error === 'string' && row.error !== '' && whole(row.count) && row.count > 0) && (value.refused ?? []).reduce((sum, row) => sum + row.count, 0) === value.asked - value.accepted
    && counted(value.attributes, 1_000_000) && counted(value.skills, 10) && counted(value.masteries, 5);
}
// Intervalo de Wilson, 95%: não encosta em 0% nem em 100% só porque a amostra não viu o resto.
export function interval(count: number, total: number): { low: number; high: number } {
  const z = 1.96, share = count / total, scale = 1 + z * z / total, middle = (share + z * z / (2 * total)) / scale, reach = z * Math.sqrt(share * (1 - share) / total + z * z / (4 * total * total)) / scale;
  return { low: Math.max(0, middle - reach), high: Math.min(1, middle + reach) };
}
export function spread(values: SampleCount[]): { mean: number; low: number; middle: number; high: number } | null {
  const total = values.reduce((sum, item) => sum + item.count, 0);
  if (total === 0) return null;
  // Menor valor que cobre a fração pedida da amostra: sempre um número que saiu de verdade.
  const at = (share: number) => { let seen = 0; return values.find(item => (seen += item.count) >= share * total - 1e-9)!.value; };
  return { mean: values.reduce((sum, item) => sum + item.value * item.count, 0) / total, low: at(.1), middle: at(.5), high: at(.9) };
}
export const reaching = (values: SampleCount[], minimum: number) => values.filter(item => item.value >= minimum).reduce((sum, item) => sum + item.count, 0);
export function shareWithMargin(count: number, total: number): string {
  const { low, high } = interval(count, total), text = (value: number) => (100 * value).toLocaleString('pt-BR', { maximumFractionDigits: 1 });
  return `${text(count / total)}% (entre ${text(low)} e ${text(high)}%)`;
}
