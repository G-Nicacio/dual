import { useState } from 'react';
import { api, ApiError, refusal } from './api';
import { compositeOrigins, compositeRequest, draftRecipe, draftRows, impossibleText, matchesComposite, maximumGroups, originChance, parseCounts, parseOrigins, partKey, recipeDifferences, samePopulation, type CompositeGroup, type CompositeGroupResult, type CompositeOrigin, type CompositePart, type CompositeRequest, type CompositeResult, type QuotaAxis } from './composite';
import { sameDraftRows, type DraftRow, type QuickPreview } from './generationReview';
import { chanceText } from './equipmentSets';
import { partText, templateParts, type LibraryTemplate, type TemplatePage } from './templateLibrary';

type Labels = { attributes: string[]; skills: Record<string, string> };
type Row = { id: string; name: string; template: LibraryTemplate; axis: QuotaAxis; quantity: string; counts: string; origins: Partial<Record<CompositeOrigin, string>> };
type QuickDraft = { draftId: string; draftRevision: number; preview: QuickPreview; review: DraftRow[] };
// O ID é da parte, não do lote: sobrevive a gerar de novo e a uma resposta perdida. Só a página recarregada o perde.
type Saved = Record<string, { id: string; done: boolean; revision: number }>;
const number = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 6 });
const templateKey = (item: LibraryTemplate) => `${item.templateId}:${item.revision}`;

function toGroup(row: Row): CompositeGroup | string {
  const recipe = row.template.recipe!;
  if (row.axis === 'none') return { name: row.name, quantity: Number(row.quantity), recipe };
  if (row.axis === 'origin' || row.axis === 'originWeight') {
    const exact = row.axis === 'origin', values = parseOrigins(row.origins, row.axis);
    if (!values) return `“${row.name || 'Grupo sem nome'}”: ${exact ? 'escreva quantos de cada origem, em número inteiro. Origem vazia fica fora; zero não é aceito.' : 'escreva o peso de cada origem, em número inteiro de 0 a 1.000.000, com ao menos um acima de zero. Origem vazia fica fora.'}`;
    return exact ? { name: row.name, quantity: values.reduce((sum, item) => sum + item.value, 0), recipe, origins: values.map(item => ({ origin: item.origin, count: item.value })) }
      : { name: row.name, quantity: Number(row.quantity), recipe, originWeights: values.map(item => ({ origin: item.origin, weight: item.value })) };
  }
  const counts = parseCounts(row.counts, row.axis);
  if (!counts) return `“${row.name || 'Grupo sem nome'}”: escreva as cotas como ${row.axis === 'level' ? '1;3' : '0,5;3'}, uma por linha, sem repetir valor.`;
  const quantity = counts.reduce((sum, item) => sum + item.count, 0);
  return { name: row.name, quantity, recipe, ...(row.axis === 'level' ? { levels: counts.map(item => ({ level: item.value, count: item.count })) } : { potentials: counts.map(item => ({ potential: item.value, count: item.count })) }) };
}

