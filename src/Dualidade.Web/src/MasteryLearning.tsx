import type { Command, Mesa } from './mesa';

const aptitudes = ['Baixa', 'Convencional', 'Talentosa', 'Prodígio', 'Gênio'];
// A aptidão fica só com o mestre. Sem ela não há conta, e o que um combate já pagou espera o registro.
export function MasteryLearning({ mesa, character, groups, names, disabled, command, onLesson }: {
  mesa: Mesa; character: string; groups: string[]; names: string[]; disabled: boolean; command: (input: Command, revision?: number) => Promise<boolean>; onLesson: (change: Record<string, unknown>) => void;
}) {
  const own = (mesa.masteryAptitudes ?? []).filter(a => a.characterId === character), label = (id: string) => names[groups.indexOf(id)] ?? id;
  const waiting = [...new Set((mesa.encounters ?? []).flatMap(e => e.private?.learning ?? []).filter(o => o.characterId === character).map(o => o.masteryId))];
  const options = groups.map((id, i) => <option key={id} value={id}>{names[i]}</option>);
  return <>
    {waiting.length > 0 && <p role="status">Aprendizado de combate esperando a aptidão em: {waiting.map(label).join(', ')}.</p>}
    <form aria-label="Aptidão de aprendizado" onSubmit={ev => {
      ev.preventDefault(); const d = new FormData(ev.currentTarget), aptitude = String(d.get('aptitude'));
      void command({ action: 27, targetId: character, reason: String(d.get('reason')), masteryAptitude: { masteryId: String(d.get('mastery')), aptitude: aptitude === '' ? null : Number(aptitude) } }, mesa.revision!);
    }}><h4>Aptidão de aprendizado</h4>
      {own.length > 0 ? <ul>{own.map(a => <li key={a.definition.id}>{label(a.definition.id)}: {aptitudes[a.aptitude]}</li>)}</ul> : <p>Nenhuma aptidão registrada.</p>}
      <label>Maestria da aptidão<select name="mastery" defaultValue={waiting[0]}>{options}</select></label><label>Aptidão<select name="aptitude" defaultValue="1">{aptitudes.map((name, i) => <option key={name} value={i}>{name}</option>)}<option value="">Apagar o registro</option></select></label>
      <label>Motivo da aptidão<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Registrar aptidão</button></form>
    <form aria-label="Aula de maestria" onSubmit={ev => {
      ev.preventDefault(); const d = new FormData(ev.currentTarget);
      onLesson({ action: 27, masteryId: String(d.get('mastery')), reason: String(d.get('reason')), lesson: { percentagePoints: Number(d.get('points')), formal: d.has('formal') } });
    }}><h4>Aula ou treino</h4><p>Informe só a base. Inteligência, aptidão, rank atual e talentos entram sozinhos.</p>
      <label>Maestria da aula<select name="mastery">{options}</select></label><label>Base em pontos percentuais<input name="points" type="number" min="0.01" max="1000" step="0.01" required /></label>
      <label className="checkbox"><input name="formal" type="checkbox" />Treinamento formal, com quem ensina</label><label>Motivo da aula<input name="reason" required maxLength={1000} /></label><button disabled={disabled}>Prévia da aula</button></form>
  </>;
}
