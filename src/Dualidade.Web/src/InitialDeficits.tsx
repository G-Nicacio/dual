import type { InitialState } from './generationReview';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
// A porcentagem pedida e em quanto ela deu nesta ficha. Quando o arredondamento não tira nada, o recurso começa cheio.
export function InitialDeficits({ state, resolved }: { state?: InitialState; resolved?: Pick<InitialState, 'hp' | 'energy'> }) {
  if (!state) return null;
  return <>{([['hp', 'hpShare', 'HP', 'do máximo'], ['energy', 'energyShare', 'Energy', 'da reserva']] as const).map(([key, share, name, base]) => {
    const asked = state[share], deficit = asked ? resolved?.[key] : state[key];
    return deficit ? <p key={key}>Déficit inicial de {name}: {number(deficit.amount)} abaixo {base}{asked && ` (resta ${number(asked.percent)}%)`} · Fonte: {deficit.source}</p>
      : asked && <p key={key}>{name} começa cheio: {number(asked.percent)}% {base} · Fonte: {asked.source}</p>;
  })}</>;
}
