import assert from 'node:assert/strict';
import test from 'node:test';
import { ammunitionFor, encounterProblem, finishProfiles, inHand, newProfile, readProfiles, weaponsOf } from '../src/encounterDraft.ts';
import { finishMap, moveCorner, newEntity, newMap, nextRevision, outside, readMap, resize, sizeOf, withMaterial, materialOf } from '../src/mapDraft.ts';

const model = (id, kind, more = {}) => ({ id, version: '1', name: id, kind, verified: true, ...more });
const item = (id, modelId, more = {}) => ({ id, name: id, modelId, modelVersion: '1', ownerCharacterId: 'ana', position: 'mão', quantity: 1, ammunition: 0, destroyed: false, needsSeparation: false, exactIntegrity: 10, ...more });
const gear = { models: [model('bow', 0, { weapon: { family: 'bows', allowedAttributes: [3] }, mechanics: { ammunitionType: 'arrow' } }), model('pistol', 0, { weapon: { family: 'firearms', allowedAttributes: [3] }, mechanics: { ammunitionType: 'round', magazine: 8 } }),
  model('arrow', 4, { mechanics: { ammunitionType: 'arrow' } }), model('round', 4, { mechanics: { ammunitionType: 'round' } }), model('plate', 2, { defense: { category: 'heavy' } }), model('draft', 0, { verified: false, weapon: { family: 'bows', allowedAttributes: [3] } })],
items: [item('b', 'bow'), item('p', 'pistol', { ammunition: 3 }), item('stored', 'bow', { position: 'mochila' }), item('broken', 'bow', { destroyed: true }), item('other', 'bow', { ownerCharacterId: 'bia' }), item('raw', 'draft'),
  item('r', 'round', { quantity: 9, position: 'mochila' }), item('a', 'arrow', { quantity: 5, position: 'mochila' }), item('pl', 'plate')] };
const nobody = () => false, name = id => id;

test('a new fighter brings only verified gear in use, with matching ammunition', () => {
  assert.deepEqual(weaponsOf(gear, 'ana').map(i => i.id), ['b', 'p']); assert.deepEqual(inHand(gear, 'bia', 2), []);
  const profile = newProfile('ana', [{ characterId: 'bia', position: { x: 4 } }], { attacks: [{ id: 'ataque-1', name: 'Strahl', attribute: 5, strahl: { id: 's', version: '1' } }] }, gear);
  assert.equal(profile.position.x, 6); assert.equal(profile.armor, 3); assert.equal(profile.armorId, 'pl'); assert.equal(profile.manualGeometryApproved, false);
  assert.deepEqual(profile.attacks.map(a => [a.id, a.ammunitionItemId, a.melee]), [['ataque-1', undefined, undefined], ['ataque-2', 'a', false], ['ataque-3', undefined, false]]);
  assert.deepEqual(ammunitionFor(gear, 'ana', gear.models[1]), []);
});
test('problems name who needs a fix and unknown fields survive', () => {
  const ok = id => ({ characterId: id, manualGeometryApproved: true, traits: [{ type: 0 }], attacks: [{ id: 'hit', name: 'Golpe', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 5 }] }] });
  assert.equal(encounterProblem([ok('ana'), ok('bia')], name, nobody), null); assert.match(encounterProblem([ok('ana')], name, nobody), /dois/);
  assert.match(encounterProblem([ok('ana'), { ...ok('bia'), attacks: [] }], name, nobody), /^bia está sem ataque/);
  assert.match(encounterProblem([ok('ana'), { ...ok('bia'), attacks: [{ id: 'x', name: 'Soco', attribute: 0, dice: [{ count: 1 }] }] }], name, nobody), /Soco.*bia/);
  assert.match(encounterProblem([ok('ana'), ok('bia')], name, id => id === 'bia'), /^bia ainda tem pontos/); assert.match(encounterProblem([ok('ana'), { ...ok('bia'), manualGeometryApproved: false }], name, nobody), /posições/);
  const [done] = finishProfiles([ok('ana')], 'Motivo'); assert.equal(done.source, 'Motivo'); assert.equal(done.attacks[0].source, 'Motivo'); assert.deepEqual(done.traits, [{ type: 0 }]);
  assert.equal(finishProfiles([{ ...ok('ana'), source: 'Livro' }], 'Motivo')[0].source, 'Livro');
  for (const text of ['', '{}', '[1]', '[{"attacks":1}]', '[{']) assert.equal(readProfiles(text), null); assert.equal(readProfiles('[]').length, 0);
});
test('a map starts around the encounter, keeps its corner and never rewrites a saved revision', () => {
  const map = newMap('m', [{ x: 0, y: 0, z: 0 }, { x: 100, y: 10, z: 0 }]), body = { width: 1, depth: 1, height: 2 };
  assert.deepEqual(map.bounds.minimum, { x: 30, y: -10, z: 0 }); assert.equal(outside(map, [{ position: { x: 50, y: 5, z: 0 }, body }]).length, 0); assert.equal(outside(map, [{ position: { x: 70, y: 5, z: 0 }, body }]).length, 1);
  assert.deepEqual(sizeOf(moveCorner(map, { x: 0, y: 0, z: 0 })), { width: 40, depth: 30, height: 10 }); assert.equal(resize(map, { width: 5, depth: 6, height: 7 }).bounds.maximum.x, 52.5);
  assert.equal(nextRevision(map, [map, { ...map, version: '3' }, { ...map, id: 'other', version: '9' }]).version, '4'); assert.equal(map.version, '1');
  const wall = withMaterial({ ...newEntity('w', 'wall', map), properties: ['mundane'] }, 'pedra'); assert.equal(materialOf(wall), 'pedra'); assert.deepEqual(withMaterial(wall, '').properties, ['mundane']);
  assert.equal(finishMap({ ...map, entities: [wall] }, 'Motivo').entities[0].source, 'Motivo'); assert.equal(readMap('{"bounds":{}}'), null); assert.equal(readMap(JSON.stringify(map)).id, 'm');
});
