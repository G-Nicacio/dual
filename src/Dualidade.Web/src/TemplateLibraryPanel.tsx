import { useState } from 'react';
import { api } from './api';
import { archetypes, type Archetype, type ArchetypeId } from './archetypes';
import { conventionalMasteries } from './generationReview';
import { starterIds, starterName, starterRecipe, starterVersion } from './starterTemplates';
import { TemplateKitChoice } from './TemplateKit';
import { checkTemplate, kitNames, kitParts, kitRequest, partNames, partText, planParts, rebase, setText, templateParts, type LibraryTemplate, type TemplatePage, type TemplatePart, type TemplatePin, type TemplateKit, type TemplateRecipe } from './templateLibrary';

type Labels = { attributes: string[]; skills: Record<string, string> };
const recipeVersion = 'quick-human-martial-partial-v2';
const problems: Record<string, string> = {
  template_recipe_version_unavailable: 'Foi feito com uma versão de receita que o gerador atual não tem. Continua guardado, mas não pode ser usado.',
  template_revision_unavailable: 'Uma das bases citadas não existe nesta campanha.',
  template_revision_unreadable: 'O conteúdo gravado não pôde ser lido. Nada foi alterado.',
};
const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;
const same = (left: TemplatePin, right: TemplatePin) => left.templateId === right.templateId && left.revision === right.revision;
const key = (pin: TemplatePin) => `${pin.templateId}:${pin.revision}`;

export async function readTemplates(campaign: string, revision: number, after?: string): Promise<TemplatePage> {
  const page = await api<TemplatePage>(`/api/campaigns/${campaign}/generation/templates${after ? `?after=${encodeURIComponent(after)}` : ''}`);
  if (page.currentCampaignRevision !== revision) throw new Error('A campanha mudou. Atualize a lista.');
  return { ...page, items: page.items.map(checkTemplate) };
}
async function readTemplate(campaign: string, revision: number, pin: TemplatePin): Promise<LibraryTemplate> {
  const item = checkTemplate(await api<LibraryTemplate>(`/api/campaigns/${campaign}/generation/templates/${pin.templateId}/revisions/${pin.revision}?expectedCampaignRevision=${revision}`));
  if (!same(item, pin)) throw new Error('A resposta não corresponde à versão pedida.');
  return item;
}
async function saveTemplate(campaign: string, revision: number, target: TemplatePin, name: string, parents: TemplatePin[], own: TemplatePart[], recipe: TemplateRecipe, kit?: TemplateKit) {
  const saved = await api<TemplatePin>(`/api/campaigns/${campaign}/generation/templates`, { templateId: target.templateId, expectedTemplateRevision: target.revision,
    expectedCampaignRevision: revision, recipeVersion, algorithmVersion: 1, name, parents: parents.map(({ templateId, revision }) => ({ templateId, revision })), own, recipe, kit: kitRequest(kit) });
  if (!same(saved, { templateId: target.templateId, revision: target.revision + 1 })) throw new Error('O servidor confirmou outra versão. Atualize a lista antes de continuar.');
  return saved;
}

