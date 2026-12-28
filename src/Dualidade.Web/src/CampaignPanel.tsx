import { lazy, useRef, useState, type FormEvent } from 'react';
import { Confirmation } from './components';
import { surfaces, type Mesa, type Command } from './mesa';
import { Tutorial, TutorialInvite } from './Tutorial';
import { CampaignNav } from './CampaignNav';
import { DeferredPanel } from './DeferredPanel';
import { RestPanel, RestResults } from './RestPanel';
import { CombatPanel } from './CombatPanel';
import { ArenaPanel } from './ArenaPanel';
import { TablePanel, PersistentReaction } from './TablePanel';
const SheetEditor = lazy(() => import('./SheetEditor').then(module => ({ default: module.SheetEditor })));
const SheetCatalogEditor = lazy(() => import('./SheetCatalogEditor').then(module => ({ default: module.SheetCatalogEditor })));
const GenerationPanel = lazy(() => import('./GenerationPanel').then(module => ({ default: module.GenerationPanel })));
const CharacterPowerPanel = lazy(() => import('./SheetPowerPanel').then(module => ({ default: module.CharacterPowerPanel })));
const CyberneticsPanel = lazy(() => import('./CyberneticsPanel').then(module => ({ default: module.CyberneticsPanel })));
const RitualsPanel = lazy(() => import('./RitualsPanel').then(module => ({ default: module.RitualsPanel })));
const EconomyPanel = lazy(() => import('./EconomyPanel').then(module => ({ default: module.EconomyPanel })));
const AssetPanel = lazy(() => import('./AssetPanel').then(module => ({ default: module.AssetPanel })));
function form(event: FormEvent<HTMLFormElement>) { event.preventDefault(); return new FormData(event.currentTarget); }
function val(data: FormData, name: string) { return String(data.get(name) ?? ''); }
export function CampaignPanel({ mesa, busy, command, inviteLink, initialCharacter, rail }: {
  mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean>; inviteLink: string;
  initialCharacter?: string; rail: HTMLElement | null;
}) {
  const [tab, setTab] = useState('Fichas'); const [selected, setSelected] = useState(initialCharacter ?? ''); const [query, setQuery] = useState('');
  const [revoke, setRevoke] = useState<string | null>(null); const focus = useRef<HTMLButtonElement | null>(null);
  const [tutorial, setTutorial] = useState(false);
  function open(section: string) { setTab(section); setSelected(''); window.scrollTo({ top: 0 }); }
  const character = mesa.characters.find(c => c.id === selected);
  const definitions = mesa.assets?.definitions ?? [];
  const activeScope = mesa.assets?.private?.scopes?.find(scope => scope.end == null);
  const currentDefinitions = activeScope ? definitions.filter(d => activeScope.pins.some(p => p.id === d.id && p.version === d.version))
    : [...new Map(definitions.map(d => [d.id, d])).values()];
  return <>
    <div className="intro campaign"><p className="eyebrow">{mesa.isGameMaster ? 'VISÃO DO MESTRE' : 'VISÃO DO JOGADOR'}</p><h1>{mesa.name}</h1></div>
    <CampaignNav mesa={mesa} tab={tab} rail={rail} open={open} startTutorial={() => setTutorial(true)} />
    <TutorialInvite start={() => setTutorial(true)} />
    {tutorial && <Tutorial gameMaster={mesa.isGameMaster} open={open} close={() => setTutorial(false)} />}
    {mesa.table?.paused && <p className="table-status">Mesa pausada · reações e planos conservados.</p>}
    <PersistentReaction mesa={mesa} busy={busy} command={command} inline={['Mesa', 'Arena', 'Combate'].includes(tab)} />
    {(tab === 'Fichas' && !selected || tab === 'Registros' || tab === 'Ajuda') && <label className="search">{tab === 'Fichas' ? 'Buscar ficha' : 'Buscar por título'}<input type="search" value={query} onChange={e => setQuery(e.target.value)} /></label>}
    {tab === 'Fichas' && <>
      {!selected ? <div className="cards gallery">{mesa.characters.filter(c => c.name.toLowerCase().includes(query.toLowerCase())).map(c => <button key={c.id} className="panel character-card" onClick={() => setSelected(c.id)}><span className="monogram" data-letter={c.name.trim().charAt(0).toUpperCase()} aria-hidden="true" /><h2>{c.name}</h2><p>{c.canControl ? 'Disponível para controle' : 'Leitura'}</p></button>)}
        {mesa.characters.length === 0 && <p>Nenhuma ficha disponível nesta campanha.</p>}</div> : character ? <section className="panel">
          <button className="back" onClick={() => setSelected('')}>Voltar às fichas</button><h2 className="character-name">{character.name}</h2><p className="multiline">{character.publicNotes}</p>
          {character.shortcutId && <button onClick={() => setSelected(character.shortcutId!)}>Abrir ficha vinculada</button>}
          {character.canControl && <DeferredPanel key={character.id} label="ficha"><SheetEditor key={character.id} mesa={mesa} character={character} busy={busy} command={command} /></DeferredPanel>}
          {character.canControl && character.sheet && <DeferredPanel key={`power:${character.id}`} label="índice de poder"><CharacterPowerPanel mesa={mesa} character={character} busy={busy} command={command} /></DeferredPanel>}
          {character.canControl && <form key={`${character.id}:${mesa.isGameMaster ? mesa.revision : character.revision}`} onSubmit={e => {
            const data = form(e); const input: Command = { action: 1, targetId: character.id, playerNotes: val(data, 'playerNotes') };
            if (mesa.isGameMaster) Object.assign(input, { name: val(data, 'name'), publicNotes: val(data, 'publicNotes'), gmNotes: val(data, 'gmNotes'), shortcutId: val(data, 'shortcutId') || undefined, clearShortcut: !val(data, 'shortcutId'), campaignVisible: data.has('visible') });
            void command(input, mesa.isGameMaster ? mesa.revision! : character.revision);
          }}>
            {mesa.isGameMaster && <><label>Nome da ficha<input name="name" defaultValue={character.name} required maxLength={100} /></label><label>Descrição pública<textarea name="publicNotes" defaultValue={character.publicNotes} maxLength={10000} /></label><label>Notas do mestre<textarea name="gmNotes" defaultValue={character.gmNotes ?? ''} maxLength={10000} /></label>
              <label>Atalho para outra ficha<select name="shortcutId" defaultValue={character.shortcutId ?? ''}><option value="">Sem atalho</option>{mesa.characters.filter(c => c.id !== character.id).map(c => <option value={c.id} key={c.id}>{c.name}</option>)}</select></label><label className="checkbox"><input name="visible" type="checkbox" defaultChecked={character.campaignVisible ?? false} />Leitura para toda a campanha</label></>}
            <label>Notas do controlador<textarea name="playerNotes" defaultValue={character.playerNotes ?? ''} maxLength={10000} /></label><button className="primary" disabled={busy}>Salvar ficha</button>
          </form>}
          {mesa.isGameMaster && <form onSubmit={e => { const data = form(e); void command({ action: Number(val(data, 'permission')), targetId: character.id, userId: val(data, 'userId') }); }}>
            <h3>Permissões desta ficha</h3><label>Jogador<select name="userId" required><option value="">Selecione</option>{mesa.members.filter(m => m.role === 0).map(m => <option key={m.userId} value={m.userId}>{m.displayName}</option>)}</select></label>
            <label>Acesso<select name="permission"><option value="2">Atribuir controle</option><option value="3">Permitir leitura</option><option value="4">Revogar acesso individual</option></select></label><button disabled={busy}>Aplicar acesso</button></form>}
        </section> : <p role="status">Não encontramos este recurso.</p>}
      {mesa.isGameMaster && !selected && <details className="panel"><summary>Nova ficha independente</summary><form onSubmit={e => { const data = form(e); void command({ action: 0, name: val(data, 'name'), publicNotes: val(data, 'publicNotes'), gmNotes: val(data, 'gmNotes'), campaignVisible: data.has('visible') }); }}>
        <label>Nome da nova ficha<input name="name" required maxLength={100} /></label><label>Descrição pública<textarea name="publicNotes" maxLength={10000} /></label><label>Notas reservadas do mestre<textarea name="gmNotes" maxLength={10000} /></label><label className="checkbox"><input type="checkbox" name="visible" />Leitura para toda a campanha</label><p className="muted">Fichas são independentes. Abrir outra ficha não transfere ou restaura recursos.</p><button disabled={busy}>Criar ficha</button>
      </form></details>}
    </>}
    {(tab === 'Registros' || tab === 'Ajuda') && <div className="cards">{mesa.entries.filter(e => (tab === 'Ajuda' ? e.surface === 4 : e.surface !== 4) && e.title.toLowerCase().includes(query.toLowerCase())).map(e => <article className="panel" key={e.id}><p className="eyebrow">{surfaces[e.surface]}</p><h2>{e.title}</h2><p className="multiline">{e.body}</p></article>)}<p className="muted">Apenas informações disponíveis para você aparecem aqui.</p></div>}
    {tab === 'Tempo e descanso' && mesa.isGameMaster && <RestPanel mesa={mesa} busy={busy} command={command} />}
    {tab === 'Inventário e catálogos' && <DeferredPanel label="inventário e catálogos"><AssetPanel mesa={mesa} busy={busy} command={command} /></DeferredPanel>}
    {tab === 'Cibernética' && <DeferredPanel label="cibernética"><CyberneticsPanel mesa={mesa} busy={busy} command={command} /></DeferredPanel>}
    {tab === 'Rituais' && <DeferredPanel label="rituais"><RitualsPanel mesa={mesa} busy={busy} command={command} /></DeferredPanel>}
    {tab === 'Economia' && <DeferredPanel label="economia"><EconomyPanel mesa={mesa} busy={busy} command={command} /></DeferredPanel>}
    {tab === 'Arena' && <ArenaPanel mesa={mesa} busy={busy} command={command} />}
    {tab === 'Mesa' && <TablePanel mesa={mesa} busy={busy} command={command} navigate={(section, character) => { setTab(section); setSelected(character ?? ''); }} />}
    {tab === 'Combate' && <CombatPanel mesa={mesa} busy={busy} command={command} />}
    {tab === 'Gerador de NPCs' && mesa.isGameMaster && mesa.revision !== null && <DeferredPanel label="gerador de NPCs"><GenerationPanel masteries={mesa.masteryCatalog} cyberModels={mesa.cybernetics?.catalog?.models ?? []} markets={mesa.economy?.full?.markets ?? []} key={mesa.id} campaign={mesa.id} revision={mesa.revision} models={mesa.assets?.models} definitions={currentDefinitions} relics={mesa.assets?.relics} archive={mesa.assets?.private} characters={mesa.characters} talents={mesa.talentCatalog} authorizations={mesa.talentExecutorAuthorizations} /></DeferredPanel>}
    {tab === 'Administração' && mesa.isGameMaster && <>
      <DeferredPanel label="catálogo de fichas"><SheetCatalogEditor mesa={mesa} busy={busy} command={command} /></DeferredPanel>
      <section className="panel"><h2>Campanha</h2><form onSubmit={e => { const data = form(e); void command({ action: 11, name: val(data, 'name') }); }}><label>Nome da campanha<input name="name" defaultValue={mesa.name} required maxLength={100} /></label><button disabled={busy}>Renomear campanha</button></form></section>
      <section className="panel"><h2>Convites e participantes</h2><form onSubmit={e => { const data = form(e); void command({ action: 9, email: val(data, 'email') }); }}><label>E-mail da conta convidada<input type="email" name="email" required maxLength={254} /></label><button disabled={busy}>Gerar convite</button></form>
        {inviteLink && <label>Link privado do convite<textarea readOnly value={inviteLink} onFocus={e => e.target.select()} /><span className="muted">Compartilhe com a pessoa convidada. Válido por 48 horas, uma utilização.</span></label>}
        <ul>{mesa.members.map(m => <li key={m.userId}>{m.displayName} · {m.role === 1 ? 'Mestre' : 'Jogador'}{m.role === 0 && <button disabled={busy} onClick={e => { focus.current = e.currentTarget; setRevoke(m.userId); }}>Revogar participação</button>}</li>)}</ul>
        {mesa.invites.filter(i => !i.used).map(i => <p key={i.id}>{i.email} <button disabled={busy} onClick={() => void command({ action: 12, targetId: i.id })}>Revogar convite</button></p>)}
      </section>
      <section className="panel"><h2>Conhecimento e registros</h2><form onSubmit={e => { const data = form(e); void command({ action: 6, name: val(data, 'name'), body: val(data, 'body'), surface: Number(val(data, 'surface')), campaignVisible: data.has('visible') }); }}>
        <label>Título<input name="name" required maxLength={100} /></label><label>Conteúdo<textarea name="body" required maxLength={10000} /></label><label>Tipo<select name="surface">{surfaces.map((s, i) => <option value={i} key={s}>{s}</option>)}</select></label><label className="checkbox"><input name="visible" type="checkbox" />Disponível para toda a campanha</label><button disabled={busy}>Criar registro</button></form>
        <form onSubmit={e => { const data = form(e); void command({ action: Number(val(data, 'knowledgeAction')), targetId: val(data, 'entry'), userId: val(data, 'user') }); }}>
          <label>Registro<select name="entry" required>{mesa.entries.map(e => <option key={e.id} value={e.id}>{e.title}</option>)}</select></label><label>Participante<select name="user" required>{mesa.members.filter(m => m.role === 0).map(m => <option key={m.userId} value={m.userId}>{m.displayName}</option>)}</select></label><label>Conhecimento<select name="knowledgeAction"><option value="7">Compartilhar</option><option value="8">Revogar</option></select></label><button disabled={busy}>Aplicar conhecimento</button>
        </form>
        {mesa.entries.map(entry => <details key={entry.id}><summary>Editar: {entry.title}</summary><form key={`${entry.id}:${mesa.revision}`} onSubmit={e => {
          const data = form(e); void command({ action: 13, targetId: entry.id, name: val(data, 'name'), body: val(data, 'body'), campaignVisible: data.has('visible') });
        }}><label>Título do registro<input name="name" defaultValue={entry.title} required maxLength={100} /></label><label>Texto do registro<textarea name="body" defaultValue={entry.body} required maxLength={10000} /></label><label className="checkbox"><input type="checkbox" name="visible" defaultChecked={entry.campaignVisible ?? false} />Disponível para toda a campanha</label><button disabled={busy}>Salvar registro</button></form></details>)}
        </section>
    </>}
    <RestResults mesa={mesa} busy={busy} />
    {mesa.notifications.length > 0 && <details className="help"><summary>Suas notificações</summary><ul>{mesa.notifications.map(n => <li key={n.id}>{n.message}</li>)}</ul></details>}
    {revoke && <Confirmation title="Revogar participação?" confirmLabel="Confirmar revogação" pending={busy} returnFocusTo={focus} onClose={() => setRevoke(null)} onConfirm={() => {
      void command({ action: 5, userId: revoke }).then(ok => { if (ok) setRevoke(null); });
    }}><p>O participante perderá o acesso à campanha, inclusive nas conexões abertas.</p></Confirmation>}
  </>;
}