export function CompositePanel({ campaign, revision, disabled, page, labels, onDraft }: {
  campaign: string; revision: number; disabled: boolean; page: TemplatePage | null; labels: Labels; onDraft: (id: string) => void;
}) {
  const [rows, setRows] = useState<Row[]>([]);
  const [choice, setChoice] = useState('');
  const [seed, setSeed] = useState('1');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('');
  const [made, setMade] = useState<{ request: CompositeRequest; result: CompositeResult } | null>(null);
  const [saved, setSaved] = useState<Saved>({});
  const usable = page?.items.filter(item => item.recipe) ?? [];
  const chosen = usable.find(item => templateKey(item) === choice) ?? usable[0];
  const off = disabled || busy;
  const outdated = made !== null && made.result.campaignRevision !== revision;
  const change = (id: string, next: Partial<Row>) => setRows(old => old.map(row => row.id === id ? { ...row, ...next } : row));
  async function run(work: () => Promise<void>, fallback: string) {
    if (off) return;
    setBusy(true); setError(''); setStatus('');
    try { await work(); } catch (e) { setError(e instanceof Error ? e.message : fallback); } finally { setBusy(false); }
  }
  const generate = () => run(async () => {
    const groups = rows.map(toGroup);
    const wrong = groups.find(group => typeof group === 'string');
    if (typeof wrong === 'string') throw new Error(wrong);
    const request = compositeRequest(groups as CompositeGroup[], seed, revision);
    if (typeof request === 'string') throw new Error(request);
    const result = await api<CompositeResult>(`/api/campaigns/${campaign}/generation/composite-preview`, request);
    if (!matchesComposite(result, request)) throw new Error('A resposta não corresponde ao lote pedido. O lote anterior foi preservado.');
    setMade({ request, result });
  }, 'Não foi possível gerar o lote composto.');
  const ready = made?.result.groups.flatMap(group => group.parts.filter(part => part.preview).map(part => ({ group, part, key: partKey(group.name, part) }))) ?? [];
  const missing = ready.filter(item => !saved[item.key]?.done);
  const others = Object.entries(saved).filter(([key, entry]) => entry.done && !ready.some(item => item.key === key)).length;
  // Único caminho para gravar uma parte, usado por "salvar todos" e por "salvar e revisar".
  async function savePart({ group, part, key }: (typeof ready)[number]): Promise<string> {
    if (saved[key]?.done) return saved[key].id;
    const id = saved[key]?.id ?? crypto.randomUUID(), preview = part.preview!, review = draftRows(group, part);
    // O ID fica registrado antes do envio: repetir depois de uma queda reencontra o mesmo rascunho.
    setSaved(old => ({ ...old, [key]: { id, done: false, revision } }));
    try {
      const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts`, { draftId: id, expectedDraftRevision: 0, recipeVersion: preview.recipeVersion,
        algorithmVersion: preview.algorithmVersion, masteryBudgetVersion: preview.masteryBudgetVersion, recipe: draftRecipe(preview), review });
      if (draft.draftId !== id || draft.draftRevision !== 1 || JSON.stringify(draft.preview) !== JSON.stringify(preview) || !sameDraftRows(draft.review, review))
        throw new Error('A resposta do rascunho não confere.');
    } catch (e) {
      // O envio anterior chegou e só a resposta se perdeu, e desde então o rascunho ou a campanha mudou: é o mesmo rascunho, não um novo.
      if (!(e instanceof ApiError && e.code === 'stale_generation_draft_revision')) throw e;
      const draft = await api<QuickDraft>(`/api/campaigns/${campaign}/generation/quick-drafts/${id}`);
      if (draft.draftId !== id || !samePopulation(draft.preview, preview)) throw new Error('Já existe um rascunho com outro conteúdo neste endereço. Nada foi alterado.', { cause: e });
      setSaved(old => ({ ...old, [key]: { id, done: true, revision: draft.preview.campaignRevision } }));
      return id;
    }
    setSaved(old => ({ ...old, [key]: { id, done: true, revision } }));
    return id;
  }
  const saveAll = () => run(async () => {
    let done = 0;
    for (const item of missing) {
      try { await savePart(item); } catch (e) {
        throw new Error(`${done} de ${missing.length} rascunhos salvos agora. “${item.group.name}” parou: ${e instanceof Error ? e.message : 'falha ao salvar.'} Os já salvos continuam guardados; tente de novo para salvar o resto.`, { cause: e });
      }
      done++;
    }
    setStatus(`${done} ${done === 1 ? 'rascunho salvo' : 'rascunhos salvos'}. Cada um é revisado e confirmado separadamente.`);
  }, 'Não foi possível salvar os rascunhos.');
  const review = async (item: (typeof ready)[number]) => {
    let id = '';
    await run(async () => { id = await savePart(item); }, 'Não foi possível salvar o rascunho.');
    if (id) onDraft(id);
  };
  const partName = (part: CompositePart) => part.origin ? compositeOrigins[part.origin] : part.level !== undefined ? `Nível ${part.level}` : part.potential !== undefined ? `Potencial ${number(part.potential)}` : 'Grupo inteiro';
  const groupText = (group: CompositeGroup, part: ReturnType<typeof recipeDifferences>[number]) => part === 'origin' && (group.origins || group.originWeights)
    ? `${group.origins ? `exato: ${group.origins.map(item => `${item.count} de ${compositeOrigins[item.origin]}`).join(', ')}` : `por peso: ${group.originWeights!.map(item => `${compositeOrigins[item.origin]} ${number(item.weight)}`).join(', ')}`}, no lugar de ${partText(group.recipe, part, labels.attributes, labels.skills)}` : part === 'level' && group.levels ? `exato: ${group.levels.map(item => `${item.count} de N${item.level}`).join(', ')}, no lugar de ${partText(group.recipe, part, labels.attributes, labels.skills)}`
    : part === 'potential' && group.potentials ? `exato: ${group.potentials.map(item => `${item.count} de ${number(item.potential)}`).join(', ')}, no lugar de ${partText(group.recipe, part, labels.attributes, labels.skills)}` : partText(group.recipe, part, labels.attributes, labels.skills);
  const drawn = (group: CompositeGroup) => [group.recipe.levelChoices && !group.levels && 'nível', group.recipe.genetics?.potentialChoices && !group.potentials && 'Potencial', group.originWeights && 'origem'].filter(Boolean).join(' e ');
  const showPart = (group: CompositeGroupResult, part: CompositePart) => {
    const key = partKey(group.name, part), draft = saved[key];
    return <li key={partName(part)}>{partName(part)}: {part.preview?.candidates.length ?? 0} de {part.requested}.{part.preview ? <>
      {' '}<span className="muted">Seed {part.seed}.{draft?.done && ` Rascunho ${draft.id}.`}{draft?.done && draft.revision !== revision && ' Salvo antes de a campanha mudar: revalide pela lista de rascunhos.'}</span>{' '}
      {draft?.done ? <button type="button" disabled={off} onClick={() => onDraft(draft.id)}>Abrir rascunho de {group.name}, {partName(part)}</button>
        : <button type="button" disabled={off || outdated} onClick={() => void review({ group, part, key })}>Salvar e revisar {group.name}, {partName(part)}</button>}</>
      : <strong> {refusal(part.error!)} Nenhum outro candidato entrou no lugar.</strong>}</li>;
  };
  const differences = made ? recipeDifferences(made.request.groups) : [];
  return <section aria-label="Lote composto">
    <h3>Lote composto</h3>
    <p className="muted">Vários grupos de uma vez, cada um com um template da biblioteca. Cota exata é contagem: sai com aqueles números ou aparece como faltando. Peso só influencia o sorteio. Nada é gravado até você salvar.</p>
    {usable.length === 0 ? <p>Liste os templates da biblioteca para montar os grupos.</p> : <div className="actions fields">
      <label>Template do grupo<select value={chosen ? templateKey(chosen) : ''} disabled={off} onChange={e => setChoice(e.target.value)}>
        {usable.map(item => <option key={templateKey(item)} value={templateKey(item)}>{item.name}, versão {item.revision}</option>)}</select></label>
      <button type="button" disabled={off || !chosen || rows.length >= maximumGroups} onClick={() => setRows(old => [...old, { id: crypto.randomUUID(), name: old.some(row => row.name === chosen!.name!.slice(0, 60)) ? '' : chosen!.name!.slice(0, 60),
        template: chosen!, axis: 'none', quantity: '3', counts: '', origins: {} }])}>Adicionar grupo</button></div>}
    {rows.length > 0 && <form aria-label="Montar lote composto" onSubmit={e => { e.preventDefault(); void generate(); }}>
      {rows.map((row, index) => <fieldset key={row.id} disabled={off}><legend>Grupo {index + 1} · {row.template.name}, versão {row.template.revision}</legend>
        <label>Nome do grupo {index + 1}<input value={row.name} maxLength={60} required onChange={e => change(row.id, { name: e.target.value })} /></label>
        <label>Quantos no grupo {index + 1}<select value={row.axis} onChange={e => change(row.id, { axis: e.target.value as QuotaAxis, counts: '', origins: {} })}>
          <option value="none">Só a quantidade</option><option value="level">Cota exata por nível</option><option value="potential">Cota exata por Potencial</option><option value="origin">Cota exata por origem</option><option value="originWeight">Origem sorteada por peso</option></select></label>
        {row.axis === 'none' || row.axis === 'originWeight' ? <label>Quantidade do grupo {index + 1}<input type="number" min="1" max="20" required value={row.quantity} onChange={e => change(row.id, { quantity: e.target.value })} /></label>
          : row.axis !== 'origin' && <label>{row.axis === 'level' ? 'Níveis' : 'Potenciais'} do grupo {index + 1} (valor;quantidade por linha)<textarea rows={3} required value={row.counts} onChange={e => change(row.id, { counts: e.target.value })} /></label>}
        {(row.axis === 'origin' || row.axis === 'originWeight') && <fieldset><legend>{row.axis === 'origin' ? 'Quantos' : 'Peso'} por origem no grupo {index + 1}</legend>
          <p className="muted">{row.axis === 'origin' ? 'Contagem exata de cada origem.' : 'Peso é influência, não contagem: peso 3 contra peso 1 dá 75% e 25% de chance por candidato. Peso zero mantém a origem na lista, sem chance.'} Vazio deixa a origem fora. Não há valor sugerido.</p>
          {(Object.keys(compositeOrigins) as CompositeOrigin[]).map(origin => <label key={origin}>{compositeOrigins[origin]}<input inputMode="numeric" maxLength={7} value={row.origins[origin] ?? ''}
            onChange={e => change(row.id, { origins: { ...row.origins, [origin]: e.target.value } })} /></label>)}</fieldset>}
        <button type="button" onClick={() => setRows(old => old.filter(item => item.id !== row.id))}>Remover grupo {index + 1}</button></fieldset>)}
      <label>Seed do lote composto<input inputMode="numeric" maxLength={20} required disabled={off} value={seed} onChange={e => setSeed(e.target.value)} /></label>
      <p className="muted">O nome faz parte da seed do grupo. Mudar a ordem, tirar ou acrescentar outro grupo não muda os candidatos dele; mudar o nome muda.</p>
      <button type="submit" disabled={off}>{busy ? 'Aguarde…' : 'Gerar lote composto'}</button></form>}
    {error && <p className="error" role="alert">{error}</p>}
    {status && <p role="status">{status}</p>}
    {made && <section aria-label="Resultado do lote composto">
      <h4>{made.result.generated} de {made.result.requested} candidatos gerados · seed {made.result.seed}</h4>
      {made.result.generated < made.result.requested && <p role="status">Faltam {made.result.requested - made.result.generated}. O lote está incompleto: as partes que falharam estão marcadas abaixo com o motivo.</p>}
      {outdated && <p role="status">A campanha mudou depois deste lote. Os rascunhos salvos continuam guardados. Gerar de novo com os mesmos nomes, templates, quantidades e seed só devolve os mesmos candidatos se as regras e o catálogo que valem para eles não tiverem mudado.</p>}
      {made.result.groups.map((group, index) => <article key={group.name} aria-label={`Grupo ${group.name}`}>
        <h5>{group.name} · {group.generated} de {group.requested}</h5>
        {(made.request.groups[index].levels || made.request.groups[index].potentials) && <p className="muted">Cota escolhida por você: substitui {made.request.groups[index].levels ? 'o nível' : 'o Potencial'} do template, mesmo com valores que ele não previa. O template não muda.</p>}
        {(made.request.groups[index].origins || group.originOdds) && <p className="muted">Origem escolhida por você neste lote: substitui a do template, que não muda.</p>}
        {group.originOdds && <><div className="table-review"><table aria-label={`Sorteio de origem de ${group.name}`}><thead><tr><th scope="col">Origem</th><th scope="col">Peso</th><th scope="col">Chance pedida</th><th scope="col">Chance que valeu</th><th scope="col">Sorteados</th></tr></thead>
          <tbody>{group.originOdds.map(row => <tr key={row.origin}><th scope="row">{compositeOrigins[row.origin]}</th><td>{number(row.weight)}</td><td>{chanceText(row.requested)}</td>
            <td>{originChance(made.request.groups[index], row)}</td><td>{row.drawn}</td></tr>)}</tbody></table></div>
          {impossibleText(made.request.groups[index], group.originOdds) && <p role="status">{impossibleText(made.request.groups[index], group.originOdds)}</p>}</>}
        {drawn(made.request.groups[index]) && <p className="muted">Sorteado por peso: {drawn(made.request.groups[index])}. A contagem de cada valor pode variar.</p>}
        <ul>{group.parts.map(part => showPart(group, part))}</ul></article>)}
      {made.request.groups.length > 1 && <details><summary>O que muda entre as receitas</summary>
        {differences.length === 0 ? <p>As receitas são iguais. Só o nome, e com ele a seed, separa os grupos.</p> : <div className="table-review"><table><thead><tr><th scope="col">Grupo</th>{differences.map(part => <th key={part} scope="col">{templateParts[part]}</th>)}</tr></thead>
          <tbody>{made.request.groups.map(group => <tr key={group.name}><th scope="row">{group.name}</th>{differences.map(part => <td key={part}>{groupText(group, part)}</td>)}</tr>)}</tbody></table></div>}</details>}
      {others > 0 && <p role="status">{others} {others === 1 ? 'rascunho salvo de um lote anterior continua guardado' : 'rascunhos salvos de lotes anteriores continuam guardados'} na lista de rascunhos.</p>}
      {missing.length > 0 && <button type="button" disabled={off || outdated} onClick={() => void saveAll()}>Salvar {missing.length === 1 ? '1 rascunho' : `${missing.length} rascunhos`}</button>}
      <p className="muted">Cada parte vira um rascunho e é confirmada separadamente. Confirmar uma muda a campanha, então as outras pedem revalidação antes. Ela só passa se a reconstrução for idêntica; se uma regra mudou, o rascunho é recusado e fica como histórico.</p>
      <p className="muted">Este painel lembra quais partes já viraram rascunho até a página ser recarregada. Depois disso, abra os rascunhos pela lista: salvar o mesmo lote de novo criaria outros.</p>
    </section>}
  </section>;
}