export function TemplateLibraryPanel({ campaign, revision, disabled, page, labels, read, onPage, onGenerate, onForm, onStarter }: {
  campaign: string; revision: number; disabled: boolean; page: TemplatePage | null; labels: Labels; onPage: (page: TemplatePage | null) => void;
  onGenerate: (item: LibraryTemplate, seed: string, quantity: string) => void; onForm: (item: LibraryTemplate) => void;
  read: () => TemplateRecipe | null; onStarter: (recipe: TemplateRecipe, note: string) => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('');
  const [seed, setSeed] = useState('1');
  const [quantity, setQuantity] = useState('3');
  const [older, setOlder] = useState<LibraryTemplate | null>(null);
  const [proposal, setProposal] = useState<{ item: LibraryTemplate; parents: LibraryTemplate[]; recipe: TemplateRecipe; changed: TemplatePart[] } | null>(null);
  const off = disabled || busy;
  async function run(work: () => Promise<void>, fallback: string) {
    if (off) return;
    setBusy(true); setError(''); setStatus('');
    try { await work(); } catch (e) { setError(message(e, fallback)); } finally { setBusy(false); }
  }
  const list = (after?: string) => run(async () => { setOlder(null); setProposal(null); onPage(await readTemplates(campaign, revision, after)); }, 'Não foi possível listar os templates.');
  const duplicate = (item: LibraryTemplate) => run(async () => {
    const name = `${item.name!.slice(0, 72)} (cópia)`;
    await saveTemplate(campaign, revision, { templateId: crypto.randomUUID(), revision: 0 }, name, [], partNames, item.recipe!, item.kit);
    onPage(await readTemplates(campaign, revision)); setStatus(`“${name}” salvo. É independente: mudanças no original ou nas bases dele não chegam aqui.`);
  }, 'Não foi possível duplicar.');
  // O inicial não tem nível, Potencial nem estoque: quem os define é o formulário, tanto ao usar quanto ao duplicar.
  const starter = (id: ArchetypeId) => {
    const current = read();
    if (!current) throw new Error('O formulário da receita tem um campo inválido. Corrija-o antes; nada foi mudado.');
    const result = starterRecipe(id, current, Object.keys(labels.skills), Object.keys(conventionalMasteries), labels.attributes);
    if ('error' in result) throw new Error(result.error);
    return result;
  };
  const applyStarter = (id: ArchetypeId) => run(async () => {
    const { recipe, kept, replaced } = starter(id);
    onStarter(recipe, `o template inicial ${starterName(id)}, versão ${starterVersion}. Nível, Potencial, estoque, origem e limites continuam como estavam; ajuste o que quiser.`
      + (kept.length ? ` Continuam excluídas, como você pediu: ${kept.map(skill => labels.skills[skill]).join(', ')}.` : '')
      + (replaced.length ? ` A escolha inteligente voltou ao padrão do template: saíram ${replaced.join(', ')}. Se quiser, marque de novo.` : ''));
  }, 'Não foi possível usar o template inicial.');
  const copyStarter = (id: ArchetypeId) => run(async () => {
    const name = `${starterName(id)} (cópia do inicial)`;
    const { recipe, replaced } = starter(id);
    await saveTemplate(campaign, revision, { templateId: crypto.randomUUID(), revision: 0 }, name, [], partNames, recipe);
    onPage(await readTemplates(campaign, revision)); setStatus(`“${name}” salvo na campanha com o nível, o Potencial, o estoque, a origem e os limites que estão no formulário.${replaced.length ? ` Não foram para a cópia: ${replaced.join(', ')}.` : ''} O template inicial continua como está.`);
  }, 'Não foi possível duplicar o template inicial.');
  const compareBases = (item: LibraryTemplate) => run(async () => {
    setProposal(null);
    const parents = await Promise.all(item.parents.map(parent => readTemplate(campaign, revision, { templateId: parent.templateId, revision: parent.latestRevision })));
    if (parents.some(parent => !parent.recipe)) throw new Error('A versão mais nova de uma das bases não pode ser lida. O template continua como está.');
    const next = rebase(item, parents.map(parent => parent.recipe!));
    if (!next) throw new Error('A receita que resultaria das bases novas não é válida. O template continua como está.');
    if ('conflict' in next) throw new Error(`As bases novas divergem em: ${next.conflict.map(part => templateParts[part]).join(', ')}. Leve o template para o formulário, escolha os valores e salve uma nova versão.`);
    setProposal({ item, parents, ...next });
  }, 'Não foi possível comparar com as bases novas.');
  const acceptBases = () => run(async () => {
    const { item, parents, recipe } = proposal!;
    const saved = await saveTemplate(campaign, revision, item, item.name!, parents, item.own, recipe, item.kit);
    setProposal(null); onPage(await readTemplates(campaign, revision)); setStatus(`“${item.name}” salvo na versão ${saved.revision}. A versão anterior continua guardada.`);
  }, 'Não foi possível salvar a nova versão.');
  const from = (item: LibraryTemplate, part: TemplatePart) => {
    const source = item.sources![part];
    if (same(source, item)) return 'definido aqui';
    const parent = item.parents.find(candidate => same(candidate, source));
    return parent ? `vem de “${parent.name ?? 'base sem nome legível'}”, versão ${parent.revision}` : 'vem de uma base das bases';
  };
  const contents = (item: LibraryTemplate) => item.recipe ? <>
    <dl className="template-parts">{partNames.map(part => <div key={part}><dt>{templateParts[part]}</dt><dd>{partText(item.recipe!, part, labels.attributes, labels.skills)}
      {item.parents.length > 0 && <small className="muted"> · {from(item, part)}</small>}</dd></div>)}</dl>
    {item.kit && <p>Acompanham este template: {kitParts.flatMap(part => item.kit![part] ? [`${kitNames[part]}: ${setText(item.kit![part])}`] : []).join('; ')}. <span className="muted">São só referências: use-as na preparação.</span></p>}
    <div className="actions">
      <button type="button" disabled={off} onClick={() => onGenerate(item, seed, quantity)}>Gerar com este template</button>
      <button type="button" disabled={off} onClick={() => onForm(item)}>Levar para o formulário</button>
    </div></> : <p role="status">{problems[item.problem!] ?? 'Este template não pode ser usado agora. Nada foi alterado.'}</p>;
  return <section aria-label="Biblioteca de templates">
    <h3>Biblioteca de templates</h3>
    <p className="muted">Receitas salvas nesta campanha, só para o mestre. Salvar cria uma versão nova e guarda as anteriores: NPCs, rascunhos e templates que já existem não mudam.</p>
    <details>
      <summary>Templates iniciais ({starterIds.length})</summary>
      <p className="muted">Um por arquétipo, iguais em toda campanha e só para leitura. Trazem preferências, variabilidade de 25% (perícias em 100%) e escolha inteligente Boa. Não trazem nível, Potencial, estoque, talento nem equipamento: isso continua sendo escolha sua, e o que você já fixou não sai. Pesos, prioridades e a forma de medir da escolha inteligente são trocados. Os números são experimentais. Para alterar um deles, duplique.</p>
      {starterIds.map(id => {
        const item: Archetype = archetypes[id], names = (ids: readonly string[], known: Record<string, string>) => ids.map(value => known[value]).join(', ') || 'nenhuma';
        return <article key={id} aria-label={`Template inicial ${item.label}`}>
          <h4>{item.label} · inicial, versão {starterVersion}</h4>
          <p className="muted">{item.strength === 0 ? 'Tendência ao equilíbrio entre os seis atributos' : `Força ${item.strength}% · principais ${item.primary.map(kind => labels.attributes[kind]).join(' e ')} · secundários ${item.secondary.map(kind => labels.attributes[kind]).join(' e ')}`} · perícias: {names([...item.skills, ...(item.lesserSkills ?? [])], labels.skills)} · maestrias: {names([...item.masteries, ...(item.lesserMasteries ?? [])], conventionalMasteries)}.{item.note && ` ${item.note}`}</p>
          <div className="actions">
            <button type="button" disabled={off} onClick={() => void applyStarter(id)}>Usar {item.label} no formulário</button>
            <button type="button" disabled={off} onClick={() => void copyStarter(id)}>Duplicar {item.label}</button>
          </div></article>;
      })}
    </details>
    <button type="button" disabled={off} onClick={() => void list()}>Listar templates</button>
    {error && <p className="error" role="alert">{error}</p>}
    {status && <p role="status">{status}</p>}
    {page && <>
      {page.items.length === 0 && page.unreadable === 0 && <p>Nenhum template salvo. Gere uma prévia e use “Salvar na biblioteca”.</p>}
      {page.unreadable > 0 && <p role="status">{page.unreadable} {page.unreadable === 1 ? 'template não confere' : 'templates não conferem'} com o próprio registro e não {page.unreadable === 1 ? 'pode' : 'podem'} ser {page.unreadable === 1 ? 'mostrado' : 'mostrados'}. Nada foi apagado.</p>}
      {page.items.length > 0 && <fieldset disabled={off}><legend>Lote gerado pelo template</legend>
        <label>Seed do lote<input inputMode="numeric" maxLength={20} value={seed} onChange={e => setSeed(e.target.value)} /></label>
        <label>Quantidade do lote<input type="number" min="1" max="20" value={quantity} onChange={e => setQuantity(e.target.value)} /></label>
        <p className="muted">Seed e quantidade não fazem parte do template. Gerar substitui a revisão local não salva.</p></fieldset>}
      {page.items.map(item => <article key={item.templateId} aria-label={`Template ${item.name ?? item.templateId}`}>
        <h4>{item.name ?? 'Template sem nome legível'} · versão {item.revision}</h4>
        {item.parents.map(parent => <p key={parent.templateId} className="muted">Base: “{parent.name ?? 'sem nome legível'}”, versão {parent.revision}{parent.latestRevision > parent.revision && `. Já existe a versão ${parent.latestRevision}; ela só entra se você pedir`}.</p>)}
        {contents(item)}
        {item.recipe && <div className="actions">
          <button type="button" disabled={off} onClick={() => void duplicate(item)}>Duplicar</button>
          {item.parents.some(parent => parent.latestRevision > parent.revision) && <button type="button" disabled={off} onClick={() => void compareBases(item)}>Comparar com as bases novas</button>}
        </div>}
        {proposal?.item.templateId === item.templateId && <section aria-label={`Bases novas de ${item.name}`}>
          <p role="status">{proposal.changed.length === 0 ? 'Nenhum valor muda; só a versão citada das bases.' : 'Isto muda na próxima versão. Nada foi salvo ainda.'}</p>
          <ul>{proposal.changed.map(part => <li key={part}>{templateParts[part]}: {partText(item.recipe!, part, labels.attributes, labels.skills)} passa a {partText(proposal.recipe, part, labels.attributes, labels.skills)}</li>)}</ul>
          <div className="actions"><button type="button" disabled={off} onClick={() => void acceptBases()}>Salvar versão {item.revision + 1} com as bases novas</button>
            <button type="button" onClick={() => setProposal(null)}>Manter como está</button></div>
        </section>}
        {item.revision > 1 && <details><summary>Versões anteriores</summary>
          <form className="actions" onSubmit={e => { e.preventDefault(); const number = Number(new FormData(e.currentTarget).get('version'));
            void run(async () => { setOlder(null); setOlder(await readTemplate(campaign, revision, { templateId: item.templateId, revision: number })); }, 'Não foi possível abrir a versão.'); }}>
            <label>Número da versão (1 a {item.revision - 1})<input name="version" type="number" min="1" max={item.revision - 1} step="1" required defaultValue={item.revision - 1} disabled={off} /></label>
            <button type="submit" disabled={off}>Abrir versão</button></form>
          {older?.templateId === item.templateId && <section aria-label={`Versão ${older.revision} de ${item.name}`}><h5>{older.name ?? 'Sem nome legível'} · versão {older.revision}</h5>{contents(older)}</section>}
        </details>}
      </article>)}
      {page.next && <button type="button" disabled={off} onClick={() => void list(page.next!)}>Próxima página de templates</button>}
    </>}
  </section>;
}

export function TemplateSaveForm({ campaign, revision, disabled, recipe, page, labels, onPage }: {
  campaign: string; revision: number; disabled: boolean; recipe: TemplateRecipe | null; page: TemplatePage | null; labels: Labels; onPage: (page: TemplatePage) => void;
}) {
  const [newId, setNewId] = useState(() => crypto.randomUUID() as string);
  // O destino é a versão que o mestre escolheu, junto com as bases dela. Uma lista atualizada depois não troca nenhuma das duas.
  const [existing, setExisting] = useState<LibraryTemplate | null>(null);
  const [name, setName] = useState('');
  const [bases, setBases] = useState<LibraryTemplate[]>([]);
  const [kit, setKit] = useState<TemplateKit>({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('');
  const items = page?.items ?? [];
  const versions = items.filter(item => item.name);
  const targets = existing && !versions.some(item => same(item, existing)) ? [existing, ...versions] : versions;
  const choices = [...bases, ...items.filter(item => item.recipe && item.templateId !== existing?.templateId && !bases.some(base => base.templateId === item.templateId))];
  const plan = recipe ? planParts(recipe, bases.map(base => base.recipe!)) : [];
  const own = plan.filter(row => row.from !== 'base' || existing?.own.includes(row.part)).map(row => row.part);
  const off = disabled || busy || !recipe;
  async function run(work: () => Promise<void>, fallback: string) {
    setBusy(true); setError(''); setStatus('');
    try { await work(); } catch (e) { setError(message(e, fallback)); } finally { setBusy(false); }
  }
  // O destino só muda depois que todas as bases abriram. Se uma falhar, fica o que estava: salvar por cima sem elas perderia a herança calado.
  // Uma versão nova parte das mesmas versões de base que a atual cita, não das mais recentes.
  const choose = (item: LibraryTemplate | null) => run(async () => {
    const loaded = await Promise.all((item?.parents ?? []).map(parent => readTemplate(campaign, revision, parent)));
    if (loaded.some(base => !base.recipe)) throw new Error(`Uma das bases de “${item!.name}” não pode ser lida, então ele não pode receber versão nova. O destino não mudou.`);
    setExisting(item); setName(item?.name ?? ''); setBases(loaded); setKit(item?.kit ?? {});
  }, `Não foi possível abrir as bases${item ? ` de “${item.name}”` : ''}. O destino não mudou.`);
  const save = () => run(async () => {
    const saved = await saveTemplate(campaign, revision, existing ?? { templateId: newId, revision: 0 }, name.trim(), bases, own, recipe!, kit);
    setStatus(`“${name.trim()}” salvo na versão ${saved.revision}.`);
    if (!existing) setNewId(crypto.randomUUID());
    setExisting(null); setName(''); setBases([]); setKit({});
    onPage(await readTemplates(campaign, revision));
  }, 'Não foi possível salvar o template.');
  return <section aria-label="Salvar na biblioteca">
    <h4>Salvar na biblioteca</h4>
    <p className="muted">Guarda a receita desta prévia, sem seed, quantidade, travas, atributos extraordinários, candidatos nem Relíquias.</p>
    {!recipe ? <p role="status">Esta prévia tem planos de um indivíduo só e não pode virar template.</p> : <form aria-label="Salvar template" onSubmit={e => { e.preventDefault(); if (!off) void save(); }}>
      {targets.length > 0 && <label>Destino<select value={existing ? key(existing) : ''} disabled={off} onChange={e => void choose(targets.find(item => key(item) === e.target.value) ?? null)}>
        <option value="">Template novo</option>
        {targets.map(item => <option key={key(item)} value={key(item)}>Versão {item.revision + 1} de {item.name}</option>)}
      </select></label>}
      <label>Nome do template<input value={name} maxLength={80} required disabled={off} onChange={e => setName(e.target.value)} /></label>
      {choices.length > 0 && <fieldset disabled={off}><legend>Bases (opcional)</legend>
        <p className="muted">O que for igual à base fica herdado da versão marcada. Uma versão nova da base não altera este template.</p>
        {choices.map(item => <label key={key(item)} className="checkbox"><input type="checkbox" checked={bases.includes(item)}
          onChange={e => setBases(old => e.target.checked ? [...old, item] : old.filter(base => base !== item))} />Usar “{item.name}”, versão {item.revision}, como base</label>)}
      </fieldset>}
      {bases.length > 0 && <ul aria-label="O que será herdado">{plan.map(row => <li key={row.part}>{templateParts[row.part]}: {partText(recipe, row.part, labels.attributes, labels.skills)}, {
        row.from === 'conflict' ? 'definido aqui porque as bases divergem' : own.includes(row.part) ? 'definido aqui' : 'herdado'}</li>)}</ul>}
      <TemplateKitChoice campaign={campaign} revision={revision} disabled={off} kit={kit} onChange={setKit} />
      <button type="submit" disabled={off || !name.trim() || bases.length > 8}>{busy ? 'Aguarde…' : existing ? `Salvar versão ${existing.revision + 1}` : 'Salvar template'}</button>
    </form>}
    {error && <p className="error" role="alert">{error}</p>}
    {status && <p role="status">{status}</p>}
  </section>;
}
