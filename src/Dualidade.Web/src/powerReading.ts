import { conventionalMasteries } from './generationReview.ts';

// D09-129, 169 e 170: índice de poder por área, contra uma referência. Nenhuma nota somada.
export type PowerReference = { level: number; potential: number; energyStock: number };
export type PowerDimension = { measure: number; value: number; reference: number; index?: number };
export type ReferenceOpponent = { level: number; potential: number; hp: number; attack: number; passive: number; dodge: number; block: number; parry: number };
export type PowerReading = { campaignRevision: number; version: string; reference: PowerReference; opponent: ReferenceOpponent; measured: number[]; unmeasured: number[];
  candidates: { slot: number; partial: boolean; reading: { attribute: number; mastery?: string; dimensions: PowerDimension[] } }[] };
export type PowerForm = { level: string; potential: string; stock: string };

export const powerNames = ['Dano por ataque', 'Resistência', 'Reserva de Energy', 'Limite de Energy', 'Deslocamento', 'Agir primeiro', 'Perícias'] as const;
export const dimensionNames = ['Ofensiva', 'Precisão', 'Defesa', 'Sustentação', 'Movimento', 'Controle', 'Suporte', 'Utilidade', 'Versatilidade', 'Economia de ações', 'Evolução',
  'Interferência', 'Confiabilidade', 'Autoridade sobre si', 'Autoridade sobre outros', 'Autoridade sobre o ambiente', 'Autoridade sobre as regras'] as const;

// Os três campos em branco usam a receita. Preencher um só deixaria os outros dois subentendidos, então vão juntos.
export function parseReference({ level, potential, stock }: PowerForm): { reference?: PowerReference } | string {
  const texts = [level, potential, stock].map(text => text.trim().replace(',', '.'));
  if (texts.every(text => text === '')) return {};
  if (!/^\d{1,2}$/.test(texts[0]) || !/^\d{1,2}(\.\d{1,4})?$/.test(texts[1]) || !/^\d{1,10}$/.test(texts[2])) return 'Preencha nível, Potencial e estoque da referência, ou deixe os três em branco para usar os da receita.';
  const reference = { level: Number(texts[0]), potential: Number(texts[1]), energyStock: Number(texts[2]) };
  return reference.level < 1 || reference.level > 10 || reference.potential < .1 || reference.potential > 10 || reference.energyStock > 1_000_000_000
    ? 'A referência vai do nível 1 ao 10, com Potencial de 0,1 a 10 e estoque de até 1.000.000.000.' : { reference };
}

const amount = (value: unknown): value is number => typeof value === 'number' && Number.isFinite(value) && value >= 0;
const sorted = (values: number[]) => [...values].sort((a, b) => a - b);
export const validOpponent = (value: ReferenceOpponent) => [value.hp, value.passive, value.dodge, value.block, value.parry].every(amount) && value.hp > 0 && Number.isFinite(value.attack);
// A resposta precisa ser desta prévia e desta referência, com todas as áreas de todos os candidatos.
export function matchesPower(value: PowerReading, preview: { campaignRevision: number; candidates: { slot: number }[] }, reference: PowerReference): boolean {
  return value.campaignRevision === preview.campaignRevision && value.reference.level === reference.level && value.reference.potential === reference.potential
    && value.reference.energyStock === reference.energyStock && value.opponent.level === reference.level && validOpponent(value.opponent)
    && JSON.stringify(sorted([...value.measured, ...value.unmeasured])) === JSON.stringify(dimensionNames.map((_, index) => index))
    && JSON.stringify(value.candidates.map(row => row.slot)) === JSON.stringify(preview.candidates.map(row => row.slot))
    && value.candidates.every(({ reading }) => reading.attribute >= 0 && reading.attribute <= 5 && (reading.mastery === undefined || Object.hasOwn(conventionalMasteries, reading.mastery))
      && JSON.stringify(reading.dimensions.map(item => item.measure)) === JSON.stringify(powerNames.map((_, index) => index))
      && reading.dimensions.every(item => amount(item.value) && amount(item.reference) && (item.index === undefined) === (item.reference === 0) && (item.index === undefined || amount(item.index))));
}
export const indexText = ({ index }: PowerDimension) => index === undefined ? 'sem referência' : index.toLocaleString('pt-BR', { maximumFractionDigits: index < 10 ? 1 : 0 });
// O alvo que se defende escolhe entre ficar parado e esquivar; aparo depende de postura.
export const opponentScenario = ({ hp, attack, passive, dodge }: ReferenceOpponent) => ({ defense: String(Math.round(Math.max(passive, dodge))), hp: String(Math.floor(hp)), attack: String(Math.round(attack)) });
