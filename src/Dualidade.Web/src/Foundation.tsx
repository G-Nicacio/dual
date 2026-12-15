import { useEffect, useRef, useState } from 'react';
import { csrf } from './api';
import { Confirmation, Help } from './components';
import './styles.css';

type State = { revision: number; time: { seconds: number }; lastRoll: { sides: number; value: number } | null };
type Command = { commandId: string; expectedRevision: number; ruleVersion: string; sides: number };
const messages: Record<string, string> = {
  stale_revision: 'A sala mudou. Atualize os dados e confirme novamente.',
  idempotency_conflict: 'Esta confirmação já foi usada com outros parâmetros. Atualize a sala.',
  service_unavailable: 'O servidor está indisponível. Tente novamente em instantes.',
};
async function request(path: string, init?: RequestInit): Promise<State> {
  if (init) init = { ...init, headers: { ...init.headers, 'X-CSRF-TOKEN': await csrf() } };
  const response = await fetch(path, init).catch(() => {
    throw new Error('Não foi possível conectar à sala. Verifique a conexão e tente novamente.');
  });
  if (!response.ok) {
    const body = await response.json().catch(() => ({ error: 'service_unavailable' })) as { error: string };
    throw new Error(messages[body.error] ?? 'Não foi possível concluir. Verifique a conexão e tente novamente.');
  }
  return response.json() as Promise<State>;
}
export function FoundationApp() {
  const [state, setState] = useState<State | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [pending, setPending] = useState(false);
  const [command, setCommand] = useState<Command | null>(null);
  const [section, setSection] = useState('Início');
  const [light, setLight] = useState(false);
  const prepareButton = useRef<HTMLButtonElement>(null);
  async function load() {
    setLoading(true); setError('');
    try { setState(await request('/api/foundation')); }
    catch (e) { setError(e instanceof Error ? e.message : 'Falha ao carregar.'); }
    finally { setLoading(false); }
  }
  useEffect(() => { void load(); }, []);
  async function confirm() {
    if (!command || pending) return;
    setPending(true); setError('');
    try {
      setState(await request('/api/foundation/commands', {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(command),
      }));
      setCommand(null);
    } catch (e) {
      // Mantém a mesma chave após falha de rede: repetir não gera nova rolagem.
      setError(e instanceof Error ? e.message : 'Falha ao confirmar.');
    } finally { setPending(false); }
  }
  return <div className={light ? 'app light' : 'app'}>
    <a className="skip" href="#main">Pular para o conteúdo</a>
    <header><a className="brand" href="#main"><span className="sigil" aria-hidden="true">◐</span> DUALIDADE<span className="studio">STUDIOS / MESA DIGITAL</span></a>
      <button onClick={() => setLight(!light)} aria-pressed={light}>Tema {light ? 'escuro' : 'claro'}</button>
    </header>
    <div className="layout"><aside>
      <p className="eyebrow">SEU ESPAÇO</p>
      <nav aria-label="Navegação principal">{['Início', 'Sala de diagnóstico'].map(item =>
        <button key={item} aria-current={section === item ? 'page' : undefined} onClick={() => setSection(item)}>{item}</button>)}</nav>
      <div className="phase"><span className="dot" /> Fundação · Fase 00<p>Ambiente local de desenvolvimento</p></div>
    </aside>
    <main id="main" tabIndex={-1}>
      <div className="intro"><p className="eyebrow">A MESA COMEÇA AQUI</p><h1>{section === 'Início' ? 'Toda história precisa de uma base.' : 'Sala de diagnóstico'}</h1>
        <p>O primeiro passo da sua próxima aventura. Por enquanto, um espaço de teste para preparar a mesa.</p></div>
      <section className="panel" aria-labelledby="room-title">
        <div className="panel-heading"><div><p className="eyebrow">ESPAÇO FICTÍCIO</p><h2 id="room-title">Uma pequena prova de sorte</h2></div><span className="badge">DIAGNÓSTICO</span></div>
        <p>Uma rolagem de d20 para verificar a conexão com a mesa.</p>
        <Help topic="diagnostic" />
        {loading ? <p role="status">Conectando à sala…</p> : state && <>
          <div className="result" aria-live="polite"><span className="die" aria-hidden="true">◇</span>
            <div>{state.lastRoll ? <><span className="roll">{state.lastRoll.value}</span><p>Última rolagem · d{state.lastRoll.sides}</p></> : <><h3>A sorte ainda está em silêncio.</h3><p>Nenhuma rolagem registrada nesta sala.</p></>}</div>
          </div>
          <div className="actions"><button ref={prepareButton} className="primary" disabled={pending || command !== null} onClick={() => {
            setError(''); setCommand({ commandId: crypto.randomUUID(), expectedRevision: state.revision, ruleVersion: 'foundation-1', sides: 20 });
          }}>Preparar rolagem</button><button disabled={pending || command !== null} onClick={() => void load()}>Atualizar sala</button></div>
          <p className="muted">Revisão da sala: {state.revision}</p>
        </>}
        {error && !command && <div role="alert" className="error"><p>{error}</p><button onClick={() => void load()}>Tentar novamente</button></div>}
      </section>
      <footer>Feito para histórias que ainda não foram contadas.<span>Dualidade Studios</span></footer>
    </main></div>
    {command && <Confirmation returnFocusTo={prepareButton} title="Tudo pronto para rolar?" pending={pending} onClose={() => { setCommand(null); setError(''); }} onConfirm={() => void confirm()}>
      <p>Confirmar uma rolagem de d20 nesta sala fictícia? Nenhum recurso de personagem será consumido.</p>
      {error && <p role="alert" className="error">{error}</p>}
    </Confirmation>}
  </div>;
}
