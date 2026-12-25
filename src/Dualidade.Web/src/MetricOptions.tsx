import { metrics } from './generationReview';

// D09-150: a mesma separação da comparação lado a lado, em toda escolha de métrica.
export function MetricOptions() {
  return <>{([['defined', 'Definido nesta prévia'], ['projection', 'Projeção preliminar']] as const).map(([scope, title]) =>
    <optgroup key={scope} label={title}>{metrics.filter(item => item.scope === scope).map(item => <option key={item.id} value={item.id}>{item.label}</option>)}</optgroup>)}</>;
}
