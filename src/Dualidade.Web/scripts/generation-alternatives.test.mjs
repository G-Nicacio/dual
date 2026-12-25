import test from 'node:test';
import assert from 'node:assert/strict';
import { alternativePlan, compareAlternatives } from '../src/generationAlternatives.ts';
import { applyReview, initialReview } from '../src/generationReview.ts';

const candidate = slot => ({ slot, attributes: [{ kind: 0, natural: 10, cost: 10, invested: 4, base: 14, modifier: 1 }],
  skills: [{ id: 'athletics', points: 2 }, { id: 'medicine', points: 0 }], masteries: [], provisionalResources: { hpMaximum: 10, limit: 0 } });
const source = { campaignRevision: 3, recipeVersion: 'v2', algorithmVersion: 1, seed: '1', level: 1, potential: 1, energyStock: 0, variability: .25,
  specialization: 0, primary: [], secondary: [], budget: {}, pending: [], masteryStatus: 'conventional_only',
  seedOverrides: [{ slot: 1, masteriesSeed: '9' }], candidates: [candidate(0), candidate(1), candidate(2)] };
const rows = initialReview(source);
const stage = { includeSkills: true, includeAttributes: false, includeMasteries: true, lockedKinds: [], lockedSkills: ['medicine'], lockedMasteries: [] };
const answer = (option, patch = {}) => ({ ...source, seedOverrides: option.seeds, candidates: [{ ...source.candidates[0], ...patch }, ...source.candidates.slice(1)] });
const skills = (athletics, medicine = 0) => [{ id: 'athletics', points: athletics }, { id: 'medicine', points: medicine }];

test('alternatives target one candidate with consecutive seeds, regardless of the current selection', () => {
  const plan = alternativePlan(source, applyReview(rows, 'select', [1, 2]), 0, '0007', 3, stage);
  assert.deepEqual(plan.options.map(option => option.seed), ['7', '8', '9']);
  for (const { seed, seeds } of plan.options) {
    assert.deepEqual(seeds.map(item => item.slot), [0, 1]);
    assert.equal(seeds[0].skillsSeed, seed);
    assert.deepEqual(seeds[0].skillPins, [{ id: 'medicine', points: 0, origin: 1 }]);
    assert.deepEqual(seeds[1], source.seedOverrides[0]);
  }
});
test('discarded or unknown candidates, empty stages, bad counts and overflowing seeds are refused', () => {
  assert.equal(alternativePlan(source, applyReview(rows, 'discard', [0]), 0, '7', 2, stage), null);
  assert.equal(alternativePlan(source, rows, 9, '7', 2, stage), null);
  for (const count of [0, 1, 5, 2.5]) assert.equal(alternativePlan(source, rows, 0, '7', count, stage), null);
  for (const seed of ['', '-1', '1e4', '18446744073709551615']) assert.equal(alternativePlan(source, rows, 0, seed, 2, stage), null);
  assert.equal(alternativePlan(source, rows, 0, '7', 2, { ...stage, includeSkills: false, includeMasteries: false }), null);
});
test('comparison keeps seed order, marks repeats and never ranks or sums the versions', () => {
  const plan = alternativePlan(source, rows, 0, '7', 4, stage);
  const answers = [answer(plan.options[0], { skills: skills(1) }), answer(plan.options[1], { skills: skills(9), provisionalResources: { hpMaximum: 99, limit: 0 } }),
    answer(plan.options[2]), answer(plan.options[3], { skills: skills(1) })];
  const result = compareAlternatives(source, answers, plan);
  assert.deepEqual(Object.keys(result).sort(), ['rows', 'sameAs']);
  assert.deepEqual(result.sameAs, [null, null, 0, 1]);
  assert.deepEqual(result.rows.filter(row => row.differs), [
    { property: 'skill:athletics', values: [2, 1, 9, 2, 1], differs: true }, { property: 'resource:hpMaximum', values: [10, 10, 99, 10, 10], differs: true }]);
});
test('unknown stays unknown and is always shown; a known absence of mastery is zero', () => {
  const plan = alternativePlan(source, rows, 0, '7', 2, stage);
  const shield = [{ id: 'shields', rank: 1, purchasedPoints: 1, experience: 0 }];
  const find = (result, property) => result.rows.find(row => row.property === property);
  const known = compareAlternatives(source, [answer(plan.options[0], { masteries: shield }), answer(plan.options[1], { provisionalResources: { hpMaximum: null, limit: 0 } })], plan);
  assert.deepEqual(find(known, 'mastery:shields'), { property: 'mastery:shields', values: [0, 1, 0], differs: true });
  assert.deepEqual(find(known, 'resource:hpMaximum'), { property: 'resource:hpMaximum', values: [10, 10, null], differs: true });
  assert.deepEqual(find(known, 'resource:limit'), { property: 'resource:limit', values: [0, 0, 0], differs: false });
  const missing = compareAlternatives(source, [answer(plan.options[0], { masteries: null }), answer(plan.options[1], { masteries: null })], plan);
  assert.deepEqual(find(missing, 'mastery:shields'), { property: 'mastery:shields', values: [0, null, null], differs: true });
  const blind = { ...source, candidates: source.candidates.map(row => ({ ...row, masteries: null })) };
  const none = compareAlternatives(blind, plan.options.map(option => ({ ...blind, seedOverrides: option.seeds })), plan);
  assert.deepEqual(find(none, 'mastery:shields'), { property: 'mastery:shields', values: [null, null, null], differs: true });
});
test('another person, a broken lock, a neighbour change or a missing answer is never compared', () => {
  const plan = alternativePlan(source, rows, 0, '7', 2, stage);
  const good = answer(plan.options[1], { skills: skills(5) });
  assert.ok(compareAlternatives(source, [answer(plan.options[0]), good], plan));
  const attribute = source.candidates[0].attributes[0];
  for (const bad of [answer(plan.options[0], { slot: 1 }), answer(plan.options[0], { genetics: { potential: 2, energyStock: 0, attributeBudget: 1 } }),
    answer(plan.options[0], { attributes: [{ ...attribute, natural: 11 }] }), answer(plan.options[0], { skills: skills(1, 1) }), answer(plan.options[1]),
    { ...answer(plan.options[0]), campaignRevision: 4 }, { ...answer(plan.options[0]), candidates: [source.candidates[0], candidate(1), { ...candidate(2), skills: skills(3) }] }])
    assert.equal(compareAlternatives(source, [bad, good], plan), null);
  assert.equal(compareAlternatives(source, [good], plan), null);
});
