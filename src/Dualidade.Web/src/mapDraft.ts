import type { Body, MapDefinition, Point, SpatialEntity } from './arena.ts';

export type DraftEntity = Omit<SpatialEntity, 'integrity' | 'active'> & { integrity?: number | null; active?: boolean };
export type DraftMap = Omit<MapDefinition, 'entities'> & { entities: DraftEntity[] };
export type DraftNavigation = { characterId: string; body: Body; modes: number[]; source: string; publicPosition: boolean; racialFlight?: { id: string; version: string } };

// O mapa novo nasce em volta de quem já está no encontro, para ninguém cair fora dele.
export function newMap(id: string, people: Point[], width = 40, depth = 30): DraftMap {
  const middle = (key: 'x' | 'y') => people.length ? Math.round((Math.min(...people.map(p => p[key])) + Math.max(...people.map(p => p[key]))) / 2) : 0;
  const x = middle('x') - width / 2, y = middle('y') - depth / 2;
  return { id, version: '1', name: '', source: '', bounds: { minimum: { x, y, z: 0 }, maximum: { x: x + width, y: y + depth, z: 10 } }, settings: { resolution: .5, tolerance: .00001, maximumNodes: 100000 }, entities: [] };
}
export const sizeOf = (map: DraftMap): Body => ({ width: map.bounds.maximum.x - map.bounds.minimum.x, depth: map.bounds.maximum.y - map.bounds.minimum.y, height: map.bounds.maximum.z - map.bounds.minimum.z });
const from = (map: DraftMap, minimum: Point, size: Body): DraftMap => ({ ...map, bounds: { minimum, maximum: { x: minimum.x + size.width, y: minimum.y + size.depth, z: minimum.z + size.height } } });
// Crescer ou encolher vale para os dois lados: quem estava no meio continua no meio.
export function resize(map: DraftMap, size: Body): DraftMap {
  const { minimum } = map.bounds, old = sizeOf(map);
  return from(map, { x: minimum.x + (old.width - size.width) / 2, y: minimum.y + (old.depth - size.depth) / 2, z: minimum.z }, size);
}
export const moveCorner = (map: DraftMap, corner: Point): DraftMap => from(map, corner, sizeOf(map));

export const elementKinds = { wall: 'Parede', cover: 'Cobertura baixa', rough: 'Terreno difícil' };
export function newEntity(id: string, kind: keyof typeof elementKinds, map: DraftMap): DraftEntity {
  const { minimum, maximum } = map.bounds, wall = kind === 'wall', solid = kind !== 'rough';
  return { id, name: elementKinds[kind], source: '', position: { x: (minimum.x + maximum.x) / 2, y: (minimum.y + maximum.y) / 2, z: minimum.z }, body: wall ? { width: 4, depth: .5, height: 3 } : kind === 'cover' ? { width: 2, depth: .5, height: 1 } : { width: 4, depth: 4, height: .1 },
    blocksMovement: solid, blocksVision: wall, blocksEffect: wall, terrainMultiplier: solid ? 1 : 2, coverBonus: kind === 'cover' ? 2 : 0, public: true };
}
const material = 'material:';
export const materialOf = (entity: DraftEntity) => entity.properties?.find(value => value.startsWith(material))?.slice(material.length) ?? '';
export function withMaterial(entity: DraftEntity, value: string): DraftEntity {
  const properties = [...(entity.properties ?? []).filter(item => !item.startsWith(material)), ...(value ? [material + value] : [])];
  return { ...entity, properties: properties.length ? properties : undefined };
}
// Uma revisão gravada não muda: editar é gravar a seguinte.
export function nextRevision(map: MapDefinition, saved: MapDefinition[]): DraftMap {
  const versions = saved.filter(item => item.id === map.id).map(item => Number(item.version)).filter(Number.isInteger);
  return { ...map, version: String(Math.max(1, ...versions) + 1) };
}
export function outside<T extends { position: Point; body: Body }>(map: DraftMap, people: T[]) {
  const { minimum, maximum } = map.bounds;
  return people.filter(({ position: p, body }) => p.x - body.width / 2 < minimum.x || p.x + body.width / 2 > maximum.x || p.y - body.depth / 2 < minimum.y || p.y + body.depth / 2 > maximum.y || p.z < minimum.z || p.z + body.height > maximum.z);
}
export function readMap(text: string): DraftMap | null {
  try {
    const map = JSON.parse(text) as DraftMap | null;
    return map?.bounds?.minimum && map.bounds.maximum && Array.isArray(map.entities) && map.entities.every(entity => entity?.position && entity.body) ? map : null;
  } catch { return null; }
}
export function readNavigation(text: string): DraftNavigation[] | null {
  try { const list = JSON.parse(text) as DraftNavigation[]; return Array.isArray(list) && list.every(item => item?.body && Array.isArray(item.modes)) ? list : null; } catch { return null; }
}
const filled = (text: string | undefined, reason: string) => text?.trim() || reason;
export const finishMap = (map: DraftMap, reason: string): DraftMap => ({ ...map, source: filled(map.source, reason), entities: map.entities.map(entity => ({ ...entity, source: filled(entity.source, reason) })) });
export const finishNavigation = (list: DraftNavigation[], reason: string) => list.map(item => ({ ...item, source: filled(item.source, reason) }));
