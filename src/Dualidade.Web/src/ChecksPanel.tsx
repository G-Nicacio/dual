import { useState } from 'react';
import { buildCheck, checkCommand, checkContexts, checkKinds, checkText, skillLabels } from './checks';
import { talentKind } from './combat';
import { hasTalent, type Command, type Mesa } from './mesa';

const attributes = ['Força', 'Velocidade', 'Constituição', 'Precisão', 'Inteligência', 'Vontade'];
const Skills = () => <>{Object.entries(skillLabels).map(([id, label]) => <option key={id} value={id}>{label}</option>)}</>;

// O servidor rola e soma sozinho perícia, talento e implante. A repetição que um talento dá também sai sozinha.
export function ChecksPanel({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const mine = mesa.characters.filter(c => c.canControl && c.sheet), gm = mesa.isGameMaster;
  const [form, setForm] = useState({ kind: 0, character: '', skill: 'perception', attribute: '', context: '', against: '', difficulty: '', opponent: '', opponentSkill: 'perception', secret: false, implants: false }), [error, setError] = useState('');
  const set = (next: Partial<typeof form>) => { setForm(old => ({ ...old, ...next })); setError(''); };
  const actor = mine.find(c => c.id === form.character) ?? mine[0], name = (id: string) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
  if (!actor) return null;
  const others = mesa.characters.filter(c => c.id !== actor.id && (!gm || c.sheet)), opponent = others.find(c => c.id === form.opponent)?.id ?? others[0]?.id ?? '';
  const kinds = checkKinds.map((label, value) => ({ label, value })).filter(k => k.value === 0 || (k.value === 3 ? hasTalent(mesa, actor.id, talentKind.motiveReading) : gm));
  const kind = kinds.some(k => k.value === form.kind) ? form.kind : 0, against = kind === 0 ? form.against : form.against === 'person' ? '' : 'number', rows = [...mesa.checks ?? []].reverse();
  return <section className="panel" aria-label="Testes"><h2>Testes</h2>
    <form aria-label="Rolar teste" onSubmit={ev => {
      ev.preventDefault(); const { change, problem } = buildCheck({ ...form, kind, against, character: actor.id, opponent }, gm);
      if (change) void command({ action: checkCommand, targetId: actor.id, checkChange: change }, gm ? mesa.revision! : actor.revision); else setError(problem);
    }}>
      <label>Quem testa<select value={actor.id} onChange={e => set({ character: e.target.value })}>{mine.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>
      {kinds.length > 1 && <label>Tipo de teste<select value={kind} onChange={e => set({ kind: Number(e.target.value) })}>{kinds.map(k => <option key={k.value} value={k.value}>{k.label}</option>)}</select></label>}
      {kind === 0 && <label>Perícia do teste<select value={form.skill} onChange={e => set({ skill: e.target.value })}><Skills /></select></label>}
      {kind !== 3 && <label>Atributo do teste<select value={form.attribute} onChange={e => set({ attribute: e.target.value })}><option value="">{kind === 0 ? 'O da perícia' : 'Vontade'}</option>{attributes.map((label, i) => <option key={label} value={i}>{label}</option>)}</select></label>}
      {gm && kind === 0 && <label>Contra<select value={form.against} onChange={e => set({ against: e.target.value })}><option value="">Nada, só o total</option><option value="number">Uma dificuldade</option><option value="person">Outra pessoa</option></select></label>}
      {gm && kind !== 3 && against === 'number' && <label>Dificuldade<input inputMode="decimal" value={form.difficulty} onChange={e => set({ difficulty: e.target.value })} /></label>}
      {(kind === 3 || gm && against === 'person') && <label>{kind === 3 ? 'De quem' : 'Oponente'}<select value={opponent} onChange={e => set({ opponent: e.target.value })}>{others.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select></label>}
      {gm && kind === 0 && against === 'person' && <label>Perícia do oponente<select value={form.opponentSkill} onChange={e => set({ opponentSkill: e.target.value })}><Skills /></select></label>}
      {gm && kind !== 3 && <label>Situação que um talento reconhece<select value={form.context} onChange={e => set({ context: e.target.value })}><option value="">Nenhuma em especial</option>{checkContexts.map((label, i) => <option key={label} value={i}>{label}</option>)}</select></label>}
      {gm && kind === 0 && mesa.cybernetics?.bodies.some(b => b.characterId === actor.id) && <label className="checkbox"><input type="checkbox" checked={form.implants} onChange={e => set({ implants: e.target.checked })} />A situação é a que o implante descreve</label>}
      {gm && kind !== 3 && <label className="checkbox"><input type="checkbox" checked={form.secret} onChange={e => set({ secret: e.target.checked })} />Teste secreto, só o mestre vê</label>}
      <button disabled={busy || mesa.table?.paused && !gm}>{kind === 3 ? 'Ler motivações' : 'Rolar teste'}</button>
    </form>
    {error && <p role="alert" className="error">{error}</p>}
    {rows.length > 0 ? <ol aria-label="Últimos testes">{rows.map(row => <li key={row.id}>{checkText(row, name)}</li>)}</ol> : <p className="muted">Nenhum teste ainda.</p>}
  </section>;
}
