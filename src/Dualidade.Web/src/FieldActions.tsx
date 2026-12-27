import type { ReactNode } from 'react';
import { fieldAct, talentKind, type CombatProfile, type CombatView } from './combat';
import { hasTalent, type Mesa } from './mesa';

type Review = (change: Record<string, unknown>) => void;
const text = (d: FormData, key: string) => String(d.get(key) ?? '');

// Área, Vigilância, análise, esconder-se e golpe em objeto. O que não aparece aqui o personagem não tem como fazer.
export function FieldActions({ mesa, e, acting, disabled, review, targets, coordinates, destination }: {
  mesa: Mesa; e: CombatView; acting: CombatProfile; disabled: boolean; review: Review; targets: ReactNode; coordinates: ReactNode; destination: (d: FormData) => unknown;
}) {
  const actor = acting.characterId, items = (mesa.assets?.items ?? []).filter(i => i.ownerCharacterId === actor && !i.destroyed);
  const blast = (id?: string | null) => { const item = items.find(i => i.id === id); return mesa.assets?.models.find(m => m.id === item?.modelId && m.version === item.modelVersion)?.mechanics?.blast; };
  const weapons = new Set(acting.attacks.map(a => a.weaponId)), areas = [...acting.attacks.filter(a => blast(a.weaponId)).map(a => ({ key: `attack:${a.id}`, name: a.name, radius: blast(a.weaponId)!.radius })),
    ...items.filter(i => i.quantity > 0 && !weapons.has(i.id) && blast(i.id)).map(i => ({ key: `item:${i.id}`, name: `${i.name} (${i.quantity})`, radius: blast(i.id)!.radius }))];
  const ranged = acting.attacks.filter(a => !a.strahl && a.cost === 0 && a.melee === false), spatial = mesa.arena?.encounterId === e.id;
  const objects = spatial ? (mesa.arena?.entities ?? []).filter(o => o.active && (o.integrity ?? 0) > 0 && o.properties?.some(p => p.startsWith('material:'))) : [], hidden = e.participants.find(p => p.characterId === actor)?.conditions?.some(c => c.definitionId === 'hidden');
  const submit = (build: (d: FormData) => Record<string, unknown>) => (ev: React.FormEvent<HTMLFormElement>) => { ev.preventDefault(); review({ actorId: actor, ...build(new FormData(ev.currentTarget)) }); };
  return <>
    {areas.length > 0 && <details><summary>Ataque em área</summary><form aria-label="Ataque em área" onSubmit={submit(d => { const [kind, ...id] = text(d, 'source').split(':'); return { action: fieldAct.blast, [kind === 'item' ? 'itemId' : 'attackId']: id.join(':'), destination: destination(d) }; })}>
      <label>O que usar<select name="source">{areas.map(a => <option key={a.key} value={a.key}>{a.name}, raio de {a.radius} m</option>)}</select></label><p>Ação principal. Pega todos dentro do raio, inclusive aliados, e cada um faz o próprio teste.</p>{coordinates}<button disabled={disabled}>Revisar ataque em área</button></form></details>}
    {hasTalent(mesa, actor, talentKind.vigil) && ranged.length > 0 && <details><summary>Vigilância</summary><form aria-label="Vigilância" onSubmit={submit(d => ({ action: fieldAct.watch, attackId: text(d, 'attack'), destination: destination(d), ...(d.has('bonus') ? { asBonus: true } : {}) }))}>
      <p>Guarda um disparo para quem entrar a até 3 m do ponto, até o seu próximo turno.</p><label>Disparo guardado<select name="attack">{ranged.map(a => <option key={a.id} value={a.id}>{a.name}</option>)}</select></label>{coordinates}
      {e.bonusActions?.includes(fieldAct.watch) && <label className="checkbox"><input type="checkbox" name="bonus" />Usar a ação bônus</label>}<button disabled={disabled}>Revisar Vigilância</button></form></details>}
    <details><summary>Analisar ou se esconder</summary><form aria-label="Análise energética" onSubmit={submit(d => ({ action: fieldAct.analyze, targetId: text(d, 'target'), ...(d.has('free') ? { useTalent: true } : {}) }))}>
      <p>Mede a Energy de alguém que você percebe: a diferença de nível e quanto resta da reserva.</p><label>Quem analisar<select name="target">{targets}</select></label>
      {hasTalent(mesa, actor, talentKind.freeAnalysis) && <label className="checkbox"><input type="checkbox" name="free" />Sem gastar ação, usando o talento</label>}<button disabled={disabled}>Revisar análise</button></form>
      {hidden ? <p>Você está escondido. Atacar revela sua posição.</p> : <p>Esconder-se gasta a ação principal e pede cobertura contra quem está vendo. <button type="button" disabled={disabled} onClick={() => review({ action: fieldAct.hide, actorId: actor })}>Esconder-se</button></p>}</details>
    {objects.length > 0 && <details><summary>Golpear objeto</summary><form aria-label="Golpear objeto" onSubmit={submit(d => ({ action: fieldAct.strikeObject, objectId: text(d, 'object'), attackId: text(d, 'attack') }))}>
      <label>Objeto<select name="object">{objects.map(o => <option key={o.id} value={o.id}>{o.name} ({o.integrity} de integridade)</option>)}</select></label><label>Golpe no objeto<select name="attack">{acting.attacks.filter(a => !a.strahl).map(a => <option key={a.id} value={a.id}>{a.name}</option>)}</select></label><button disabled={disabled}>Revisar golpe no objeto</button></form></details>}
  </>;
}
// Só quem percebe Energy recebe esta lista; o nome aparece quando a assinatura já foi guardada.
export function SensedList({ sensed, name }: { sensed: CombatView['sensed']; name: (id: string) => string }) {
  return sensed?.length ? <ul aria-label="Presenças sentidas">{sensed.map((s, i) => <li key={i}>{name(s.sensorId)} sente {s.name ?? 'uma presença'} a {s.metres} m, fora da vista.</li>)}</ul> : null;
}
