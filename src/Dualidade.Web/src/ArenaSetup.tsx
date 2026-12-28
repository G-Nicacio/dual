import { useState } from 'react';
import { modeNames, type Point } from './arena';
import { Advanced, Check, Choice, NumberField, TextField, useDraft } from './Fields';
import { preparedFor } from './EncounterForm';
import { elementKinds, finishMap, finishNavigation, materialOf, moveCorner, newEntity, newMap, nextRevision, outside, readMap, readNavigation, resize, sizeOf, withMaterial, type DraftEntity, type DraftMap, type DraftNavigation } from './mapDraft';
import type { Mesa } from './mesa';

type Review = (change: Record<string, unknown>) => Promise<void>;
type Person = { characterId: string; name: string; position: Point };
const flight = 1, axes = { x: 'Centro X', y: 'Centro Y', z: 'Base Z' }, sides = { width: 'Largura (m)', depth: 'Profundidade (m)', height: 'Altura (m)' };
const covers: [number, string][] = [[0, 'Nenhuma'], [2, 'Parcial +2'], [5, 'Forte +5']];

function MapPreview({ map, people }: { map: DraftMap; people: Person[] }) {
  const { minimum } = map.bounds, { width, depth } = sizeOf(map), unit = Math.max(width, depth) / 60;
  if (!(width > 0 && depth > 0)) return null;
  return <svg role="img" aria-label="Prévia do mapa" className="arena-preview-map arena-setup-map" viewBox={`${minimum.x} ${minimum.y} ${width} ${depth}`}>
    <rect x={minimum.x} y={minimum.y} width={width} height={depth} fill="var(--bg)" stroke="var(--border)" strokeWidth={unit / 6} />
    {map.entities.map(entity => <rect key={entity.id} x={entity.position.x - entity.body.width / 2} y={entity.position.y - entity.body.depth / 2} width={Math.max(0, entity.body.width || 0)} height={Math.max(0, entity.body.depth || 0)} fill={entity.blocksMovement ? 'var(--map-wall)' : 'var(--map-rough)'} />)}
    {people.map(person => <g key={person.characterId}><circle cx={person.position.x} cy={person.position.y} r={Math.max(.5, unit * .7)} fill="var(--map-token)" /><text x={person.position.x} y={person.position.y - unit * 1.2} textAnchor="middle" fontSize={unit * 2} fill="var(--text)">{person.name}</text></g>)}
  </svg>;
}
function ElementFields({ entity, materials, set, remove }: { entity: DraftEntity; materials: string[]; set: (entity: DraftEntity) => void; remove: () => void }) {
  const change = (part: Partial<DraftEntity>) => set({ ...entity, ...part });
  return <fieldset><legend>{entity.name || 'Elemento sem nome'}</legend>
    <TextField label="Nome" value={entity.name} set={name => change({ name })} required />
    {(['x', 'y', 'z'] as const).map(key => <NumberField key={key} label={axes[key]} required value={entity.position[key]} set={value => change({ position: { ...entity.position, [key]: value } })} />)}
    {(['width', 'depth', 'height'] as const).map(key => <NumberField key={key} label={sides[key]} required min={0.01} value={entity.body[key]} set={value => change({ body: { ...entity.body, [key]: value } })} />)}
    <NumberField label="Custo para andar (1 é normal)" required min={1} value={entity.terrainMultiplier} set={value => change({ terrainMultiplier: value! })} />
    <Choice label="Cobertura" value={entity.coverBonus} set={value => change({ coverBonus: Number(value) })} options={covers} />
    <Choice label="Material, para poder ser golpeado" value={materialOf(entity)} set={value => set(withMaterial(entity, value))} options={[['', 'Não pode ser golpeado'], ...materials.map((item): [string, string] => [item, item[0].toUpperCase() + item.slice(1)])]} />
    <Check label="Bloqueia passagem" value={entity.blocksMovement} set={blocksMovement => change({ blocksMovement })} />
    <Check label="Bloqueia visão" value={entity.blocksVision} set={blocksVision => change({ blocksVision })} />
    <Check label="Bloqueia efeito" value={entity.blocksEffect} set={blocksEffect => change({ blocksEffect })} />
    <Check label="Os jogadores já conhecem" value={entity.public} set={value => change({ public: value })} />
    <button type="button" onClick={remove}>Tirar {entity.name || 'elemento'}</button>
  </fieldset>;
}

