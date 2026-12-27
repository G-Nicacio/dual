import type { FormEvent } from 'react';
import { hasTalent, type Mesa } from './mesa';
import { talentKind, type CombatView } from './combat';

export type RacialCapability = { actorId: string; definition: { id: string; version: string }; kind: number; name: string; masteryRank: number;
  available: boolean; action: string; energyCost: number | null; status: string; activeId: string | null; expiresAt: number | null; rerollAvailable: boolean; remainingCapacity?: number | null; materializedIds?: string[] | null };
export type RacialArsenal = { capabilities: RacialCapability[]; samples: { id: string; holderId: string; label: string }[];
  structures?: { id: string; name: string }[] | null;
  formation?: { actorId: string; natural: number; total: number; difficulty: number; passed: boolean; arbitration: boolean; suggestedDestination?: { x: number; y: number; z: number } | null } | null;
  tracks: { activeId: string; rangeMetres: number; exactPosition: { x: number; y: number; z: number } | null; direction: { x: number; y: number; z: number } | null; withinRange: boolean }[] };

export function RacialArsenalPanel({ mesa, encounter: e, disabled, review }: { mesa: Mesa; encounter: CombatView; disabled: boolean; review: (change: Record<string, unknown>) => void }) {
  const capabilities = e.racial?.capabilities ?? [];
  const decision = e.racialInterruption;
  const cisza = capabilities.find(c => c.actorId === decision?.actorId && c.kind === 4 && c.rerollAvailable);
  const formation = e.racial?.formation;
  if (!capabilities.length && !decision && !formation) return null;
  const coordinates = <div className="actions">{['x', 'y', 'z'].map(axis => <label key={axis}>Destino {axis.toUpperCase()}<input name={axis} type="number" step="any" defaultValue="0" required /></label>)}</div>;
  function submit(event: FormEvent<HTMLFormElement>, capability: RacialCapability) {
    event.preventDefault(); const data = new FormData(event.currentTarget); const get = (key: string) => String(data.get(key) ?? '');
    const racial: Record<string, unknown> = { definition: capability.definition };
    if (capability.kind === 2 && get('choice')) {
      const choice = JSON.parse(get('choice')) as { techniqueId?: string; relicId?: string };
      if (choice.techniqueId) racial.chosenTechniqueId = choice.techniqueId;
      if (choice.relicId) racial.chosenRelicId = choice.relicId;
    }
    if ([2, 7].includes(capability.kind) && get('bonus') === 'on') racial.bonusActivation = true;
    if (capability.kind === 8 && get('fortress') === 'on') racial.fortress = true;
    if (capability.kind === 3) racial.bloodSampleId = get('sample');
    if ([5, 9].includes(capability.kind)) racial.destination = { x: Number(get('x')), y: Number(get('y')), z: Number(get('z')) };
    if (capability.kind === 7 && get('model')) { const [modelId, modelVersion] = JSON.parse(get('model')) as [string, string]; racial.modelId = modelId; racial.modelVersion = modelVersion; }
    if (capability.kind === 12) racial.entityId = get('entity');
    review({ action: 38, actorId: capability.actorId, racial, ...(capability.kind === 11 && get('redirect') ? { targetId: get('redirect') } : {}) });
  }
  return <section aria-label="Arsenal racial"><h3>Arsenal racial</h3>
    <p>Somente capacidades conhecidas e vinculadas à revisão do encontro. Prévia não sorteia nem concede informação de rastreamento; confirmação revalida recursos, forma e acesso.</p>
    {formation && <fieldset><legend>Resistência à formação de Klatka</legend><p>Teste {formation.natural}; total {formation.total}; CD {formation.difficulty}. {formation.passed ? 'O corpo completo deve ficar fora da estrutura.' : 'O corpo completo deve ficar dentro da estrutura.'}</p>
      {formation.arbitration && <p role="status">Sem posição física confirmada. Aguarda arbitragem do mestre; o resultado do teste está conservado, sem dano ou nova rolagem.</p>}
      <form onSubmit={event => { event.preventDefault(); const data = new FormData(event.currentTarget); review({ action: 3, actorId: formation.actorId, destination: { x: Number(data.get('x')), y: Number(data.get('y')), z: Number(data.get('z')) } }); }}>{coordinates}<button disabled={disabled}>Revisar destino da formação</button></form>
      <button disabled={disabled} onClick={() => review({ action: 3, actorId: formation.actorId })}>Revisar posicionamento da formação</button>
    </fieldset>}
    {decision && <fieldset><legend>Proteção da concentração pendente</legend><p>Seu teste: {decision.natural}; total {decision.total}; CD {decision.difficulty}. Uma rerrolagem por ativação de Mestre, conservando o melhor resultado.</p>
      {cisza && <><button disabled={disabled} onClick={() => review({ action: 39, actorId: decision.actorId, racial: { definition: cisza.definition, reroll: true } })}>Revisar rerrolagem de Cisza</button>
        </>}
      <button disabled={disabled} onClick={() => review({ action: 39, actorId: decision.actorId, racial: { definition: cisza?.definition ?? { id: 'decline-interruption', version: '1' } } })}>Revisar manter resultado</button>
    </fieldset>}
    {capabilities.map(capability => <article key={`${capability.actorId}:${capability.definition.id}:${capability.definition.version}`} aria-label={`Capacidade ${capability.name}`}>
      <h4>{capability.name}</h4><p>{mesa.characters.find(c => c.id === capability.actorId)?.name} · {capability.status}</p>
      <p>{capability.kind <= 1 ? 'Passiva, sem pagamento ou reação adicional.' : `Ação: ${capability.action}. Custo conhecido: ${capability.energyCost ?? 'depende da modalidade'}.`} {capability.expiresAt != null && `Expira em ${capability.expiresAt}s de campanha.`}</p>
      {capability.remainingCapacity != null && <p role="status">Capacidade restante de Fortaleza: {capability.remainingCapacity}.</p>}
      {capability.kind === 0 && <p>O bônus de Instinto é calculado pelo servidor; não altera o orçamento ou os investimentos de perícias.</p>}
      {capability.kind === 1 && <p>Voo usa o movimento normal da arena, exige asas funcionais e acesso vigente. Perder voo não concede imunidade à queda.</p>}
      {capability.kind > 1 && (!capability.activeId || capability.kind === 8) && <form aria-label={`Usar ${capability.name}`} onSubmit={event => submit(event, capability)}>
        {capability.kind === 2 && <label>Escolha de técnica<select name="choice" defaultValue=""><option value="">Sem técnica individual disponível</option>
          {mesa.assets?.techniques.filter(t => t.accessibleBy.includes(capability.actorId)).map(t => <option key={t.id} value={JSON.stringify({ techniqueId: t.id })}>{t.name} · inata</option>)}
          {mesa.assets?.relics.filter(r => r.bearerId === capability.actorId).map(r => <option key={r.id} value={JSON.stringify({ relicId: r.id })}>{r.name} · Relíquia</option>)}
        </select></label>}
        {capability.kind === 2 && capability.masteryRank >= 4 && <label><input type="checkbox" name="bonus" />Usar ação bônus</label>}
        {capability.kind === 2 && <p>A escolha fica registrada. Benefícios individuais da técnica ou Relíquia exigem parâmetros próprios aprovados; não há multiplicação universal de seus números.</p>}
        {capability.kind === 8 && capability.masteryRank >= 5 && !capability.activeId && <label><input type="checkbox" name="fortress" />Fortaleza persistente (ação principal)</label>}
        {capability.kind === 3 && <label>Amostra registrada<select name="sample" required defaultValue=""><option value="" disabled>Selecione</option>{e.racial?.samples.filter(s => s.holderId === capability.actorId).map(s => <option key={s.id} value={s.id}>{s.label}</option>)}</select></label>}
        {[5, 9].includes(capability.kind) && coordinates}
        {capability.kind === 9 && <p>Cubo fechado de 6 × 6 × 6 metros internos. Resistência inicial persistente; primeira manutenção no fim da próxima rodada global completa.</p>}
        {capability.kind === 7 && hasTalent(mesa, capability.actorId, talentKind.quickForge) && <label className="checkbox"><input type="checkbox" name="bonus" />Materializar como ação bônus, usando o talento</label>}
        {capability.kind === 7 && <label>Modelo de arma aprovado<select name="model" required defaultValue=""><option value="" disabled>Selecione</option>{mesa.assets?.models.filter(m => (m.kind === 0 || m.kind === 4) && m.verified).map(m => <option key={`${m.id}:${m.version}`} value={JSON.stringify([m.id, m.version])}>{m.name} · {m.version}</option>)}</select></label>}
        {capability.kind === 11 && capability.masteryRank >= 4 && <label>Redirecionar para<select name="redirect" defaultValue=""><option value="">Emissor original</option>{e.participants.filter(p => p.characterId !== capability.actorId).map(p => <option key={p.characterId} value={p.characterId}>{mesa.characters.find(c => c.id === p.characterId)?.name}</option>)}</select></label>}
        {capability.kind === 12 && <label>Construção ao toque<select name="entity" required defaultValue=""><option value="" disabled>Selecione</option>{e.racial?.structures?.map(en => <option key={en.id} value={en.id}>{en.name}</option>)}</select></label>}
        <button disabled={disabled || !capability.available || !!decision}>Revisar {capability.name}</button>
      </form>}
      {capability.materializedIds?.map(id => <button key={id} disabled={disabled || !!decision} onClick={() => review({ action: 38, actorId: capability.actorId, racial: { definition: capability.definition, end: true, activeId: id } })}>Revisar dissipar {mesa.assets?.items.find(i => i.id === id)?.name ?? "materialização"}</button>)}
      {capability.activeId && <button disabled={disabled || !!decision} onClick={() => review({ action: 38, actorId: capability.actorId, racial: { definition: capability.definition, end: true, activeId: capability.activeId } })}>Revisar encerrar {capability.name}</button>}
      {e.racial?.tracks.filter(t => t.activeId === capability.activeId).map(track => <p key={track.activeId} role="status">{!track.withinRange ? 'Sem indicação dentro do alcance autorizado.' : track.exactPosition ? `Localização autorizada: (${track.exactPosition.x}, ${track.exactPosition.y}, ${track.exactPosition.z}).` : track.direction ? `Direção aproximada: (${track.direction.x}, ${track.direction.y}, ${track.direction.z}).` : 'Indicação coincidente com sua posição.'} Não concede visão, identidade ou permissão de ataque.</p>)}
    </article>)}
  </section>;
}
