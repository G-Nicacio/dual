import { useEffect, useRef, useState } from 'react';
import { showSpot, tutorialSteps } from './tutorial-steps';

const key = 'dualidade-tutorial';
const seen = () => { try { return localStorage.getItem(key) === 'visto'; } catch { return false; } };
const remember = () => { try { localStorage.setItem(key, 'visto'); } catch { /* o convite volta na próxima visita */ } };

export function TutorialInvite({ start }: { start: () => void }) {
  const [hidden, setHidden] = useState(seen);
  if (hidden) return null;
  return <section className="tutorial-invite" aria-label="Convite para o tutorial">
    <p><strong>Primeira vez por aqui?</strong> O tutorial abre cada parte do site com você e explica o que fazer nela.</p>
    <div className="actions"><button className="primary" onClick={() => { remember(); setHidden(true); start(); }}>Começar o tutorial</button>
      <button onClick={() => { remember(); setHidden(true); }}>Agora não</button></div>
  </section>;
}

// Fica por cima da página sem travá-la: dá para usar a tela de verdade enquanto lê o passo.
export function Tutorial({ gameMaster, open, close }: { gameMaster: boolean; open: (tab: string) => void; close: () => void }) {
  const steps = tutorialSteps(gameMaster);
  const [index, setIndex] = useState(0); const [notice, setNotice] = useState('');
  const title = useRef<HTMLHeadingElement>(null); const step = steps[index];
  useEffect(() => { title.current?.focus(); }, [index]);
  function go(next: number) { setNotice(''); setIndex(next); if (steps[next].tab) open(steps[next].tab); }
  return <section className="tutorial" aria-label="Tutorial" onKeyDown={e => { if (e.key === 'Escape') close(); }}>
    <div className="tutorial-top"><span className="muted">Passo {index + 1} de {steps.length}</span><button className="quiet" onClick={close}>Fechar tutorial</button></div>
    <progress value={index + 1} max={steps.length} aria-hidden="true" />
    <h2 ref={title} tabIndex={-1}>{step.title}</h2><p>{step.intro}</p>
    <ul>{step.items.map(item => <li key={item.text}>{item.text}{item.spot && <button className="quiet" aria-label={`Mostrar na tela: ${item.spot}`} onClick={() => void showSpot(item).then(text => setNotice(text ?? ''))}>Mostrar na tela</button>}</li>)}</ul>
    <p role="status" className="tutorial-notice">{notice}</p>
    <div className="actions">{index > 0 && <button onClick={() => go(index - 1)}>Passo anterior</button>}
      {index < steps.length - 1 ? <button className="primary" onClick={() => go(index + 1)}>Próximo passo</button> : <button className="primary" onClick={close}>Concluir tutorial</button>}</div>
  </section>;
}
