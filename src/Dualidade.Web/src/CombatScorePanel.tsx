import type { CombatView } from './combat';
import { amountText, lineText, milestoneText, observed, scoreRows, unattributed } from './combatScore';

// Só o mestre recebe `private`; sem ele não há o que mostrar.
export function CombatScorePanel({ e, name }: { e: CombatView; name: (id: string) => string }) {
  if (!e.private) return null;
  const score = e.private.score;
  return <details className="combat-score"><summary>Registro da luta (só mestre)</summary>
    {!score ? <p>{e.started ? 'Esta luta não tem registro. Isso não significa zero: nada foi contado.' : 'A contagem começa quando a luta iniciar.'}</p>
      : <Recorded e={e} score={score} name={name} />}
  </details>;
}
function Recorded({ e, score, name }: { e: CombatView; score: NonNullable<NonNullable<CombatView['private']>['score']>; name: (id: string) => string }) {
  const partial = score.incomplete === true; const unknown = unattributed(score); const unknownHealing = unattributed(score, 2);
  const deferred = e.participants.filter(p => p.trwanie?.active);
  const cell = (value: number) => observed(value, partial);
  return <>
    <p>Dados brutos do que aconteceu com o HP. Não são pontos, não indicam quem merece crédito e não pagam recompensa.</p>
    {partial && <p role="note"><strong>Registro incompleto.</strong> A luta começou antes da contagem ou o HP mudou sem explicação. Os valores são mínimos, e o que não foi visto aparece como desconhecido.</p>}
    {deferred.length > 0 && <p role="note">Trwanie ativo em {deferred.map(p => name(p.characterId)).join(', ')}. O dano adiado só entra quando for liquidado.</p>}
    {e.regenerationWindow && <p role="note">Há uma regeneração aguardando escolha. O golpe só entra depois dela.</p>}
    <div className="table-review" tabIndex={0} role="region" aria-label="Totais por participante"><table><caption>Totais por participante</caption>
      <thead><tr><th scope="col">Participante</th><th scope="col">Dano causado a outros</th><th scope="col">Excesso</th><th scope="col">Dano recebido</th><th scope="col">Cura feita</th><th scope="col">Cura recebida</th><th scope="col">Prevenção bruta</th><th scope="col">Custo vital</th></tr></thead>
      <tbody>{scoreRows(score, e.participants.map(p => p.characterId)).map(r => <tr key={r.id}><th scope="row">{name(r.id)}</th><td>{cell(r.caused)}</td><td>{cell(r.overkill)}</td><td>{cell(r.received)}</td><td>{cell(r.healed)}</td><td>{cell(r.recovered)}</td><td>{cell(r.prevented)}</td><td>{cell(r.vitalCost)}</td></tr>)}</tbody></table></div>
    {unknown && <p role="note">Dano sem autoria conhecida: {amountText(unknown.amount)} efetivo e {amountText(unknown.overkill)} de excesso. Ele não aparece no dano causado de ninguém.</p>}
    {unknownHealing && <p role="note">Cura sem autoria conhecida: {amountText(unknownHealing.amount)}. Ela não aparece na cura feita de ninguém.</p>}
    <p className="muted">Prevenção bruta é o que cada proteção retirou do golpe, inclusive a parte que passaria do HP restante. Cura feita inclui a própria. Acertos, erros, Energy gasta, abates e assistências não são medidos aqui.</p>
    <h4>Quedas e mortes</h4>
    {score.milestones.length === 0 ? <p>{partial ? 'Nenhuma registrada. Pode ter havido alguma antes da contagem.' : 'Nenhuma.'}</p>
      : <ol aria-label="Quedas e mortes">{score.milestones.map((m, i) => <li key={i}>{milestoneText(m, name)}</li>)}</ol>}
    {score.lines.length > 0 && <details><summary>Todas as linhas registradas</summary><ul aria-label="Linhas registradas">{score.lines.map((l, i) => <li key={i}>{lineText(l, name)}</li>)}</ul></details>}
  </>;
}
