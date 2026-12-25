import { useState } from 'react';
import { api, refusal } from './api';
import { checkSet, equipmentPositions, integrityText, modelName, rarityName, type EquipmentRecipe, type EquipmentSet, type EquipmentSetPage, type SetPin } from './equipmentSets';

const message = (error: unknown, fallback: string) => error instanceof Error ? error.message : fallback;
const key = (pin: SetPin) => `${pin.setId}:${pin.revision}`;
const same = (left: SetPin, right: SetPin) => left.setId === right.setId && left.revision === right.revision;

// Guardar e usar conjuntos. Usar só preenche a escolha da preparação: nenhum item existe antes de o mestre confirmar as fichas.
export function EquipmentSetPanel({ campaign, revision, disabled, models, recipe, onUse }: {
  campaign: string; revision: number; disabled: boolean; models: { id: string; version: string; name: string; rarity: number }[];
  recipe: EquipmentRecipe | null; onUse: (recipe: EquipmentRecipe) => void;
}) {
  const [page, setPage] = useState<EquipmentSetPage | null>(null);
  const [newId, setNewId] = useState(() => crypto.randomUUID() as string);
  // O destino é a versão que o mestre viu ao escolher; atualizar a lista depois não a troca.
  const [target, setTarget] = useState<EquipmentSet | null>(null);
  const [name, setName] = useState('');
  const [older, setOlder] = useState<EquipmentSet | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [status, setStatus] = useState('');
  const off = disabled || busy;
  const base = `/api/campaigns/${campaign}/generation/equipment-sets`;
  async function run(work: () => Promise<void>, fallback: string) {
    if (off) return;
    setBusy(true); setError(''); setStatus('');
    try { await work(); } catch (e) { setError(message(e, fallback)); } finally { setBusy(false); }
  }
  async function read(after?: string) {
    const next = await api<EquipmentSetPage>(`${base}${after ? `?after=${encodeURIComponent(after)}` : ''}`);
    if (next.currentCampaignRevision !== revision) throw new Error('A campanha mudou. Reabra o rascunho e revalide antes de usar a biblioteca.');
    setOlder(null); setPage({ ...next, items: next.items.map(checkSet) });
  }
  const list = (after?: string) => run(() => read(after), 'Não foi possível listar os conjuntos.');
  const open = (item: EquipmentSet, version: number) => run(async () => {
    setOlder(null);
    const old = checkSet(await api<EquipmentSet>(`${base}/${item.setId}/revisions/${version}?expectedCampaignRevision=${revision}`));
    if (!same(old, { setId: item.setId, revision: version })) throw new Error('A resposta não corresponde à versão pedida.');
    setOlder(old);
  }, 'Não foi possível abrir a versão.');
  const save = () => run(async () => {
    const pin = target ?? { setId: newId, revision: 0 };
    const saved = await api<SetPin>(base, { setId: pin.setId, expectedSetRevision: pin.revision, expectedCampaignRevision: revision, name: name.trim(), recipe });
    if (!same(saved, { setId: pin.setId, revision: pin.revision + 1 })) throw new Error('O servidor confirmou outra versão. Atualize a lista antes de continuar.');
    if (!target) setNewId(crypto.randomUUID());
    setTarget(null); setName('');
    setStatus(`“${name.trim()}” salvo na versão ${saved.revision}. NPCs que já existem não mudam.`);
    await read();
  }, 'Não foi possível salvar o conjunto.');
  const use = (item: EquipmentSet) => { onUse(item.recipe!); setError(''); setStatus(`“${item.name}”, versão ${item.revision}, levado para a preparação no lugar da escolha anterior. Nada foi entregue: prepare as fichas e confirme.`); };
  const contents = (item: EquipmentSet) => <>
    {item.recipe && <><p>{item.recipe.assisted ? 'Alternativas para sortear por NPC; a mochila vai para todos.' : 'O mesmo conjunto para todos.'}</p>
      <ul>{item.recipe.items.map(row => <li key={JSON.stringify([row.modelId, row.version, row.placement])}>{modelName(row, models)} · {equipmentPositions[row.placement]} · {row.quantity} un.{integrityText(row)}</li>)}</ul>
      {item.recipe.rarityWeights && <p className="muted">Pesos digitados: {item.recipe.rarityWeights.map(row => `${rarityName(row.rarity)} peso ${row.weight}`).join(', ')}</p>}</>}
    {item.problem ? <p role="status">{refusal(item.problem)} Este conjunto não pode ser usado agora.</p>
      : <button type="button" disabled={off} onClick={() => use(item)}>Usar “{item.name}”, versão {item.revision}</button>}
  </>;
  const versions = (page?.items ?? []).filter(item => item.recipe);
  const targets = target && !versions.some(item => same(item, target)) ? [target, ...versions] : versions;
  return <section aria-label="Conjuntos de equipamento">
    <h5>Conjuntos reutilizáveis</h5>
    <p className="muted">Escolhas guardadas nesta campanha, só para o mestre. Um conjunto não é um item: usar um só preenche a escolha acima. Salvar cria versão nova e guarda as anteriores.</p>
    <button type="button" disabled={off} onClick={() => void list()}>Listar conjuntos</button>
    {error && <p className="error" role="alert">{error}</p>}
    {status && <p role="status">{status}</p>}
    {page && <>
      {page.items.length === 0 && page.unreadable === 0 && <p>Nenhum conjunto salvo.</p>}
      {page.unreadable > 0 && <p role="status">{page.unreadable} {page.unreadable === 1 ? 'conjunto não confere' : 'conjuntos não conferem'} com o próprio registro. Nada foi apagado.</p>}
      {page.items.map(item => <article key={item.setId} aria-label={`Conjunto ${item.name ?? item.setId}`}>
        <h6>{item.name ?? 'Conjunto sem nome legível'} · versão {item.revision}</h6>
        {contents(item)}
        {item.revision > 1 && <details><summary>Versões anteriores</summary>
          <form className="actions" onSubmit={e => { e.preventDefault(); void open(item, Number(new FormData(e.currentTarget).get('version'))); }}>
            <label>Número da versão (1 a {item.revision - 1})<input name="version" type="number" min="1" max={item.revision - 1} step="1" required defaultValue={item.revision - 1} disabled={off} /></label>
            <button type="submit" disabled={off}>Abrir versão</button></form>
          {older?.setId === item.setId && <section aria-label={`Versão ${older.revision} de ${item.name}`}><p>{older.name ?? 'Sem nome legível'} · versão {older.revision}</p>{contents(older)}</section>}
        </details>}
      </article>)}
      {page.next && <button type="button" disabled={off} onClick={() => void list(page.next!)}>Próxima página de conjuntos</button>}
    </>}
    {recipe && <fieldset disabled={off}><legend>Guardar a escolha atual</legend>
      {targets.length > 0 && <label>Destino do conjunto<select value={target ? key(target) : ''} onChange={e => { const next = targets.find(item => key(item) === e.target.value) ?? null; setTarget(next); setName(next?.name ?? ''); }}>
        <option value="">Conjunto novo</option>
        {targets.map(item => <option key={key(item)} value={key(item)}>Versão {item.revision + 1} de {item.name}</option>)}
      </select></label>}
      <label>Nome do conjunto<input maxLength={80} value={name} onChange={e => setName(e.target.value)} /></label>
      <button type="button" disabled={!name.trim()} onClick={() => void save()}>{target ? `Salvar versão ${target.revision + 1} do conjunto` : 'Salvar conjunto'}</button>
    </fieldset>}
  </section>;
}
