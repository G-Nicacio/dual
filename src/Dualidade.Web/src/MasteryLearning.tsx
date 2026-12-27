import { useState } from 'react';
import { aptitudes, defaultWeights, parseAptitudeWeights } from './aptitude';
import { AptitudeWeights } from './AptitudePanel';
import type { Command, Mesa } from './mesa';

// A aptidão fica só com o mestre. Sem ela não há conta, e o que um combate já pagou espera o registro.
export function MasteryLearning({ mesa, character, groups, names, disabled, command, onLesson }: {
  mesa: Mesa; character: string; groups: string[]; names: string[]; disabled: boolean; command: (input: Command, revision?: number) => Promise<boolean>; onLesson: (change: Record<string, unknown>) => void;
}) {
  const own = (mesa.masteryAptitudes ?? []).filter(a => a.characterId === character), label = (id: string) => names[groups.indexOf(id)] ?? id;
  const waiting = [...new Set((mesa.encounters ?? []).flatMap(e => e.private?.learning ?? []).filter(o => o.characterId === character).map(o => o.masteryId))];
  const options = groups.map((id, i) => <option key={id} value={id}>{names[i]}</option>);
  const missing = groups.filter(id => !own.some(a => a.definition.id === id));
  return <>
    {waiting.length > 0 && <p role="status">Aprendizado de combate esperando a aptidão em: {waiting.map(label).join(', ')}.</p>}
    <form aria-label="Aptidão de aprendizado" onSubmit={ev => {
      ev.preventDefault(); const d = new FormData(ev.currentTarget), aptitude = String(d.get('aptitude'));
      void command({ action: 27, targetId: character, reason: String(d.get('reason')), masteryAptitude: { masteryId: String(d.get('mastery')), aptitude: aptitude === '' ? null : Number(aptitude) } }, mesa.revision!);
    }}><h4>Aptidão de aprendizado</h4>
      {own.length > 0 ? <ul>{own.map(a => <li key={a.definition.id}>{label(a.definition.id)}: {aptitudes[a.aptitude]}</li>)}</ul> : <p>Nenhuma aptidão registrada.</p>}
      <label>Maestria da aptidão<select name="mastery" defaultValue={waiting[0]}>{options}</select></label><label>Aptidão<select name="aptitude" defaultValue="1">{aptitudes.map((name, i) => <option key={name} value={i}>{name}</option>)}<option value="">Apagar o registro</option></select></label>
      <label>Motivo da aptidão<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Registrar aptidão</button></form>
    {missing.length > 0 && <AptitudeBatch key={own.length} missing={missing} label={label} disabled={disabled} save={(batch, reason) => command({ action: 27, targetId: character, reason, masteryAptitude: { masteryId: '', aptitude: null, batch } }, mesa.revision!)} />}
    <form aria-label="Aula de maestria" onSubmit={ev => {
      ev.preventDefault(); const d = new FormData(ev.currentTarget);
      onLesson({ action: 27, masteryId: String(d.get('mastery')), reason: String(d.get('reason')), lesson: { percentagePoints: Number(d.get('points')), formal: d.has('formal') } });
    }}><h4>Aula ou treino</h4><p>Informe só a base. Inteligência, aptidão, rank atual e talentos entram sozinhos.</p>
      <label>Maestria da aula<select name="mastery">{options}</select></label><label>Base em pontos percentuais<input name="points" type="number" min="0.01" max="1000" step="0.01" required /></label>
      <label className="checkbox"><input name="formal" type="checkbox" />Treinamento formal, com quem ensina</label><label>Motivo da aula<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da aula</button></form>
  </>;
}

// Manual, automático ou os dois: o que você escolher fica como escolheu, e o sorteio só completa o que ainda não tem registro.
function AptitudeBatch({ missing, label, disabled, save }: { missing: string[]; label: (id: string) => string; disabled: boolean; save: (batch: Record<string, unknown>, reason: string) => Promise<boolean> }) {
  const [chosen, setChosen] = useState<Record<string, string>>({}), [draw, setDraw] = useState(true), [weights, setWeights] = useState(defaultWeights), [error, setError] = useState('');
  return <details><summary>Registrar as aptidões que faltam ({missing.length})</summary><form aria-label="Aptidões em lote" onSubmit={ev => {
    ev.preventDefault(); const parsed = parseAptitudeWeights({ on: draw, weights }), picked = missing.filter(id => chosen[id]).map(id => ({ masteryId: id, aptitude: Number(chosen[id]) }));
    const problem = parsed.problem || (!draw && picked.length === 0 ? 'Escolha ao menos uma aptidão ou ligue o sorteio.' : ''); setError(problem);
    if (!problem) void save({ chosen: picked, drawRemaining: draw, ...(parsed.weights && { weights: parsed.weights }) }, String(new FormData(ev.currentTarget).get('reason')));
  }}><p>O que já está registrado não muda. O sorteio acontece uma vez só.</p>
    <label className="checkbox"><input type="checkbox" checked={draw} onChange={e => setDraw(e.target.checked)} />Sortear as que eu deixar em branco</label>
    {draw && <AptitudeWeights weights={weights} onChange={setWeights} />}
    <div className="sheet-grid">{missing.map(id => <label key={id}>{label(id)}<select value={chosen[id] ?? ''} onChange={e => setChosen(old => ({ ...old, [id]: e.target.value }))}><option value="">{draw ? 'Sortear' : 'Deixar sem registro'}</option>{aptitudes.map((name, i) => <option key={name} value={i}>{name}</option>)}</select></label>)}</div>
    <label>Motivo do lote<input name="reason" required maxLength={1000} /></label>{error && <p role="alert" className="error">{error}</p>}<button disabled={disabled}>Registrar aptidões</button></form></details>;
}
