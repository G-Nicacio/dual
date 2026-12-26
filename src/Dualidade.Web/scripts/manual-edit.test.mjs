import assert from 'node:assert/strict';
import { test } from 'node:test';
import { applyReview, conventionalMasteries, initialReview, manualEditPlan, matchesManualEdit, transferValues } from '../src/generationReview.ts';
import { similarRecipe } from '../src/similarRecipe.ts';

const ids = ['acrobatics', 'athletics', 'deception', 'knowledge', 'insight', 'instinct', 'intimidation', 'investigation', 'manipulation', 'medicine', 'perception', 'performance', 'persuasion', 'reflexes', 'sleight-of-hand', 'stealth'];
const candidate = slot => ({ slot, attributes: Array.from({ length: 6 }, (_, kind) => ({ kind, natural: 10, cost: 10, invested: 10, base: 20, modifier: 3 })), skills: ids.map((id, i) => ({ id, points: i === 0 ? 8 : i === 1 ? 10 : 0 })),
  masteries: [{ id: 'shields', name: 'Escudos', rank: 2, purchasedPoints: 2, experience: 0 }], provisionalResources: { hpMaximum: 1, reserve: 0, limit: 0, passivePool: 0 } });
const preview = { campaignRevision: 3, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, seed: '5', level: 1, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [],
  budget: { attributes: 120, skills: 18, masteries: 2, talents: 4 }, pending: [], masteryStatus: 'conventional_only', candidates: [candidate(0), candidate(1)] };
const rows = initialReview(preview);
const set = (category, changes) => transferValues(preview, 0, category).map(item => ({ ...item, points: changes[item.id] ?? item.points }));

test('várias categorias mudam juntas, e só o que mudou fica marcado como manual', () => {
  const plan = manualEditPlan(preview, rows, 0, { attribute: set('attribute', { 0: 25, 1: 0, 2: 5 }), skill: set('skill', { athletics: 9, stealth: 1 }), mastery: set('mastery', {}) });
  assert.ok(plan); assert.deepEqual(Object.keys(plan.edits), ['attribute', 'skill']);
  const seed = plan.seeds[0]; assert.equal(seed.masteryPins, undefined); assert.equal(seed.masteriesSeed, null);
  assert.deepEqual(seed.attributePins.filter(pin => pin.origin === 2).map(pin => [pin.kind, pin.invested]), [[0, 25], [1, 0], [2, 5]]);
  assert.deepEqual(seed.skillPins.filter(pin => pin.origin === 2).map(pin => pin.id), ['athletics', 'stealth']); assert.equal(seed.skillPins.length, 16);
  const next = { ...preview, seedOverrides: plan.seeds, candidates: [{ ...preview.candidates[0], attributes: preview.candidates[0].attributes.map((item, at) => ({ ...item, invested: plan.edits.attribute[at].points, base: 10 + plan.edits.attribute[at].points })),
    skills: plan.edits.skill.map(item => ({ id: item.id, points: item.points })) }, preview.candidates[1]] };
  assert.equal(matchesManualEdit(preview, next, plan), true);
  assert.equal(matchesManualEdit(preview, { ...next, candidates: [{ ...next.candidates[0], skills: preview.candidates[0].skills }, next.candidates[1]] }, plan), false);
  assert.equal(matchesManualEdit(preview, { ...next, candidates: [{ ...next.candidates[0], masteries: [] }, next.candidates[1]] }, plan), false);
  assert.equal(matchesManualEdit(preview, { ...next, candidates: [next.candidates[0], { ...next.candidates[1], slot: 1, provisionalResources: { hpMaximum: 2 } }] }, plan), false);
});

test('orçamento aberto, máximo estourado, nada mudado e descartado são recusados', () => {
  for (const edits of [{ attribute: set('attribute', { 0: 11 }) }, { skill: set('skill', { athletics: 11, acrobatics: 7 }) }, { mastery: set('mastery', { shields: 6 }) }, { skill: set('skill', {}) }, {}, { attribute: set('attribute', { 0: 21, 1: -1 }) }, { skill: set('skill', {}).slice(1) }])
    assert.equal(manualEditPlan(preview, rows, 0, edits), null);
  const ok = { skill: set('skill', { athletics: 9, stealth: 1 }) };
  assert.ok(manualEditPlan(preview, rows, 0, ok)); assert.equal(manualEditPlan(preview, applyReview(rows, 'discard', [0]), 0, ok), null); assert.equal(manualEditPlan(preview, rows, 7, ok), null);
  // Treino anterior não vira ponto livre.
  const trained = { ...preview, candidates: [{ ...preview.candidates[0], masteries: [{ id: 'shields', name: 'Escudos', rank: 3, purchasedPoints: 2, experience: 0 }] }, preview.candidates[1]] };
  const move = (shields, bows) => transferValues(trained, 0, 'mastery').map(item => ({ ...item, points: item.id === 'shields' ? shields : item.id === 'bows' ? bows : 0 }));
  assert.ok(manualEditPlan(trained, rows, 0, { mastery: move(1, 2) })); assert.equal(manualEditPlan(trained, rows, 0, { mastery: move(0, 3) }), null);
});

test('parecidos levam os números com margem, sem identidade, e a margem zero repete os valores', () => {
  const { recipe } = similarRecipe({ ...preview, seedOverrides: [{ slot: 0, skillsSeed: '9', masteriesSeed: null }] }, 0, 20);
  assert.deepEqual(recipe.limits.attributes[0], { kind: 0, minimum: 16, maximum: 24, weight: 10 }); assert.deepEqual(recipe.limits.skills.find(item => item.id === 'athletics'), { id: 'athletics', minimum: 8, maximum: 10, weight: 10 });
  assert.deepEqual(recipe.limits.skills.find(item => item.id === 'stealth'), { id: 'stealth', minimum: 0, maximum: 2, weight: 1 }); assert.deepEqual(recipe.limits.masteries, [{ id: 'shields', weight: 40 }]);
  assert.deepEqual(recipe.genetics, { stockRange: { minimum: 8000, maximum: 12000, mode: 10000 } }); assert.doesNotMatch(JSON.stringify(recipe), /seed|slot|name|pins/i);
  const same = similarRecipe(preview, 0, 0).recipe; assert.ok(same.limits.attributes.every(item => item.minimum === 20 && item.maximum === 20)); assert.equal(same.genetics, undefined);
  assert.ok('error' in similarRecipe(preview, 5, 10)); assert.ok('error' in similarRecipe(preview, 0, 101)); assert.ok('error' in similarRecipe({ ...preview, relicPlans: [] }, 0, 10));
  assert.equal(Object.keys(conventionalMasteries).length, 10);
});
