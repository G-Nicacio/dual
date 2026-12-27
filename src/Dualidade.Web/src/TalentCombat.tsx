import { aimNames, followNames, heavyNames, type CombatAttack, type CombatView } from './combat';

const bonusNames: Record<number, string> = { 6: 'Postura', 7: 'Dash', 8: 'Desengajar' };

export function HeavyChoice({ options }: { options?: number[] | null }) {
  return options ? <label>Golpe Pesado (arma de duas mãos)<select name="heavy">{[0, ...options].map(value => <option key={value} value={value}>{heavyNames[value]}</option>)}</select></label> : null;
}
// Só aparece depois de um ataque comum que abriu a chance de atacar de novo.
export function FollowChoice({ options, attacks }: { options?: CombatView['followOptions']; attacks?: CombatAttack[] }) {
  return options ? <label>Ataque adicional<select name="follow"><option value="0">Não, é um ataque comum</option>{options.map(o => <option key={o.kind} value={o.kind}>{followNames[o.kind]}: {o.attackIds.map(id => attacks?.find(a => a.id === id)?.name ?? id).join(' ou ')}</option>)}</select></label> : null;
}
export const followOf = (d: FormData) => Number(d.get('follow') ?? 0) > 0 ? { follow: Number(d.get('follow')) } : {};
export const heavyOf = (d: FormData) => Number(d.get('heavy') ?? 0) > 0 ? { heavy: Number(d.get('heavy')) } : {};

export function TalentActions({ e, actor, disabled, review }: { e: CombatView; actor: string; disabled: boolean; review: (change: Record<string, unknown>) => void }) {
  if (!e.aimOptions && !e.bonusActions) return null;
  return <div className="actions" role="group" aria-label="Talentos de combate">
    {e.aimOptions?.map(payment => <button key={`aim:${payment}`} type="button" disabled={disabled} onClick={() => review({ action: 47, actorId: actor, ...(payment ? { aimPayment: payment } : {}) })}>{aimNames[payment]}</button>)}
    {e.bonusActions?.map(action => <button key={`bonus:${action}`} type="button" disabled={disabled} onClick={() => review({ action, actorId: actor, asBonus: true })}>{bonusNames[action]} (ação bônus)</button>)}
  </div>;
}
