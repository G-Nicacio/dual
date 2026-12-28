import { StrikeChoice, strikeOf } from './CyberCombat';
import { FollowChoice, followOf, HeavyChoice, heavyOf } from './TalentCombat';
import { CombatVitals, StrahlAmplification } from './CombatVitals';
import { useRef, useState, type FormEvent, type PointerEvent } from 'react';
import { api } from './api';
import { Confirmation, Help } from './components';
import { CombatPanel } from './CombatPanel';
import { talentKind } from './combat';
import { hasTalent, type Command, type Mesa } from './mesa';
import { modeNames, type ArenaPreview, type Point } from './arena';

// A integridade sai do material e do tamanho do elemento.
const materials = ['tecido', 'vidro', 'madeira', 'pedra', 'ferro', 'aço'];
const form = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); return new FormData(e.currentTarget); };
const value = (d: FormData, key: string) => String(d.get(key) ?? '');
const number = (d: FormData, key: string) => Number(d.get(key));
export function ArenaPanel({ mesa, busy, command }: { mesa: Mesa; busy: boolean; command: (input: Command, revision?: number) => Promise<boolean> }) {
  const arena = mesa.arena; const encounter = arena?.encounterId ? mesa.encounters?.find(e => e.id === arena.encounterId) : mesa.encounters?.find(e => !e.ended);
  const preparationEncounter = mesa.encounters?.find(e => !e.ended);
  const [selected, setSelected] = useState(''); const [requestedMode, setMode] = useState(0);
  const actor = arena?.profiles.find(p => p.characterId === selected) ?? arena?.profiles.find(p => p.characterId === encounter?.activeCharacterId) ?? arena?.profiles[0];
  const mode = actor?.modes.includes(requestedMode) ? requestedMode : actor?.modes[0] ?? 0;
  const token = arena?.tokens.find(t => t.characterId === actor?.characterId);
  const [amplify, setAmplify] = useState(false);
  const [destination, setDestination] = useState<Point>({ x: 0, y: 0, z: 0 });
  const [reason, setReason] = useState(''); const [error, setError] = useState(''); const [loading, setLoading] = useState(false);
  const [region, setRegion] = useState<Point[]>([]); const [regionRevision, setRegionRevision] = useState(-1);
  const [mapDraft, setMapDraft] = useState(''); const [profileDraft, setProfileDraft] = useState('[]');
  const [pending, setPending] = useState<{ input: Command; preview: ArenaPreview; revision: number } | null>(null);
  const focus = useRef<HTMLElement | null>(null); const svg = useRef<SVGSVGElement | null>(null);
  const [zoom, setZoom] = useState(1); const [pan, setPan] = useState({ x: 0, y: 0 });
  const drag = useRef<{ x: number; y: number; panX: number; panY: number; moved: boolean } | null>(null);
  const name = (id: string) => mesa.characters.find(c => c.id === id)?.name ?? 'Participante';
  const own = Boolean(actor && mesa.characters.some(c => c.id === actor.characterId && c.canControl));
  const revision = mesa.isGameMaster ? mesa.revision! : arena?.revision ?? 0;
  const bounds = arena?.bounds; const width = bounds ? bounds.maximum.x - bounds.minimum.x : 1; const height = bounds ? bounds.maximum.y - bounds.minimum.y : 1;
  const viewWidth = width / zoom; const viewHeight = height / zoom;
  const origin = { x: (bounds?.minimum.x ?? 0) + pan.x, y: (bounds?.minimum.y ?? 0) + pan.y };
  async function review(change: Record<string, unknown>) {
    setError(''); setLoading(true); focus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    try {
      const chosen = encounter?.profiles.find(p => p.characterId === actor?.characterId)?.attacks.find(a => a.id === change.attackId);
      const amplification = change.action === 7 ? arena?.trajectory?.strahlAmplified === true : chosen?.strahl != null && amplify && (chosen.strahlAmplificationUses ?? 0) > 0;
      const input: Command = { action: 21, targetId: typeof change.actorId === 'string' ? change.actorId : undefined, arenaChange: { ...change, ...(amplification ? { strahlAmplified: true } : {}), ...(mesa.isGameMaster ? { reason } : {}) } };
      const preview = await api<ArenaPreview>(`/api/campaigns/${mesa.id}/arena-preview`, { ...input, commandId: crypto.randomUUID(), expectedRevision: revision });
      setPending({ input: { ...input, arenaChange: { ...input.arenaChange, ...(preview.plan ? { planFingerprint: preview.plan.fingerprint } : {}) } }, preview, revision });
    } catch (e) { setError(e instanceof Error ? e.message : 'Confira os campos.'); } finally { setLoading(false); }
  }
  const enabledPreview = pending && pending.revision === revision && (mesa.isGameMaster || arena?.profiles.some(p => p.characterId === pending.input.targetId));
  const points = enabledPreview ? pending.preview.plan?.path : arena?.trajectory?.remainingPath;
  function clickMap(e: PointerEvent<SVGSVGElement>) {
    if (drag.current?.moved || !svg.current) return;
    const point = svg.current.createSVGPoint(); point.x = e.clientX; point.y = e.clientY;
    const matrix = svg.current.getScreenCTM(); if (!matrix) return;
    const transformed = point.matrixTransform(matrix.inverse()); setDestination({ x: Math.round(transformed.x * 100) / 100, y: Math.round(transformed.y * 100) / 100, z: destination.z });
  }
  return <section className="panel arena" aria-label="Arena tática"><h2>Arena tática</h2><Help topic="arena" />
    {mesa.isGameMaster && <label>Motivo da alteração na arena<input value={reason} onChange={e => setReason(e.target.value)} maxLength={1000} /></label>}
    {bounds && arena && <><h3>{arena.name}</h3><p>Mapa {arena.mapVersion} · {encounter?.turn ? `Movimento restante: ${encounter.turn.movementRemaining.toFixed(2)} m` : 'Aguardando turno'}</p>
      <div className="actions"><button onClick={() => setZoom(z => Math.min(8, z * 1.25))}>Aproximar mapa</button><button onClick={() => setZoom(z => Math.max(.5, z / 1.25))}>Afastar mapa</button><button onClick={() => { setZoom(1); setPan({ x: 0, y: 0 }); }}>Centralizar mapa</button></div>
      <div className="actions" role="group" aria-label="Deslocar visualização do mapa">
        <button aria-label="Deslocar mapa para esquerda" onClick={() => setPan(p => ({ ...p, x: p.x - viewWidth / 4 }))}>←</button>
        <button aria-label="Deslocar mapa para direita" onClick={() => setPan(p => ({ ...p, x: p.x + viewWidth / 4 }))}>→</button>
        <button aria-label="Deslocar mapa para cima" onClick={() => setPan(p => ({ ...p, y: p.y - viewHeight / 4 }))}>↑</button>
        <button aria-label="Deslocar mapa para baixo" onClick={() => setPan(p => ({ ...p, y: p.y + viewHeight / 4 }))}>↓</button>
      </div>
      <svg ref={svg} className="arena-map" role="img" aria-label="Mapa tático autorizado" viewBox={`${origin.x} ${origin.y} ${viewWidth} ${viewHeight}`} onWheel={e => setZoom(z => Math.max(.5, Math.min(8, z * (e.deltaY < 0 ? 1.1 : .9))))}
        onPointerDown={e => { if (e.target !== e.currentTarget) return; drag.current = { x: e.clientX, y: e.clientY, panX: pan.x, panY: pan.y, moved: false }; e.currentTarget.setPointerCapture(e.pointerId); }}
        onPointerMove={e => { if (!drag.current) return; const rect = e.currentTarget.getBoundingClientRect(); const dx = (e.clientX - drag.current.x) / rect.width * viewWidth; const dy = (e.clientY - drag.current.y) / rect.height * viewHeight; if (Math.abs(dx) + Math.abs(dy) > .1) drag.current.moved = true; if (drag.current.moved) setPan({ x: drag.current.panX - dx, y: drag.current.panY - dy }); }}
        onPointerUp={e => { clickMap(e); drag.current = null; }}>
        <rect x={bounds.minimum.x} y={bounds.minimum.y} width={width} height={height} fill="var(--bg)" stroke="var(--border)" strokeWidth=".04" pointerEvents="none" />
        {regionRevision === arena.revision && region.filter(p => Math.abs(p.z - destination.z) < .01).map((p, i) => <rect key={i} x={p.x - arena.settings!.resolution / 2} y={p.y - arena.settings!.resolution / 2} width={arena.settings!.resolution} height={arena.settings!.resolution} fill="var(--gold)" opacity=".16" pointerEvents="none" />)}
        {arena.entities.filter(e => e.active && e.integrity !== 0).map(e => <g key={e.id} pointerEvents="none"><rect x={e.position.x - e.body.width / 2} y={e.position.y - e.body.depth / 2} width={e.body.width} height={e.body.depth} fill={e.blocksMovement ? 'var(--map-wall)' : e.terrainMultiplier > 1 ? 'var(--map-rough)' : 'var(--map-zone)'} opacity=".7" stroke="var(--accent)" strokeWidth=".04" /><title>{e.name} · altitude {e.position.z}–{e.position.z + e.body.height} m{e.coverBonus ? ` · cobertura +${e.coverBonus}` : ''}</title></g>)}
        {token && <rect x={token.position.x - token.body.width / 2 - (encounter?.profiles.find(p => p.characterId === actor?.characterId)?.attacks[0]?.reachMetres ?? 0)} y={token.position.y - token.body.depth / 2 - (encounter?.profiles.find(p => p.characterId === actor?.characterId)?.attacks[0]?.reachMetres ?? 0)} width={token.body.width + 2 * (encounter?.profiles.find(p => p.characterId === actor?.characterId)?.attacks[0]?.reachMetres ?? 0)} height={token.body.depth + 2 * (encounter?.profiles.find(p => p.characterId === actor?.characterId)?.attacks[0]?.reachMetres ?? 0)} fill="none" stroke="var(--map-reach)" strokeDasharray=".12 .12" strokeWidth=".03" pointerEvents="none" />}
        {points && <polyline points={points.map(p => `${p.x},${p.y}`).join(' ')} fill="none" stroke="var(--accent)" strokeWidth=".1" pointerEvents="none" />}
        {token && <line x1={token.position.x} y1={token.position.y} x2={destination.x} y2={destination.y} stroke="var(--map-chosen)" strokeWidth=".03" strokeDasharray=".15 .1" pointerEvents="none" />}
        {arena.tokens.map(t => <g key={t.characterId} role="button" aria-label={`Selecionar ${name(t.characterId)}`} tabIndex={0} onClick={() => { if (arena.profiles.some(p => p.characterId === t.characterId)) setSelected(t.characterId); }} onKeyDown={e => { if (e.key === 'Enter' && arena.profiles.some(p => p.characterId === t.characterId)) setSelected(t.characterId); }}>
          <rect x={t.position.x - t.body.width / 2} y={t.position.y - t.body.depth / 2} width={t.body.width} height={t.body.depth} rx=".08" fill={t.characterId === actor?.characterId ? 'var(--map-chosen)' : 'var(--map-token)'} stroke="var(--surface)" strokeWidth=".06" />
          <text x={t.position.x} y={t.position.y - t.body.depth / 2 - .15} textAnchor="middle" fontSize=".3" fill="var(--text)">{name(t.characterId)} · Z {t.position.z}</text>
          {t.hp !== null && t.hpMaximum !== null && <rect x={t.position.x - t.body.width / 2} y={t.position.y + t.body.depth / 2 + .08} width={t.body.width * Math.max(0, t.hp / t.hpMaximum)} height=".08" fill="var(--hp)" />}<title>{name(t.characterId)} · altitude {t.position.z} m{t.hp !== null ? ` · HP ${t.hp}/${t.hpMaximum}` : ''}</title>
        </g>)}
        <circle cx={destination.x} cy={destination.y} r=".12" fill="var(--accent)" pointerEvents="none" />
      </svg>
      <p className="muted">Arraste o fundo para deslocar o mapa. Clique no destino ou informe coordenadas. Alturas e volumes são independentes da arte.</p>
      {token && <p>Régua XYZ: {Math.hypot(destination.x - token.position.x, destination.y - token.position.y, destination.z - token.position.z).toFixed(2)} m · destino Z {destination.z} m</p>}
      {own && actor && <fieldset><legend>Planejar deslocamento</legend><label>Ator na arena<select value={actor.characterId} onChange={e => setSelected(e.target.value)}>{arena.profiles.map(p => <option key={p.characterId} value={p.characterId}>{name(p.characterId)}</option>)}</select></label>
        <label>Modo de movimento<select value={mode} onChange={e => { setMode(Number(e.target.value)); setRegion([]); }}>{actor.modes.map(m => <option key={m} value={m}>{modeNames[m]}</option>)}</select></label>
        <div className="sheet-grid">{(['x', 'y', 'z'] as const).map(axis => <label key={axis}>Destino {axis.toUpperCase()}<input type="number" step="any" value={destination[axis]} onChange={e => setDestination(d => ({ ...d, [axis]: Number(e.target.value) }))} /></label>)}</div>
        <div className="actions"><button disabled={busy || loading} onClick={() => void review({ action: 5, actorId: actor.characterId, destination, mode })}>Revisar trajeto</button><button disabled={busy || loading} onClick={() => void review({ action: 5, actorId: actor.characterId, destination, mode, allowPartial: true })}>Revisar aproximação parcial</button>
          <button disabled={busy || loading} onClick={() => { setLoading(true); void api<Point[]>(`/api/campaigns/${mesa.id}/arena-reachable/${actor.characterId}?mode=${mode}`).then(p => { setRegion(p); setRegionRevision(arena.revision); }).catch(e => setError(e.message)).finally(() => setLoading(false)); }}>Mostrar região alcançável</button>
          {actor.modes.includes(0) && <button disabled={busy || loading} onClick={() => void review({ action: 10, actorId: actor.characterId, destination })}>Revisar salto</button>}
          {actor.teleportRange !== null && <button disabled={busy || loading} onClick={() => void review({ action: 9, actorId: actor.characterId, destination })}>Revisar teleporte aprovado</button>}
          {mesa.isGameMaster && <button disabled={busy || loading} onClick={() => void review({ action: 4, actorId: actor.characterId, destination })}>Revisar posicionamento do mestre</button>}</div>
        {hasTalent(mesa, actor.characterId, talentKind.narrowPassage) && <form aria-label="Passagem estreita" onSubmit={e => { const d = form(e); void review({ action: 11, actorId: actor.characterId, targetId: value(d, 'foe'), destination }); }}><label>Adversário a atravessar<select name="foe" required>{arena.tokens.filter(t => t.characterId !== actor.characterId).map(t => <option key={t.characterId} value={t.characterId}>{name(t.characterId)}</option>)}</select></label><button disabled={busy || loading}>Revisar passagem por dentro do espaço dele</button></form>}
        <form onSubmit={e => { const d = form(e); void review({ action: 6, actorId: actor.characterId, targetId: value(d, 'target'), attackId: value(d, 'attack'), mode, allowPartial: d.has('partial'), ...(d.has('perk') ? { usePerk: true } : {}), ...strikeOf(d), ...heavyOf(d), ...followOf(d, encounter?.followOptions) }); }}>
          <StrahlAmplification remaining={encounter?.profiles.find(p => p.characterId === actor.characterId)?.attacks.find(a => a.strahl)?.strahlAmplificationUses} checked={amplify} onChange={setAmplify} disabled={arena.trajectory != null} /><label>Ataque da arena<select name="attack" required>{encounter?.profiles.find(p => p.characterId === actor.characterId)?.attacks.map(a => <option key={a.id} value={a.id}>{a.name}</option>)}</select></label>
          <label>Alvo localizado<select name="target" required>{arena.tokens.filter(t => t.characterId !== actor.characterId).map(t => <option key={t.characterId} value={t.characterId}>{name(t.characterId)}</option>)}</select></label><label className="checkbox"><input type="checkbox" name="partial" />Se não alcançar, revisar somente aproximação parcial</label>{encounter?.perkAttackIds && encounter.turn?.characterId === actor.characterId && <label className="checkbox"><input type="checkbox" name="perk" />Usar o perk declarado da arma</label>}<StrikeChoice mesa={mesa} actor={actor.characterId} />{encounter?.turn?.characterId === actor.characterId && <><HeavyChoice options={encounter.heavyOptions} /><FollowChoice options={encounter.followOptions} attacks={encounter.profiles.find(p => p.characterId === actor.characterId)?.attacks} /></>}<button disabled={busy || loading}>Revisar movimento e ataque</button></form>
        {arena.trajectory?.actorId === actor.characterId && <div className="actions"><button disabled={busy || loading} onClick={() => void review({ action: 7, actorId: actor.characterId })}>Revisar continuação</button><button disabled={busy || loading} onClick={() => void review({ action: 8, actorId: actor.characterId })}>Revisar cancelamento do trajeto</button></div>}
      </fieldset>}
      {(encounter?.reaction || encounter?.divineMaintenance) && <CombatPanel mesa={mesa} busy={busy} command={command} />}
    </>}
    {mesa.isGameMaster && <details><summary>Preparar ou editar arena (mestre)</summary><p>Dimensões, modos e percepção exigem aprovação explícita. Uma revisão de mapa é imutável; obstáculos dinâmicos são alterados na instância.</p>
      <button onClick={() => setMapDraft(JSON.stringify({ id: crypto.randomUUID(), version: '1', name: '', source: '', bounds: { minimum: { x: -10, y: -10, z: 0 }, maximum: { x: 30, y: 20, z: 10 } }, settings: { resolution: .5, tolerance: .00001, maximumNodes: 100000 }, entities: [] }, null, 2))}>Criar rascunho de mapa</button>
      <form onSubmit={e => { e.preventDefault(); try { void review({ action: 0, definition: JSON.parse(mapDraft) as unknown }); } catch { setError('Confira o JSON do mapa.'); } }}><label>Definição do mapa (JSON)<textarea value={mapDraft} onChange={e => setMapDraft(e.target.value)} rows={12} required /></label><button disabled={busy || loading}>Revisar definição do mapa</button></form>
      <button onClick={() => setProfileDraft(JSON.stringify(preparationEncounter?.participants.map(p => ({ characterId: p.characterId, body: { width: 1, depth: 1, height: 2 }, modes: [0], source: '', publicPosition: false })) ?? [], null, 2))}>Rascunhar dimensões dos participantes</button>
      <form onSubmit={e => { const d = form(e); try { const [mapId, mapVersion] = value(d, 'definition').split('|'); void review({ action: 1, mapId, mapVersion, encounterId: preparationEncounter?.id, profiles: JSON.parse(profileDraft) as unknown }); } catch { setError('Confira os perfis de navegação.'); } }}><label>Revisão do mapa<select name="definition" required>{arena?.definitions?.map(d => <option key={`${d.id}:${d.version}`} value={`${d.id}|${d.version}`}>{d.name} · {d.version}</option>)}</select></label><label>Perfis de navegação aprovados (JSON)<textarea rows={12} value={profileDraft} onChange={e => setProfileDraft(e.target.value)} required /></label><button disabled={busy || loading || !preparationEncounter}>Revisar abertura da arena</button></form>
      {arena?.mapId && <><form onSubmit={e => { const d = form(e); void review({ action: 2, entity: { id: value(d, 'id') || crypto.randomUUID(), name: value(d, 'name'), source: reason, position: { x: number(d, 'x'), y: number(d, 'y'), z: number(d, 'z') }, body: { width: number(d, 'width'), depth: number(d, 'depth'), height: number(d, 'height') }, blocksMovement: d.has('solid'), blocksVision: d.has('vision'), blocksEffect: d.has('effect'), terrainMultiplier: number(d, 'terrain'), coverBonus: number(d, 'cover'), public: d.has('public'), active: true, ...(d.has('rupture') || value(d, 'material') ? { properties: [...(d.has('rupture') ? ['mundane'] : []), ...(value(d, 'material') ? [`material:${value(d, 'material')}`] : [])] } : {}), ...(d.has('rupture') ? { integrity: number(d, 'integrity'), rupture: { id: crypto.randomUUID(), ...(value(d, 'itemId') ? { itemId: value(d, 'itemId') } : {}), referenceCost: number(d, 'reference'), difficulty: number(d, 'difficulty'), maximumIntegrity: number(d, 'integrity'), source: reason, reason: value(d, 'arbitration') } } : {}) } }); }}><h3>Obstáculo ou terreno dinâmico</h3><label>ID existente ou vazio para novo<input name="id" /></label><label>Nome do elemento<input name="name" required maxLength={100} /></label>
        <div className="sheet-grid">{['x', 'y', 'z', 'width', 'depth', 'height'].map(key => <label key={key}>{({ x: 'Centro X', y: 'Centro Y', z: 'Base Z', width: 'Largura', depth: 'Profundidade', height: 'Altura' } as Record<string, string>)[key]}<input name={key} type="number" step="any" defaultValue={['x', 'y', 'z'].includes(key) ? 0 : 1} required /></label>)}</div>
        <label>Multiplicador do terreno<input name="terrain" type="number" min="1" step="any" defaultValue="1" required /></label><label>Cobertura<select name="cover"><option value="0">Nenhuma</option><option value="2">Parcial +2</option><option value="5">Forte +5</option></select></label>
        <label>Material, para poder ser golpeado<select name="material"><option value="">Não pode ser golpeado</option>{materials.map(m => <option key={m} value={m}>{m[0].toUpperCase() + m.slice(1)}</option>)}</select></label>
        <fieldset><legend>Arbitragem mundana de Rozbicie Mestre</legend><label><input type="checkbox" name="rupture" />Autorizar uma tentativa contra este objeto ou estrutura</label><label>ID do item mundano (opcional)<input name="itemId" /></label><label>Integridade autoritativa<input name="integrity" type="number" min="0" step="any" /></label><label>Referência energética arbitrada<input name="reference" type="number" min="0" step="any" /></label><label>CD arbitrada<input name="difficulty" type="number" min="0" step="any" /></label><label>Justificativa da arbitragem<input name="arbitration" /></label></fieldset>
        {['solid', 'vision', 'effect', 'public'].map(key => <label className="checkbox" key={key}><input name={key} type="checkbox" defaultChecked={key !== 'public'} />{({ solid: 'Bloqueia passagem', vision: 'Bloqueia visão', effect: 'Bloqueia efeito', public: 'Conhecido por todos' } as Record<string, string>)[key]}</label>)}<button disabled={busy || loading}>Revisar elemento dinâmico</button></form>
        {arena.entities.map(entity => <button key={entity.id} disabled={busy || loading || !entity.active} onClick={() => void review({ action: 3, entityId: entity.id })}>Retirar {entity.name}</button>)}</>}
    </details>}
    {loading && <p role="status">Calculando no servidor…</p>}{error && <p role="alert" className="error">{error}</p>}
    {enabledPreview && <Confirmation title="Confirmar ação na arena?" confirmLabel="Confirmar arena" pending={busy} returnFocusTo={focus} onClose={() => setPending(null)} onConfirm={() => { void command(pending.input, pending.revision).then(ok => { if (ok) { setPending(null); setRegion([]); } }); }}>
      {pending.preview.plan && bounds && arena && <svg role="img" aria-label="Trajeto proposto para confirmação" className="arena-preview-map" viewBox={`${bounds.minimum.x} ${bounds.minimum.y} ${width} ${height}`}>
        <rect x={bounds.minimum.x} y={bounds.minimum.y} width={width} height={height} fill="var(--bg)" stroke="var(--border)" strokeWidth=".04" />
        {arena.entities.filter(e => e.active && e.integrity !== 0).map(e => <rect key={e.id} x={e.position.x - e.body.width / 2} y={e.position.y - e.body.depth / 2} width={e.body.width} height={e.body.depth} fill={e.blocksMovement ? 'var(--map-wall)' : 'var(--map-rough)'} />)}
        <polyline points={pending.preview.plan.path.map(p => `${p.x},${p.y}`).join(' ')} fill="none" stroke="var(--accent)" strokeWidth=".12" />
        {arena.tokens.map(t => <circle key={t.characterId} cx={t.position.x} cy={t.position.y} r=".2" fill={t.characterId === actor?.characterId ? 'var(--map-chosen)' : 'var(--map-token)'} />)}
      </svg>}
      <CombatVitals preview={pending.preview} /><p>{pending.preview.summary}</p>{pending.preview.plan && <><p>Custo: {pending.preview.plan.cost.toFixed(2)} m · disponível: {pending.preview.plan.available.toFixed(2)} m. {pending.preview.plan.partial ? 'Somente aproximação; não gasta ataque.' : pending.preview.plan.canComplete ? 'Trajeto completo.' : 'Movimento insuficiente; esta confirmação será recusada.'}</p><p>Energy: {pending.preview.energyCost}. Recurso de ação: {pending.preview.actionCost === null ? 'sem débito imediato' : ['principal', 'bônus', 'livre'][pending.preview.actionCost]}.</p><ol>{pending.preview.plan.path.map((p, i) => <li key={i}>({p.x.toFixed(2)}, {p.y.toFixed(2)}, {p.z.toFixed(2)})</li>)}</ol><p>Riscos conhecidos: {pending.preview.plan.knownRisks.join('; ') || 'nenhum informado'}.</p></>}
      {pending.preview.view && !pending.preview.plan && <p>Mapa: {pending.preview.view.name || 'catálogo de mapas'} · elementos autorizados: {pending.preview.view.entities.length} · participantes localizados: {pending.preview.view.tokens.length}.</p>}
    </Confirmation>}
  </section>;
}
