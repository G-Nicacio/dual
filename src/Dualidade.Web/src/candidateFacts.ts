import { candidateLevel, conventionalMasteries, metricValue, type QuickPreview } from './generationReview.ts';

// D09-137: como cada valor foi definido. O servidor refaz a receita e responde; aqui só se confere e se dá nome.
export type FactParameter = { kind: number; value?: number };
export type Fact = { property: string; value: number; origin: number; parameters: FactParameter[] };
export type Explanation = { campaignRevision: number; candidates: { slot: number; facts: Fact[] }[] };
type Known = { title: string; detail: string };
export const factOrigins: Known[] = [
  { title: 'Fixo na receita', detail: 'o mesmo valor para todos, escolhido pelo mestre na receita.' },
  { title: 'Manual', detail: 'o mestre informou ou transferiu pontos neste candidato.' },
  { title: 'Preservado', detail: 'veio da versão anterior deste candidato, por trava ou transferência.' },
  { title: 'Fixado, sem registro', detail: 'está fixado neste candidato, mas o rascunho não guardou quem fixou.' },
  { title: 'Concedido', detail: 'atributo extraordinário atribuído pelo mestre.' },
  { title: 'Calculado, sem sorteio', detail: 'com o nível, o Potencial e os valores já fixados deste candidato, só este resultado é possível.' },
  { title: 'Pesos sorteados', detail: 'o sorteio foi dos pesos, e a divisão dos pontos foi calculada. Outro sorteio pode dar o mesmo valor.' },
  { title: 'Sorteado', detail: 'havia mais de um resultado possível.' },
  { title: 'Não demonstrado', detail: 'um plano excepcional monta este valor por regras próprias, que esta consulta não descreve.' },
  { title: 'Especialização extrema', detail: 'o evento raro saiu para este candidato, e o sorteio escolheu este atributo e a parte dele.' },
  { title: 'Escolha inteligente', detail: 'o sorteio deu o ponto de partida, e a busca decidiu a divisão dos pontos, tenha mudado este valor ou não.' },
];
const extremeEvent = 9, optimized = 10;
const parameterNames = ['peso', 'prioritária, peso', 'especialização primária, peso', 'especialização secundária, peso', 'fora da especialização, peso', 'mínimo', 'máximo', 'excluída', 'natural convencional', 'mais comum', 'grupo de perícias, peso', 'treino anterior, posto',
  'curva normal, desvio', 'curva lognormal, desvio em %', 'peso na mistura', 'outra faixa, mínimo', 'outra faixa, máximo'];
const withoutValue = 7;
export function parameterText({ kind, value }: FactParameter, property = ''): string {
  // O limite de atributo vale para a soma, não só para o investido desta linha.
  const sum = property.startsWith('attribute:') && (kind === 5 || kind === 6) ? ' (natural mais investido)' : '';
  return kind === withoutValue ? parameterNames[kind] : `${parameterNames[kind]} ${value!.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}${sum}`;
}
// A resposta só vale se falar desta prévia inteira: os mesmos candidatos, as mesmas propriedades e os mesmos valores.
export function matchesExplanation(answer: Explanation, preview: QuickPreview): boolean {
  return answer.campaignRevision === preview.campaignRevision && answer.candidates.length === preview.candidates.length
    && preview.candidates.every((row, i) => {
      const { slot, facts } = answer.candidates[i];
      const values = new Map<string, number | null>([['level', candidateLevel(preview, row)], ['potential', metricValue(row, 'potential', preview)], ['stock', metricValue(row, 'stock', preview)],
        ...row.attributes.flatMap(item => [[`natural:${item.kind}`, item.natural], [`attribute:${item.kind}`, item.invested]] as [string, number][]),
        ...row.skills.map(item => [`skill:${item.id}`, item.points] as [string, number]),
        ...(row.masteries === null ? [] : Object.keys(conventionalMasteries).map(id => [`mastery:${id}`, row.masteries!.find(item => item.id === id)?.rank ?? 0] as [string, number]))]);
      return slot === row.slot && facts.length === values.size && new Set(facts.map(fact => fact.property)).size === facts.length
        && facts.every(fact => values.has(fact.property) && values.get(fact.property) === fact.value && factOrigins[fact.origin] !== undefined
          && (fact.origin !== extremeEvent || row.extreme?.problem === undefined && fact.property === `attribute:${row.extreme?.kind}`)
          && (fact.origin !== optimized || row.optimization !== undefined && /^(attribute|skill|mastery):/.test(fact.property))
          && fact.parameters.every(item => parameterNames[item.kind] !== undefined && (item.kind === withoutValue) === (item.value === undefined)));
    });
}
