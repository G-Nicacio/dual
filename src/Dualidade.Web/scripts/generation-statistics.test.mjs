import test from 'node:test';
import assert from 'node:assert/strict';
import { distribution, pairedMetrics } from '../src/generationStatistics.ts';
import { initialReview, applyReview, editIdentity, selectedExport } from '../src/generationReview.ts';
const row = (slot, hp, energy) => ({ slot, attributes: [], skills: [], masteries: null, provisionalResources: { hpMaximum: hp, reserve: energy } });
const preview = { candidates: [row(0, 0, 30), row(1, 10, 20), row(2, 20, 10), row(3, 30, 0)] };
const rows = initialReview(preview);
test('interpolated percentiles and population deviation use all measured observations', () => {
  const s = distribution(preview, rows, 'hp', 3).summary;
  assert.equal(s.p05, 1.5000000000000002); assert.equal(s.p25, 7.5); assert.equal(s.median, 15);
  assert.equal(s.p75, 22.5); assert.ok(Math.abs(s.p95 - 28.5) < 1e-10); assert.equal(s.deviation, Math.sqrt(125));
});
test('histogram bins partition boundaries and include maximum exactly once', () => {
  const d = distribution(preview, rows, 'hp', 3);
  assert.deepEqual(d.bins.map(b => b.count), [1, 1, 2]); assert.equal(d.bins.reduce((n, b) => n + b.count, 0), d.measured);
  assert.deepEqual(d.bins.map(b => [b.lower, b.upper]), [[0, 10], [10, 20], [20, 30]]);
});
test('constant and singleton populations have a single occupied bin and zero deviation', () => {
  const p = { candidates: [row(0, 7, 0), row(1, 7, 0)] };
  for (const sample of [initialReview(p), initialReview(p).slice(0, 1)]) {
    const d = distribution(p, sample, 'hp', 8); assert.equal(d.summary.deviation, 0);
    assert.deepEqual(d.bins, [{ lower: 7, upper: 7, count: sample.length }]);
  }
});
test('missing and empty samples are not zero filled; bin count is bounded', () => {
  const d = distribution({ candidates: [row(0, NaN, 1), row(2, 20, 1)] }, rows, 'hp', 5);
  assert.equal(d.measured, 1); assert.equal(d.total, 4); assert.equal(d.summary.min, 20);
  assert.equal(distribution(preview, [], 'hp', 3).summary, null);
  assert.throws(() => distribution(preview, rows, 'hp', 0)); assert.throws(() => distribution(preview, rows, 'hp', 13));
});
test('Pearson pairs by slot, supports negative and positive correlation', () => {
  const p = pairedMetrics(preview, [...rows].reverse(), 'hp', 'energy');
  assert.equal(p.correlation, -1); assert.deepEqual(p.points.map(p => p.slot), [3, 2, 1, 0]);
  assert.equal(pairedMetrics(preview, rows, 'hp', 'hp').correlation, 1);
});
test('incomplete pairs, constant metrics and insufficient samples remain explicit', () => {
  const p = { candidates: [row(0, 10, 7), row(1, 20, 7), row(2, 30, NaN)] };
  const result = pairedMetrics(p, rows, 'hp', 'energy'); assert.equal(result.points.length, 2); assert.equal(result.total, 4);
  assert.equal(result.reason, 'constant_metric'); assert.equal(result.correlation, null);
  assert.equal(pairedMetrics(p, rows.slice(0, 1), 'hp', 'energy').reason, 'insufficient_pairs');
});
test('manual identities preserve slot and mechanical data; duplicate names allowed', () => {
  const a = editIdentity(rows, 0, { name: 'Capitão', description: 'Manual' });
  const b = editIdentity(a, 1, { name: 'Capitão', description: '' });
  assert.equal(rows[0].identity, undefined); assert.equal(b[0].identity.name, b[1].identity.name);
  assert.equal(b[0].slot, 0); assert.equal(preview.candidates[0].provisionalResources.hpMaximum, 0);
  assert.equal(editIdentity(b, 0, { name: 'a'.repeat(121), description: '' }), b);
  assert.equal(editIdentity(b, 99, { name: 'x', description: '' }), b);
});
test('manual identity is exported only for selected active rows, never into CSV formulas', () => {
  let a = editIdentity(rows, 0, { name: '=SUM(1,2)', description: 'GM' });
  a = editIdentity(a, 1, { name: 'Private excluded', description: '' });
  a = applyReview(a, 'select', [0, 1]); a = applyReview(a, 'discard', [1]);
  assert.equal(editIdentity(a, 1, { name: 'blocked', description: '' }), a);
  const data = selectedExport(preview, a); const parsed = JSON.parse(data.json);
  assert.deepEqual(parsed.manualIdentity, [{ slot: 0, name: '=SUM(1,2)', description: 'GM', provenance: 'manual' }]);
  assert.ok(!data.csv.includes('SUM')); assert.ok(!data.json.includes('Private excluded'));
  assert.equal(applyReview(a, 'restore', [1])[1].identity.name, 'Private excluded');
});
