import test from 'node:test';
import assert from 'node:assert/strict';
import { compositeRequest, draftRows, matchesComposite, parseCounts, partKey, recipeDifferences, samePopulation } from '../src/composite.ts';

const base = { level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
const group = (name, quantity = 2, more = {}) => ({ name, quantity, recipe: base, ...more });
const preview = (recipe, seed, count) => ({ campaignRevision: 7, seed, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, budget: {}, pending: [], masteryStatus: '', ...recipe,
  candidates: Array.from({ length: count }, (_, slot) => ({ slot, attributes: [], skills: [], masteries: [], provisionalResources: {} })) });

test('counts are read only when they are exact', () => {
  assert.deepEqual(parseCounts('3;1\n 1 ; 4 ', 'level'), [{ value: 3, count: 1 }, { value: 1, count: 4 }]);
  assert.deepEqual(parseCounts('0,5;3\n2;1', 'potential'), [{ value: .5, count: 3 }, { value: 2, count: 1 }]);
  for (const bad of ['', '1', '1;0', '1;50%', '1;2.5', '1;2\n1;3', '-1;2', '1;2;3', '1,5;2']) assert.equal(parseCounts(bad, 'level'), null, bad);
  assert.equal(parseCounts('1;1\n1,0;2', 'potential'), null);
});

test('a request is refused with a reason instead of being adjusted', () => {
  const ask = (groups, seed = '42') => compositeRequest(groups, seed, 7);
  assert.deepEqual(ask([group(' Guardas ')]), { expectedRevision: 7, seed: '42', groups: [group('Guardas')] });
  assert.equal(ask([group('Sa\u0303o')]).groups[0].name, 'S\u00e3o');
  for (const [groups, seed] of [[[]], [[group('')]], [[group('A'), group('a')]], [[group('São'), group('SÃO')]], [[group('A', 0)]], [[group('A', 1.5)]], [[group('A', 20), group('B', 1)]],
    [Array.from({ length: 9 }, (_, i) => group(`G${i}`, 1))], [[group('A')], '-1'], [[group('A')], '18446744073709551616']]) assert.equal(typeof ask(groups, seed), 'string');
});

test('a response that hides a gap, moves a count or swaps a recipe is not shown', () => {
  const request = compositeRequest([group('Guardas', 3, { levels: [{ level: 4, count: 1 }, { level: 1, count: 2 }] }), group('Brutos', 2)], '42', 7);
  const good = () => ({ campaignRevision: 7, seed: '42', recipeVersion: '', algorithmVersion: 1, requested: 5, generated: 3, groups: [
    { name: 'Guardas', requested: 3, generated: 3, parts: [{ level: 1, requested: 2, seed: '8', preview: preview({ ...base, level: 1 }, '8', 2) }, { level: 4, requested: 1, seed: '9', preview: preview({ ...base, level: 4 }, '9', 1) }] },
    { name: 'Brutos', requested: 2, generated: 0, parts: [{ requested: 2, seed: '10', error: 'generation_quick_limits_infeasible' }] }] });
  assert.ok(matchesComposite(good(), request));
  for (const spoil of [r => { r.generated = 5; }, r => { r.requested = 3; }, r => { r.seed = '43'; }, r => { r.campaignRevision = 8; }, r => { r.groups.reverse(); }, r => { r.groups.pop(); },
    r => { r.groups[1].generated = 2; r.generated = 5; }, r => { delete r.groups[1].parts[0].error; }, r => { r.groups[0].parts[0].error = 'x'; }, r => { r.groups[0].parts.reverse(); },
    r => { r.groups[0].parts[0].requested = 1; }, r => { r.groups[0].parts[0].preview.candidates.pop(); r.groups[0].generated = 2; r.generated = 2; },
    r => { r.groups[0].parts[0].preview.level = 2; }, r => { r.groups[0].parts[1].preview.seed = '8'; }, r => { r.groups[0].parts[0].preview.potential = 2; }, r => { r.groups[0].name = 'Outro'; }]) {
    const result = good(); spoil(result); assert.equal(matchesComposite(result, request), false, String(spoil));
  }
});

test('drafts carry the group in the name without repeating a number', () => {
  const parts = [{ level: 1, requested: 2, seed: '8', error: 'x' }, { level: 4, requested: 1, seed: '9', preview: preview(base, '9', 1) }];
  assert.deepEqual(draftRows({ name: 'Guardas', requested: 3, generated: 1, parts }, parts[1]).map(row => [row.slot, row.name, row.selected]), [[0, 'Guardas 3', false]]);
});

test('a part keeps its draft address across campaign revisions, but never shares it with another population', () => {
  const part = (change = {}) => ({ level: 2, requested: 2, seed: '8', preview: { ...preview(base, '8', 2), ...change } });
  const key = partKey('Guardas', part());
  assert.equal(partKey('Guardas', part({ campaignRevision: 9 })), key);
  assert.ok(samePopulation(part().preview, part({ campaignRevision: 9 }).preview));
  for (const other of [partKey('Vigias', part()), partKey('Guardas', part({ seed: '9' })), partKey('Guardas', part({ level: 3 })), partKey('Guardas', part({ potential: 2 })),
    partKey('Guardas', part({ limits: { skills: [{ id: 'medicine', excluded: true }] } })), partKey('Guardas', { ...part(), preview: preview(base, '8', 3) })]) assert.notEqual(other, key);
});

test('only what differs between recipes is listed, and an exact count differs from a fixed value', () => {
  assert.deepEqual(recipeDifferences([group('A'), group('B', 5)]), []);
  assert.deepEqual(recipeDifferences([group('A'), { ...group('B'), recipe: { ...base, variability: .5 } }, group('C', 2, { levels: [{ level: 2, count: 2 }] })]), ['level', 'variability']);
});
