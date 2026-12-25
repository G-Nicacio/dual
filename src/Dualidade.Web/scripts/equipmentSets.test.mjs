import test from 'node:test';
import assert from 'node:assert/strict';
import { chanceText, checkSet, drawnRarities, matchesChances, parseWeights } from '../src/equipmentSets.ts';

const models = [{ id: 'a', version: '1', name: 'A', rarity: 0 }, { id: 'b', version: '1', name: 'B', rarity: 4 }, { id: 'p', version: '1', name: 'P', rarity: 2 }];
const row = (modelId, placement) => ({ modelId, version: '1', placement, quantity: 1 });
const items = [row('b', 1), row('p', 0), row('a', 1)];

test('only drawn positions need a weight, and a blank one is never assumed', () => {
  assert.deepEqual(drawnRarities(items, models), [0, 4]);
  assert.deepEqual(parseWeights({ 0: '0', 4: ' 12 ' }, [0, 4]), [{ rarity: 0, weight: 0 }, { rarity: 4, weight: 12 }]);
  for (const text of ['', ' ', '-1', '1.5', '1,5', '1e3', '50%', '1000001', 'x']) assert.equal(parseWeights({ 0: '1', 4: text }, [0, 4]), null, text);
  assert.equal(parseWeights({ 0: '1' }, [0, 4]), null);
  assert.equal(parseWeights({}, []), null);
});

test('small and nearly certain chances are not rounded into never or always', () => {
  assert.equal(chanceText(0), '0%'); assert.equal(chanceText(1), '100%'); assert.equal(chanceText(1e-7), 'menos de 0,01%'); assert.equal(chanceText(.9999999), 'mais de 99,99%');
  assert.equal(chanceText(.25), '25%');
});

test('chances must cover every option once, add up per position and only come when weights were typed', () => {
  const selection = { assisted: true, items, rarityWeights: [{ rarity: 0, weight: 1 }, { rarity: 4, weight: 1 }] };
  const chances = [{ placement: 1, modelId: 'a', version: '1', chance: .5 }, { placement: 1, modelId: 'b', version: '1', chance: .25 }, { placement: 1, modelId: null, version: null, chance: .25 }];
  assert.ok(matchesChances(chances, selection));
  for (const wrong of [undefined, null, [], chances.slice(1), [...chances, chances[0]], chances.map(item => ({ ...item, chance: .5 })), chances.map((item, index) => index ? item : { ...item, modelId: 'p' }), chances.map((item, index) => index ? item : { ...item, chance: NaN })])
    assert.equal(matchesChances(wrong, selection), false);
  assert.ok(matchesChances(undefined, { assisted: true, items }));
  assert.equal(matchesChances(chances, { assisted: true, items }), false);
});

test('a set with a reason stays visible, a malformed one is refused', () => {
  const set = { setId: 'x', revision: 1, latestRevision: 2, name: 'Patrulha', recipe: { assisted: true, items } };
  assert.equal(checkSet(set), set);
  assert.ok(checkSet({ setId: 'x', revision: 1, latestRevision: 1, problem: 'equipment_set_unreadable' }));
  for (const change of [{ recipe: undefined }, { name: undefined }, { revision: 0 }, { latestRevision: 0 }, { recipe: { assisted: true, items: [] } }, { recipe: { assisted: true, items: [row('a', 9)] } }, { recipe: { assisted: true, items, rarityWeights: [{ rarity: 0, weight: -1 }] } }])
    assert.throws(() => checkSet({ ...set, ...change }));
});
