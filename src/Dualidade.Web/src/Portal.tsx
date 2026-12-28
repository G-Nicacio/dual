import { lazy, useEffect, useRef, useState, type FormEvent } from 'react';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { api, ApiError } from './api';
import { DeferredPanel } from './DeferredPanel';
import type { User, Mesa, Command } from './mesa';
import { Brand, Sigil, useTheme } from './Brand';
import { ProjectionInbox, type ProjectionPacket } from './projection-stream';
const FoundationApp = lazy(() => import('./Foundation').then(module => ({ default: module.FoundationApp })));
const CampaignPanel = lazy(() => import('./CampaignPanel').then(module => ({ default: module.CampaignPanel })));
type Summary = { id: string; name: string };
const message = (e: unknown) => e instanceof Error ? e.message : 'Não foi possível concluir.';
// Os mesmos intervalos da reconexão automática do SignalR.
const retryDelays = [0, 2000, 10000, 30000];
export function Portal() {
  const route = /^#campaign\/([a-f0-9-]+)(?:\/character\/([a-f0-9-]+))?$/i.exec(location.hash);
  const [user, setUser] = useState<User | null>(null);
  const [booting, setBooting] = useState(true);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [light, toggleTheme] = useTheme();
  const [rail, setRail] = useState<HTMLDivElement | null>(null);
  const [campaigns, setCampaigns] = useState<Summary[]>([]);
  const [selected, setSelected] = useState(route?.[1] ?? '');
  const [mesa, setMesa] = useState<Mesa | null>(null);
  const [diagnostic, setDiagnostic] = useState(location.hash === '#diagnostic');
  const [inviteLink, setInviteLink] = useState('');
  const [epoch, setEpoch] = useState(0);
  const [sync, setSync] = useState('Conectando');
  // Visão desatualizada fica montada, porém oculta e sem controles: formulários em edição sobrevivem à reconexão.
  const [live, setLive] = useState(false);
  const pending = useRef<{ fingerprint: string; id: string; payload: Command & { expectedRevision: number } } | null>(null);
  const creation = useRef<{ name: string; id: string } | null>(null);
  async function list() { setCampaigns(await api<Summary[]>('/api/campaigns')); }
  useEffect(() => {
    let active = true;
    void api<User>('/api/auth/me').then(async result => {
      const available = await api<Summary[]>('/api/campaigns');
      if (active) { setUser(result); setCampaigns(available); }
    }).catch(e => { if (active && !(e instanceof ApiError && e.status === 401)) setError(message(e)); })
      .finally(() => { if (active) setBooting(false); });
    return () => { active = false; };
  }, []);
  useEffect(() => {
    if (!selected || !user) return;
    let active = true;
    const connection = new HubConnectionBuilder().withUrl('/hubs/campaigns').configureLogging(LogLevel.None).withAutomaticReconnect().build();
    const inbox = new ProjectionInbox(selected); let resyncing = false; let resyncAgain = false;
    async function subscribe() {
      if (!active) return; if (resyncing) { resyncAgain = true; return; } resyncing = true; setSync('Ressincronizando');
      try { await connection.invoke('SubscribeStream', selected); }
      catch (e) {
        if (!active) return; setLive(false);
        // Só o servidor dizendo que o acesso acabou apaga a visão; queda de rede no meio do pedido não.
        if (String(e).includes('not_found')) { setMesa(null); setError('Não encontramos este recurso.'); }
        else setError('Não foi possível ressincronizar. Reconecte para continuar.');
      }
      finally { resyncing = false; if (resyncAgain && active) { resyncAgain = false; void subscribe(); } }
    }
    connection.on('SessionProjection', (packet: ProjectionPacket) => {
      if (!active) return; const accepted = inbox.accept(packet);
      if (accepted === 'gap') { setLive(false); setSync('Ressincronizando'); void subscribe(); return; }
      if (accepted === 'ignore') return;
      const view = packet.snapshot; setMesa(view); setLive(true); setSync('Sincronizada'); setError(''); setCampaigns(previous => previous.map(c => c.id === view.id ? { id: c.id, name: view.name } : c));
    });
    connection.on('AccessRevoked', () => { if (active) { setMesa(null); pending.current = null; setSync('Acesso encerrado'); setCampaigns(previous => previous.filter(c => c.id !== selected)); setError('Não encontramos este recurso.'); } });
    connection.onreconnecting(() => { if (active) { setLive(false); setSync('Reconectando'); setError('Reconectando à mesa…'); } });
    connection.onreconnected(() => { void subscribe(); });
    connection.onclose(() => { if (active) { setLive(false); setError('Conexão encerrada. Entre novamente ou reconecte.'); } });
    // A reconexão automática só cobre quem já entrou. A primeira entrada tenta nos mesmos intervalos, com o erro na tela, e para na mesma hora se a sessão acabou.
    let wait: number | undefined;
    async function connect(attempt: number) {
      try { await connection.start(); }
      catch (e) {
        if (!active) return; setLive(false);
        // Sessão encerrada enquanto estava fora: a visão antiga não pode esperar na memória pelo próximo usuário.
        if (/\b401\b/.test(String(e))) { setMesa(null); setUser(null); setSelected(''); setCampaigns([]); setError(''); return; }
        if (attempt >= retryDelays.length) { setSync('Sem conexão'); setError('Não foi possível conectar à mesa. Reconecte para continuar.'); return; }
        setSync('Reconectando'); setError('Não foi possível conectar à mesa. Tentando de novo…');
        wait = window.setTimeout(() => { if (active) void connect(attempt + 1); }, retryDelays[attempt]);
        return;
      }
      if (active) await subscribe();
    }
    void connect(0);
    return () => { active = false; window.clearTimeout(wait); void connection.stop(); };
  }, [selected, user, epoch]);
  async function login(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const form = new FormData(event.currentTarget); setBusy(true); setError('');
    try { setUser(await api<User>('/api/auth/login', { email: form.get('email'), password: form.get('password') })); await list(); }
    catch (e) {
      if (e instanceof ApiError && e.status === 401) { setUser(null); setMesa(null); setSelected(''); setCampaigns([]); }
      setError(message(e));
    } finally { setBusy(false); }
  }
  async function logout() {
    setBusy(true);
    try { await api('/api/auth/logout', {}); setUser(null); setSelected(''); setMesa(null); setCampaigns([]); setInviteLink(''); setError(''); pending.current = null; }
    catch (e) {
      if (e instanceof ApiError && e.status === 401) { setUser(null); setMesa(null); setSelected(''); setCampaigns([]); setInviteLink(''); pending.current = null; }
      setError(message(e));
    } finally { setBusy(false); }
  }
  async function command(input: Command, revision = mesa?.revision ?? 0, campaign = selected) {
    const fingerprint = JSON.stringify([campaign, input]);
    if (pending.current?.fingerprint !== fingerprint) pending.current = { fingerprint, id: crypto.randomUUID(), payload: { ...input, expectedRevision: revision } };
    setBusy(true); setError('');
    try {
      const result = await api<{ createdId?: string; inviteCode?: string }>(`/api/campaigns/${campaign}/commands`, { ...pending.current.payload, commandId: pending.current.id });
      pending.current = null;
      if (result.inviteCode) setInviteLink(`${location.origin}/#join/${campaign}/${result.inviteCode}`);
      return true;
    } catch (e) {
      if (e instanceof ApiError && [400, 401, 403, 404, 409].includes(e.status)) pending.current = null;
      if (e instanceof ApiError && e.status === 401) { setUser(null); setMesa(null); setCampaigns([]); setSelected(''); }
      setError(message(e)); return false;
    } finally { setBusy(false); }
  }
  function select(id: string) { history.replaceState(null, '', `#campaign/${id}`); setSelected(id); setMesa(null); setError(''); setInviteLink(''); pending.current = null; }
  const join = /^#join\/([a-f0-9-]+)\/([A-F0-9]+)$/i.exec(location.hash);
  if (booting) return <div className="app login"><p role="status">Abrindo sua mesa…</p></div>;
  if (!user) return <div className={light ? 'app login light' : 'app login'}><div className="login-art" aria-hidden="true"><Sigil /></div><main className="login-card"><p className="eyebrow">DUALIDADE STUDIOS</p><h1>Sua próxima história começa aqui.</h1>
    <p>Entre com a conta fornecida pelo responsável pela mesa.</p><form onSubmit={e => void login(e)}>
      <label>E-mail<input name="email" type="email" autoComplete="username" required maxLength={254} /></label>
      <label>Senha<input name="password" type="password" autoComplete="current-password" required maxLength={128} /></label>
      <button className="primary" disabled={busy}>{busy ? 'Entrando…' : 'Entrar'}</button></form>{error && <p role="alert" className="error">{error}</p>}</main></div>;
  if (diagnostic) return <><div className="diagnostic-bar"><button onClick={() => setDiagnostic(false)}>Voltar às campanhas</button></div><DeferredPanel label="diagnóstico"><FoundationApp /></DeferredPanel></>;
  return <div className={light ? 'app light' : 'app'}>
    <a className="skip" href="#main">Pular para o conteúdo</a>
    <div className="layout"><aside><header><Brand /></header>
      <nav className="campaigns" data-label="Campanhas" aria-label="Campanhas">{campaigns.map(c => <button key={c.id} aria-current={selected === c.id ? 'page' : undefined} onClick={() => select(c.id)}>{c.name}</button>)}
        {campaigns.length === 0 && <p>Nenhuma campanha disponível.</p>}</nav>
      <details className="new-campaign"><summary>Criar campanha</summary><form onSubmit={event => {
        event.preventDefault(); const form = new FormData(event.currentTarget); setBusy(true);
        const name = String(form.get('name') ?? '');
        if (creation.current?.name !== name) creation.current = { name, id: crypto.randomUUID() };
        void api<{ id: string }>('/api/campaigns', { commandId: creation.current.id, name }).then(async result => { creation.current = null; await list(); select(result.id); }).catch(e => setError(message(e))).finally(() => setBusy(false));
      }}><label>Nome da campanha<input name="name" required maxLength={100} /></label><button disabled={busy}>Criar</button></form></details>
      <div className="rail-sections" ref={setRail} hidden={!mesa || !live} />
      <div className="account">{selected && <p className={sync === 'Sincronizada' ? 'sync on' : 'sync'} aria-label="Sincronização da mesa">{sync}</p>}
        <span className="who">{user.displayName}</span>
        <div className="actions"><button onClick={toggleTheme}>Tema {light ? 'escuro' : 'claro'}</button><button disabled={busy} onClick={() => void logout()}>Sair</button></div>
        <button className="quiet" onClick={() => setDiagnostic(true)}>Diagnóstico local</button></div></aside>
      <main id="main" tabIndex={-1}>
        {join && <section className="panel"><h2>Você recebeu um convite</h2><p>Aceite com a conta para a qual ele foi emitido.</p><button disabled={busy} className="primary" onClick={() => {
          void command({ action: 10, inviteCode: join[2] }, 0, join[1]).then(async ok => { if (ok) { location.hash = ''; await list(); select(join[1]); } });
        }}>Aceitar convite</button></section>}
        {error && <div role="alert" className="error"><p>{error}</p>{selected && <button onClick={() => { setLive(false); setEpoch(n => n + 1); }}>Reconectar</button>}</div>}
        {!selected && <div className="intro welcome"><Sigil /><p className="eyebrow">SEU LUGAR À MESA</p><h1>Histórias compartilhadas.<br />Segredos bem guardados.</h1><p>Escolha uma campanha para continuar ou crie uma nova mesa.</p>
          <h2>Por onde começar</h2><ol className="first-steps"><li><strong>Vai mestrar?</strong> Abra “Criar campanha” no menu e dê um nome a ela.</li><li><strong>Vai jogar?</strong> Abra o link de convite que o mestre enviou e aceite com a sua conta.</li><li><strong>Dentro da campanha</strong>, o tutorial explica cada tela.</li></ol></div>}
        {selected && !mesa && !error && <p role="status">Conectando à campanha…</p>}
        {mesa && !live && <p role="status">Ressincronizando a mesa. O que você estava preenchendo volta em seguida.</p>}
        {mesa && <div hidden={!live}><DeferredPanel key={mesa.id} label="campanha"><CampaignPanel key={mesa.id} mesa={mesa} busy={busy} command={command} inviteLink={inviteLink} rail={rail} initialCharacter={route?.[1] === mesa.id ? route[2] : undefined} /></DeferredPanel></div>}
        <footer>Dualidade Studios · Cada pessoa vê apenas o que lhe foi confiado.</footer>
      </main></div>
  </div>;
}
