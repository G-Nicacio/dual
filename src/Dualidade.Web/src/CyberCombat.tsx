import { useState } from 'react';
import type { Mesa } from './mesa';
import type { CombatView } from './combat';
import { amount, attributes, combatAct, price, seenUnits, Strike, Reaction, type CyberOption } from './cybernetics';

type Review = (change: Record<string, unknown>) => void;
const text = (d: FormData, name: string) => String(d.get(name) ?? '');

// Ativar e encerrar no próprio turno. O reforço de golpe é escolhido junto do ataque; a resposta, na janela de reação.
export function CyberActions({ mesa, e, actor, disabled, review }: { mesa: Mesa; e: CombatView; actor: string; disabled: boolean; review: Review }) {
  const [picked, setPicked] = useState(''), [target, setTarget] = useState('');
  const body = mesa.cybernetics?.bodies.find(b => b.characterId === actor); if (!body) return null;
  const options = body.options.filter(o => o.cost !== Strike && o.cost !== Reaction), active = options.filter(o => o.active), idle = options.filter(o => !o.active);
  const option = idle.find(o => o.id === picked) ?? idle[0], name = (id: string) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
  const others = e.participants.filter(p => p.characterId !== actor), aim = others.find(p => p.characterId === target)?.characterId ?? others[0]?.characterId, units = aim ? seenUnits(mesa.cybernetics, aim) : [];
  const wait = (o: CyberOption) => o.ready ? '' : o.readyRound ? `, volta na rodada ${o.readyRound}` : ', indisponível';
  return <fieldset><legend>Cibernética</legend><p>Carga {amount(body.charge)} de {amount(body.maximumCharge)}{body.mind && ` · ${body.mind.name}: ${amount(body.mind.charge)} de ${amount(body.mind.maximumCharge)}`}</p>
    {active.map(o => <p key={o.id}>{o.name} ligado. <button type="button" disabled={disabled} onClick={() => review({ action: combatAct.end, actorId: actor, cyberId: o.id })}>Revisar encerramento de {o.name}</button></p>)}
    {option && <form aria-label="Ativar cibernética" onSubmit={ev => {
      ev.preventDefault(); const d = new FormData(ev.currentTarget);
      review({ action: combatAct.activate, actorId: actor, cyberId: option.id, ...(d.has('energy') ? { cyberEnergy: true } : {}), ...(option.choices ? { cyberAttribute: Number(d.get('attribute')) } : {}), ...(option.needsUnit ? { cyberUnitId: text(d, 'unit') } : {}), ...(option.needsInner ? { cyberInnerId: text(d, 'inner') } : {}),
        ...(option.reach ? { cyberTargets: d.getAll('targets').map(String) } : option.needsTarget ? { targetId: aim } : {}) });
    }}>
      <label>Capacidade<select value={option.id} onChange={ev => setPicked(ev.target.value)}>{idle.map(o => <option key={o.id} value={o.id}>{o.byMind ? `${body.mind?.name}: ` : ''}{o.name} ({price(o)}{wait(o)})</option>)}</select></label><p>{option.effect}</p>
      {option.choices && <label>Atributo<select name="attribute">{option.choices.map(a => <option key={a} value={a}>{attributes[a]}</option>)}</select></label>}
      {option.reach ? <fieldset><legend>Alvos (até {option.reach})</legend>{others.map(p => <label className="checkbox" key={p.characterId}><input type="checkbox" name="targets" value={p.characterId} />{name(p.characterId)}</label>)}</fieldset>
        : option.needsTarget && <label>Alvo da operação<select value={aim} onChange={ev => setTarget(ev.target.value)}>{others.map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>)}</select></label>}
      {option.needsUnit && (units.length > 0 ? <label>Peça mirada<select name="unit">{units.map(u => <option key={u.id} value={u.id}>{u.name}</option>)}</select></label> : <p className="muted">Escaneie o alvo primeiro: você ainda não sabe que implantes ele tem.</p>)}
      {option.needsInner && <label>Operação repetida<select name="inner">{idle.filter(o => o.needsTarget && !o.needsInner && !o.needsUnit && !!o.byMind === !!option.byMind).map(o => <option key={o.id} value={o.id.slice(o.id.indexOf(':') + 1)}>{o.name}</option>)}</select></label>}
      {body.canPayWithEnergy && !option.byMind && <label className="checkbox"><input type="checkbox" name="energy" />Pagar com Energy ({amount(option.energy)})</label>}
      <button disabled={disabled || !option.ready || option.needsUnit && units.length === 0}>Revisar ativação</button></form>}
  </fieldset>;
}
// Um campo a mais no ataque: só vale para golpe desarmado, e o servidor confere.
export function StrikeChoice({ mesa, actor }: { mesa: Mesa; actor?: string }) {
  const body = mesa.cybernetics?.bodies.find(b => b.characterId === actor), strikes = body?.options.filter(o => o.cost === Strike && o.ready) ?? [];
  if (!body || strikes.length === 0 && !body.canPayWithEnergy) return null;
  return <>{strikes.length > 0 && <label>Reforço no golpe desarmado<select name="cyber"><option value="">Nenhum</option>{strikes.map(o => <option key={o.id} value={o.id}>{o.name} ({amount(o.charge)} de carga)</option>)}</select></label>}
    {body.canPayWithEnergy && <label className="checkbox"><input type="checkbox" name="cyberEnergy" />Pagar a carga do golpe com Energy</label>}</>;
}
export const strikeOf = (d: FormData) => ({ ...(text(d, 'cyber') ? { cyberId: text(d, 'cyber') } : {}), ...(d.has('cyberEnergy') ? { cyberEnergy: true } : {}) });
export function ResponseChoice({ options, energy }: { options?: CyberOption[] | null; energy?: boolean }) {
  if (!options?.length) return null;
  return <><label>Resposta cibernética<select name="cyber"><option value="">Nenhuma</option>{options.map(o => <option key={o.id} value={o.id}>{o.name} ({price(o)})</option>)}</select></label>
    {energy && <label className="checkbox"><input type="checkbox" name="cyberEnergy" />Pagar a resposta com Energy</label>}</>;
}
