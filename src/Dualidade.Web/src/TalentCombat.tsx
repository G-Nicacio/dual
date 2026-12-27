import { type ReactNode, useState } from 'react';
import { aimNames, extra, followNames, heavyNames, talentManeuverNames, type CombatAttack, type CombatView } from './combat';

const bonusNames: Record<number, string> = { 6: 'Postura', 7: 'Dash', 8: 'Desengajar' };

export function HeavyChoice({ options }: { options?: number[] | null }) {
  return options ? <label>Golpe Pesado (arma de duas mãos)<select name="heavy">{[0, ...options].map(value => <option key={value} value={value}>{heavyNames[value]}</option>)}</select></label> : null;
}
// Só aparece depois de um ataque comum que abriu a chance de atacar de novo.
export function FollowChoice({ options, attacks }: { options?: CombatView['followOptions']; attacks?: CombatAttack[] }) {
  return options ? <label>Ataque adicional<select name="follow"><option value="0">Não, é um ataque comum</option>{options.map(o => <option key={o.kind} value={o.kind}>{followNames[o.kind]}: {o.attackIds.map(id => attacks?.find(a => a.id === id)?.name ?? id).join(' ou ')}</option>)}</select></label> : null;
}
// A varredura repete o Golpe Pesado que a abriu, então a escolha do formulário não vale para ela.
export const followOf = (d: FormData, options?: CombatView['followOptions']) => {
  const follow = Number(d.get('follow') ?? 0); const heavy = options?.find(o => o.kind === follow)?.heavy;
  return follow > 0 ? { follow, ...(heavy ? { heavy } : {}) } : {};
};
export const heavyOf = (d: FormData) => Number(d.get('heavy') ?? 0) > 0 ? { heavy: Number(d.get('heavy')) } : {};

export function TalentActions({ e, actor, disabled, review }: { e: CombatView; actor: string; disabled: boolean; review: (change: Record<string, unknown>) => void }) {
  // A Vigilância em ação bônus é escolhida no formulário dela, que pede o ponto e o disparo.
  const quick = e.bonusActions?.filter(code => code in bonusNames) ?? [];
  if (!e.aimOptions && quick.length === 0) return null;
  return <div className="actions" role="group" aria-label="Talentos de combate">
    {e.aimOptions?.map(payment => <button key={`aim:${payment}`} type="button" disabled={disabled} onClick={() => review({ action: 47, actorId: actor, ...(payment ? { aimPayment: payment } : {}) })}>{aimNames[payment]}</button>)}
    {quick.map(action => <button key={`bonus:${action}`} type="button" disabled={disabled} onClick={() => review({ action, actorId: actor, asBonus: true })}>{bonusNames[action]} (ação bônus)</button>)}
  </div>;
}

// O que os talentos somam a uma finta ou a derrubar quem já está agarrado. Só vai no pedido quando combina com a manobra.
export function ManeuverExtras({ extras }: { extras?: number[] | null }) {
  const has = (kind: number) => extras?.includes(kind) ?? false;
  return <>{(has(extra.slip) || has(extra.pierce)) && <label>Se a finta der certo<select name="feint"><option value="0">Bônus de acerto no próximo ataque</option>{has(extra.slip) && <option value="1">Sair sem ataque de oportunidade do alvo</option>}{has(extra.pierce) && <option value="2">Atravessar parte do Bloqueio</option>}</select></label>}
    {has(extra.unanswered) && <label className="checkbox"><input type="checkbox" name="unanswered" />Finta que impede a defesa do próximo ataque (gasta o uso se der certo)</label>}
    {has(extra.projected) && <label className="checkbox"><input type="checkbox" name="projected" />Ao derrubar quem você agarra, arremessar até as coordenadas</label>}</>;
}
export const extrasOf = (d: FormData, maneuver: number) => ({
  ...(maneuver === 5 && Number(d.get('feint') ?? 0) > 0 ? { feint: Number(d.get('feint')) } : {}),
  ...(maneuver === 5 && d.has('unanswered') ? { unanswered: true } : {}), ...(maneuver === 1 && d.has('projected') ? { projected: true } : {})
});

export function TalentManeuvers({ e, actor, disabled, review, name, targets, coordinates, destination }: {
  e: CombatView; actor: string; disabled: boolean; review: (change: Record<string, unknown>) => void; name: (id: string) => string; targets: ReactNode; coordinates: ReactNode; destination: (d: FormData) => unknown;
}) {
  const [selected, setSelected] = useState(0);
  const options = e.maneuverOptions ?? [], chosen = options[selected] ?? options[0], challenging = e.maneuverExtras?.includes(extra.challenge) || Boolean(e.challenge);
  if (!chosen && !challenging) return null;
  // Empurrar sempre pede destino; derrubar só com o arremesso da projeção.
  const place = chosen && (chosen.maneuver === 2 || chosen.maneuver === 1 && e.maneuverExtras?.includes(extra.projected));
  return <fieldset><legend>Manobras de talento</legend>
    {chosen && <form aria-label="Manobra de talento" onSubmit={ev => { ev.preventDefault(); const d = new FormData(ev.currentTarget); const moved = chosen.maneuver === 2 || d.has('projected'); review({ action: 10, actorId: actor, targetId: chosen.target ?? d.get('target'), maneuver: chosen.maneuver, talent: chosen.kind, ...extrasOf(d, chosen.maneuver), ...(moved ? { destination: destination(d) } : {}) }); }}>
      <label>Oportunidade<select value={options.indexOf(chosen)} onChange={ev => setSelected(Number(ev.target.value))}>{options.map((o, i) => <option key={`${o.kind}:${o.target ?? ''}`} value={i}>{talentManeuverNames[o.kind]}{o.target ? `: ${name(o.target)}` : ''}</option>)}</select></label>
      {!chosen.target && <label>Alvo da finta<select name="target">{targets}</select></label>}
      <ManeuverExtras extras={e.maneuverExtras?.filter(k => chosen.maneuver === 5 ? k !== extra.projected : chosen.maneuver === 1 && k === extra.projected)} />
      {place && coordinates}<button disabled={disabled}>Revisar manobra de talento</button></form>}
    {challenging && (e.challenge ? <p>Desafio contra {name(e.challenge)}. <button type="button" disabled={disabled} onClick={() => review({ action: 48, actorId: actor })}>Encerrar Desafio</button></p>
      : <form aria-label="Desafio" onSubmit={ev => { ev.preventDefault(); review({ action: 48, actorId: actor, targetId: new FormData(ev.currentTarget).get('target') }); }}><label>Adversário do Desafio<select name="target">{targets}</select></label><button disabled={disabled}>Revisar Desafio (ação bônus)</button></form>)}
  </fieldset>;
}
