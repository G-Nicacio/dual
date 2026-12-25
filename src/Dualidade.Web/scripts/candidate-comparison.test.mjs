import test from 'node:test';
import assert from 'node:assert/strict';
import { compareCandidates } from '../src/candidateComparison.ts';
import { applyReview, filterReview, initialReview, metrics } from '../src/generationReview.ts';

const resources = { hpMaximum: 10, currentHp: 10, reserve: 90, currentEnergy: 90, protected: 5, limit: 0, control: .5, passivePool: 3 };
const candidate = (slot, patch = {}) => ({ slot, attributes: [{ kind: 5, natural: 10, cost: 2, invested: 4, base: 14, modifier: 1 }],
  skills: [{ id: 'athletics', points: 2 }], masteries: [], provisionalResources: resources, ...patch });
const source = (candidates, patch = {}) => ({ campaignRevision: 3, level: 2, potential: 1.5, energyStock: 5000, candidates, ...patch });
const pick = (preview, ...slots) => filterReview(applyReview(initialReview(preview), 'select', slots), 'selected');
const compare = (preview, ...slots) => compareCandidates(preview, pick(preview, ...slots));
const find = (result, property) => ({ defined: result.defined.find(row => row.property === property), projection: result.projection.find(row => row.property === property) });
const deepFreeze = value => { if (value && typeof value === 'object') { Object.values(value).forEach(deepFreeze); Object.freeze(value); } return value; };

test('every property belongs to exactly one side, and the true stock is never the accessible reserve', () => {
  const result = compare(source([candidate(0), candidate(1)]), 0, 1);
  assert.deepEqual(Object.keys(result).sort(), ['defined', 'projection', 'slots']);
  assert.deepEqual(result.defined.map(row => row.property).filter(id => !id.startsWith('mastery:')),
    ['level', 'potential', 'stock', 'natural:5', 'cost:5', 'attribute:5', 'skill:athletics']);
  assert.deepEqual(result.projection.map(row => row.property), ['base:5', 'modifier:5', ...Object.keys(resources).map(id => `resource:${id}`)]);
  assert.deepEqual(find(result, 'stock').defined.cells.map(cell => cell.value), [5000, 5000]);
  assert.deepEqual(find(result, 'resource:reserve').projection.cells.map(cell => cell.value), [90, 90]);
  assert.deepEqual(metrics.filter(item => item.scope === 'defined').map(item => item.id), ['potential', 'stock']);
  assert.ok(metrics.every(item => item.scope === 'defined' || item.scope === 'projection'));
});
test('columns follow the candidates, whatever the selection order or the values, and nothing is changed', () => {
  const preview = deepFreeze(source([candidate(0), candidate(1, { provisionalResources: { ...resources, hpMaximum: 99 } }), candidate(2)]));
  const rows = deepFreeze(pick(preview, 2, 1));
  const result = compareCandidates(preview, [rows[1], rows[0]]);
  assert.deepEqual(result.slots, [1, 2]);
  assert.deepEqual(find(result, 'resource:hpMaximum').projection, { property: 'resource:hpMaximum', cells: [{ value: 99 }, { value: 10 }], differs: true });
  assert.equal(find(result, 'resource:reserve').projection.differs, false);
});
test('unknown is never zero, a known absence of mastery is, and unknown is always shown', () => {
  const result = compare(source([candidate(0, { masteries: null }), candidate(1, { skills: [], attributes: [], provisionalResources: { ...resources, limit: null } }),
    candidate(2, { masteries: [{ id: 'shields', rank: 2 }] }), candidate(3)]), 0, 1, 2, 3);
  const values = (property, side) => find(result, property)[side].cells.map(cell => cell.value);
  assert.deepEqual(values('mastery:shields', 'defined'), [null, 0, 2, 0]);
  assert.deepEqual(values('skill:athletics', 'defined'), [2, null, 2, 2]);
  assert.deepEqual(values('natural:5', 'defined'), [10, null, 10, 10]);
  assert.deepEqual(values('base:5', 'projection'), [14, null, 14, 14]);
  assert.deepEqual(values('resource:limit', 'projection'), [0, null, 0, 0]);
  assert.equal(find(compare(source([candidate(0, { masteries: null }), candidate(1, { masteries: null })]), 0, 1), 'mastery:shields').defined.differs, true);
});
test('drawn level, genetics, pins and grants keep the origin of each candidate', () => {
  const preview = source([candidate(0, { level: 1, genetics: { potential: 2, energyStock: 10 } }), candidate(1, { genetics: { potential: 1, energyStock: 20 } })], {
    levelChoices: [{ level: 1, weight: 1 }], genetics: { potentialChoices: [{ potential: 1, weight: 1 }] },
    initialNaturals: [{ id: 'x', slot: 1, kind: 5, value: 10, budgetCost: 2, source: 'SEGREDO' }],
    seedOverrides: [{ slot: 0, attributePins: [{ kind: 5, invested: 4, origin: 2 }], skillPins: [{ id: 'athletics', points: 2, origin: 1 }], masteryPins: [{ id: 'bows', rank: 0 }] }] });
  const result = compare(preview, 0, 1);
  const cells = property => find(result, property).defined.cells;
  assert.deepEqual(cells('level'), [{ value: 1, note: 'sorteado' }, { value: null, note: 'sorteado' }]);
  assert.deepEqual(cells('potential'), [{ value: 2, note: 'sorteado' }, { value: 1, note: 'sorteado' }]);
  assert.deepEqual(cells('stock'), [{ value: 10 }, { value: 20 }]);
  assert.deepEqual(cells('natural:5'), [{ value: 10 }, { value: 10, note: 'extraordinário' }]);
  assert.deepEqual(cells('attribute:5'), [{ value: 4, note: 'manual' }, { value: 4 }]);
  assert.deepEqual(cells('skill:athletics'), [{ value: 2, note: 'preservada' }, { value: 2 }]);
  assert.deepEqual(cells('mastery:bows'), [{ value: 0, note: 'fixada, origem não registrada' }, { value: 0 }]);
  // Mesmo valor com origem diferente é uma diferença.
  assert.equal(find(result, 'skill:athletics').defined.differs, true);
  assert.doesNotMatch(JSON.stringify(result), /SEGREDO/);
});
test('fewer than two, more than six, repeated, discarded or unknown candidates are refused, never trimmed', () => {
  const preview = source(Array.from({ length: 7 }, (_, slot) => candidate(slot)));
  const rows = initialReview(preview);
  for (const count of [0, 1, 7]) assert.equal(compareCandidates(preview, rows.slice(0, count)), null);
  for (const count of [2, 6]) assert.equal(compareCandidates(preview, rows.slice(0, count)).slots.length, count);
  assert.equal(compareCandidates(preview, [rows[0], rows[0]]), null);
  assert.equal(compareCandidates(preview, [rows[0], { ...rows[1], discarded: true }]), null);
  assert.equal(compareCandidates(preview, [rows[0], { ...rows[1], slot: 40 }]), null);
});
