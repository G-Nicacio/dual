import type { FormEvent } from 'react';
import type { RacialEffects } from './resources';

export function RacialEnvironment({ state, disabled, register }: { state?: RacialEffects | null; disabled: boolean;
  register: (incidence: number, source: string, focus: HTMLButtonElement | null) => void }) {
  function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault(); const d = new FormData(e.currentTarget);
    register(Number(d.get('incidence')), String(d.get('source')), e.currentTarget.querySelector('button'));
  }
  return <details><summary>Exposição solar e corrosão — mestre</summary>
    <p>O estado no fim da rodada global determina a incidência. Não há média de tempo ao sol; luz artificial, lunar ou divina não conta automaticamente como sol.</p>
    <form key={state?.exposure?.incidence ?? 'unrecorded'} onSubmit={submit}>
      <label>Incidência solar<select name="incidence" defaultValue={state?.exposure?.incidence ?? 0}><option value="0">Sem incidência / sombra</option><option value="1">Sol direto</option><option value="2">Sol sob nuvens</option></select></label>
      <label>Fonte da exposição<input name="source" required maxLength={1000} /></label>
      <button disabled={disabled}>Prévia da exposição solar</button>
    </form>
    <p>Incidência registrada: {state?.exposure ? ['ausente', 'direta', 'sob nuvens'][state.exposure.incidence] : 'não informada'}. {state?.exposure?.source}</p>
    {state?.lastSolarTick && <p>Último tick solar em {state.lastSolarTick.at}s: Energy {state.lastSolarTick.beforeEnergy} → {state.lastSolarTick.afterEnergy}; dano {state.lastSolarTick.damage}.</p>}
    <ul>{state?.corrosions?.map(i => <li key={i.id}>Corrosão {i.id}: base {i.base}, dano {i.tickDamage} por tick; {i.purged ? 'removida' : `${i.remaining} restantes`}, término original {i.expiresAt}s.</li>)}</ul>
    {(state?.corrosionBlockedUntil ?? 0) > 0 && <p>Bloqueio de reentrada de corrosão até {state!.corrosionBlockedUntil}s.</p>}
    {!!state?.pending?.length && <p>Impactos malditos com identidade não arbitrada: {state.pending.length}. O registro não prova imunidade e não aplica fraqueza presumida.</p>}
  </details>;
}