export function ArenaSetup({ mesa, reason, materials, disabled, review, fail }: { mesa: Mesa; reason: string; materials: string[]; disabled: boolean; review: Review; fail: (message: string) => void }) {
  const encounter = mesa.encounters?.find(e => !e.ended), saved = mesa.arena?.definitions ?? [];
  const people: Person[] = (encounter?.participants ?? []).map(p => ({ characterId: p.characterId, position: p.position, name: mesa.characters.find(c => c.id === p.characterId)?.name ?? 'Participante' }));
  const map = useDraft<DraftMap | null>(null, readMap); const [chosen, setChosen] = useState('');
  const navigation = useDraft<DraftNavigation[]>([], readNavigation);
  // Cada encontro tem os próprios participantes. O que o mestre já ajustou fica; quem falta entra com o corpo de partida.
  const profiles = people.length ? people.map(person => navigation.draft.find(p => p.characterId === person.characterId) ?? { characterId: person.characterId, body: { width: 1, depth: 1, height: 2 }, modes: [0], source: '', publicPosition: false }) : navigation.draft;
  const current = saved.find(d => `${d.id}|${d.version}` === chosen) ?? saved.at(-1);
  // Mapa que acabou de ser salvo sai da edição.
  const stored = map.draft && saved.some(d => d.id === map.draft!.id && d.version === map.draft!.version), draft = stored ? null : map.draft, size = draft && sizeOf(draft);
  const needsReason = () => { if (reason.trim()) return false; fail('Escreva o motivo da alteração na arena, no começo desta página.'); return true; };
  const add = (kind: keyof typeof elementKinds) => map.set({ ...draft!, entities: [...draft!.entities, newEntity(crypto.randomUUID(), kind, draft!)] });
  const wings = (id: string) => {
    const character = mesa.characters.find(c => c.id === id), known = mesa.assets?.private?.catalog?.manifestations ?? [];
    return character?.sheet ? preparedFor(mesa, character).racialCapabilities?.find(pin => known.some(d => d.id === pin.id && d.version === pin.version && d.targeting?.racial?.kind === flight)) : undefined;
  };
  const setProfile = (id: string, part: Partial<DraftNavigation>) => navigation.set(profiles.map(p => p.characterId === id ? { ...p, ...part } : p));
  function setMode(profile: DraftNavigation, mode: number, on: boolean) {
    const modes = modeNames.map((_, id) => id).filter(id => id === mode ? on : profile.modes.includes(id)), pin = mode === flight && on ? wings(profile.characterId) : undefined;
    setProfile(profile.characterId, { modes, ...(mode === flight ? { racialFlight: pin } : {}) });
  }
  return <>
    <h3>1. O mapa</h3>
    <div className="actions"><button type="button" onClick={() => map.set(newMap(crypto.randomUUID(), people.map(p => p.position)))}>Criar mapa novo</button>
      {saved.map(d => <button type="button" key={`${d.id}|${d.version}`} onClick={() => map.set(nextRevision(d, saved))}>Mudar {d.name} · {d.version}</button>)}</div>
    {!stored && (draft || map.text) && <form onSubmit={e => { e.preventDefault(); if (map.broken || !draft) { fail('Confira o JSON do mapa.'); return; } if (!needsReason()) void review({ action: 0, definition: finishMap(draft, reason) }); }}>
      {draft && size && <>
        <TextField label="Nome do mapa" value={draft.name} set={name => map.set({ ...draft, name })} required />
        {(['width', 'depth', 'height'] as const).map(key => <NumberField key={key} label={sides[key]} required min={0.01} value={size[key]} set={value => { if (value && value > 0) map.set(resize(draft, { ...size, [key]: value })); }} />)}
        <MapPreview map={draft} people={people} />
        {draft.entities.map((entity, index) => <ElementFields key={entity.id} entity={entity} materials={materials} set={next => map.set({ ...draft, entities: draft.entities.map((old, i) => i === index ? next : old) })} remove={() => map.set({ ...draft, entities: draft.entities.filter((_, i) => i !== index) })} />)}
        <div className="actions">{Object.entries(elementKinds).map(([kind, label]) => <button type="button" key={kind} onClick={() => add(kind as keyof typeof elementKinds)}>Adicionar {label.toLowerCase()}</button>)}</div>
        <details><summary>Onde o mapa começa</summary><p className="muted">O mapa novo já nasce em volta de quem está no encontro. Mude o canto só se precisar.</p><div className="sheet-grid">
          {(['x', 'y', 'z'] as const).map(key => <NumberField key={key} label={`Canto ${key.toUpperCase()}`} value={draft.bounds.minimum[key]} set={value => { if (value !== undefined) map.set(moveCorner(draft, { ...draft.bounds.minimum, [key]: value })); }} />)}</div></details>
      </>}
      <Advanced label="Definição do mapa (JSON)" text={map.text} type={map.type} rows={12} />
      <button disabled={disabled}>Revisar mapa</button>
    </form>}
    <h3>2. Os personagens no mapa</h3>
    {!encounter && <p>Crie o encontro em Combate primeiro. Os participantes dele aparecem aqui.</p>}
    {encounter && saved.length === 0 && <p>Salve um mapa antes de colocar os personagens.</p>}
    {encounter && current && <form onSubmit={e => {
      e.preventDefault(); if (navigation.broken) { fail('Confira os perfis de navegação.'); return; }
      const still = profiles.find(p => p.modes.length === 0), lost = outside(current, people.map(p => ({ ...p, body: profiles.find(q => q.characterId === p.characterId)!.body })));
      if (still) { fail(`Escolha como ${people.find(p => p.characterId === still.characterId)?.name ?? 'o participante'} se move.`); return; }
      if (lost.length) { fail(`Fora do mapa: ${lost.map(p => p.name).join(', ')}. Aumente o mapa ou mude onde ele começa.`); return; }
      if (!needsReason()) void review({ action: 1, mapId: current.id, mapVersion: current.version, encounterId: encounter.id, profiles: finishNavigation(profiles, reason) });
    }}>
      <Choice label="Mapa" value={`${current.id}|${current.version}`} set={setChosen} options={saved.map(d => [`${d.id}|${d.version}`, `${d.name} · ${d.version}`])} />
      <MapPreview map={current} people={people} />
      <p>O tamanho de cada um começa em 1 m de lado e 2 m de altura. Confira antes de abrir.</p>
      {profiles.map(profile => <fieldset key={profile.characterId}><legend>{people.find(p => p.characterId === profile.characterId)?.name ?? 'Participante'}</legend>
        {(['width', 'depth', 'height'] as const).map(key => <NumberField key={key} label={sides[key]} required min={0.01} value={profile.body[key]} set={value => setProfile(profile.characterId, { body: { ...profile.body, [key]: value } })} />)}
        {modeNames.map((label, mode) => <Check key={label} label={label} value={profile.modes.includes(mode)} set={on => setMode(profile, mode, on)} />)}
        <Check label="Todo mundo sabe onde está" value={profile.publicPosition} set={publicPosition => setProfile(profile.characterId, { publicPosition })} />
      </fieldset>)}
      <Advanced label="Perfis de navegação aprovados (JSON)" text={navigation.draft.length || navigation.broken ? navigation.text : JSON.stringify(profiles, null, 2)} type={navigation.type} rows={12} />
      <button disabled={disabled}>Revisar abertura da arena</button>
    </form>}
  </>;
}
