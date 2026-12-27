import { useState } from 'react';
import { api } from './api';
import { conventionalMasteries } from './generationReview';
import { refusalCause } from './generationStatistics';
import { matchesSample, reaching, shareWithMargin, spread, type SampleOdds } from './sampleOdds';

const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 1 });
const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];

// Só leitura. Quem usa dá a receita que está sendo conferida.
export function SampleOddsPanel({ campaign, revision, request, skillNames }: { campaign: string; revision: number; request: { limits?: { voxRank?: number } }; skillNames: Record<string, string> }) {
  const [busy, setBusy] = useState(false), [error, setError] = useState(''), [read, setRead] = useState<{ request: object; value: SampleOdds } | null>(null);
  const sample = read?.request === request ? read.value : null, total = sample?.accepted ?? 0;
  async function measure() {
    setBusy(true); setError(''); setRead(null);
    try {
      const value = await api<SampleOdds>(`/api/campaigns/${campaign}/generation/quick-sample`, request);
      if (!matchesSample(value, revision, Object.keys(skillNames), Object.keys(conventionalMasteries), request.limits?.voxRank)) throw new Error('A resposta não corresponde a esta receita. Nada foi mostrado.');
      setRead({ request, value });
    } catch (e) { setError(e instanceof Error ? e.message : 'Não foi possível estimar.'); } finally { setBusy(false); }
  }
  return <section aria-label="Estimativa por amostra">
    <p>Atributos com variabilidade, maestrias e tudo que passa pela escolha inteligente não têm fórmula exata. Dá para estimar: o gerador cria centenas de candidatos com esta receita, conta o que saiu e joga fora. São 400 candidatos, ou 100 quando a receita tem escolha inteligente.</p>
    <button type="button" disabled={busy} onClick={() => void measure()}>{busy ? 'Gerando a amostra…' : 'Estimar por amostra'}</button>
    {error && <p className="error" role="alert">{error}</p>}
    {sample && <>
      <p role="status">{sample.accepted === sample.asked ? `${sample.asked} candidatos na amostra.` : `${sample.accepted} de ${sample.asked} gerações couberam na receita; as outras foram recusadas e não entram na conta.`}</p>
      {sample.refused && <ul aria-label="Recusas da amostra">{sample.refused.map(row => <li key={row.error}>{number(row.count)} de {number(sample.asked)}: {refusalCause(row.error)}.</li>)}</ul>}
      {total > 0 && <>
        <div className="table-review" tabIndex={0} role="region" aria-label="Atributos na amostra"><table><thead><tr><th scope="col">Atributo</th><th scope="col">Média</th><th scope="col">Metade fica até</th><th scope="col">8 em cada 10 ficam entre</th></tr></thead>
          <tbody>{sample.attributes.map(row => { const item = spread(row.values)!; return <tr key={row.kind}><th scope="row">{attributes[row.kind]}</th><td>{number(item.mean)}</td><td>{number(item.middle)}</td><td>{item.low === item.high ? `sempre ${number(item.low)}` : `${number(item.low)} e ${number(item.high)}`}</td></tr>; })}</tbody></table></div>
        <div className="table-review" tabIndex={0} role="region" aria-label="Maestrias na amostra"><table><thead><tr><th scope="col">Maestria</th><th scope="col">Treinada</th><th scope="col">Posto 3 ou mais</th><th scope="col">Posto médio</th></tr></thead>
          <tbody>{[...sample.masteries].sort((a, b) => Number(b.id === 'vox') - Number(a.id === 'vox')).map(row => <tr key={row.id}><th scope="row">{row.id === 'vox' ? 'Vox (posto pedido)' : conventionalMasteries[row.id]}</th><td>{shareWithMargin(reaching(row.values, 1), total)}</td><td>{shareWithMargin(reaching(row.values, 3), total)}</td><td>{number(spread(row.values)!.mean)}</td></tr>)}</tbody></table></div>
        <details><summary>Perícias na mesma amostra</summary><div className="table-review" tabIndex={0} role="region" aria-label="Perícias na amostra"><table><thead><tr><th scope="col">Perícia</th><th scope="col">1 ponto ou mais</th><th scope="col">Média</th></tr></thead>
          <tbody>{sample.skills.map(row => <tr key={row.id}><th scope="row">{skillNames[row.id]}</th><td>{shareWithMargin(reaching(row.values, 1), total)}</td><td>{number(spread(row.values)!.mean)}</td></tr>)}</tbody></table></div></details>
        <p className="muted">É estimativa, não garantia. Entre parênteses está a faixa em que a chance verdadeira fica 95 vezes em 100. As seeds da amostra são próprias: ela não mostra nem adianta o seu lote.</p></>}
    </>}
  </section>;
}
