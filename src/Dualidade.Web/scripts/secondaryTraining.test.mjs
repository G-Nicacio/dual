import test from 'node:test';
import assert from 'node:assert/strict';
import { normalizeSecondary, parseSecondaryForm, respectsSecondary, secondaryFields, secondaryOutcomeText, secondaryText } from '../src/secondaryTraining.ts';
import { conventionalMasteries, normalizeQuickLimits, parseLimitsForm } from '../src/generationReview.ts';
import { applyArchetypes } from '../src/archetypes.ts';
import { partText, partValue, recipeFormValues } from '../src/templateLibrary.ts';

const form = (chance, skill, mastery) => parseSecondaryForm(name => ({ secondaryChance: chance, secondarySkill: skill, secondaryMastery: mastery })[name] ?? '');
test('em branco não pede nada, e pela metade é recusado', () => {
  assert.equal(form('', ' ', ''), undefined);
  assert.deepEqual(form('2,5', '3', ''), { percent: 2.5, skillPoints: 3 }); assert.deepEqual(form('100', '10', '5'), { percent: 100, skillPoints: 10, masteryRank: 5 });
  for (const wrong of [['5', '', ''], ['', '3', ''], ['0', '3', ''], ['101', '3', ''], ['5', '0', ''], ['5', '11', ''], ['5', '', '6'], ['5', '2,5', ''], ['5%', '3', '']]) assert.equal(form(...wrong), null, wrong.join());
  for (const wrong of [null, [], {}, { percent: 5 }, { percent: 5, skillPoints: '3' }, { percent: 5, skillPoints: 3, other: 1 }]) assert.equal(normalizeSecondary(wrong), null);
});
test('viaja com os limites: formulário, template e arquétipo', () => {
  const secondary = { percent: 2.5, skillPoints: 3 }, limits = { secondary };
  assert.deepEqual(normalizeQuickLimits(limits), limits); assert.equal(normalizeQuickLimits({ secondary: { percent: 5 } }), null);
  const fields = secondaryFields(secondary); assert.deepEqual(fields, { secondaryChance: '2,5', secondarySkill: '3', secondaryMastery: '' });
  assert.deepEqual(parseLimitsForm(name => fields[name] ?? ''), limits);
  const recipe = { level: 1, potential: 1, energyStock: 0, variability: 0, specialization: 0, primary: [], secondary: [], limits };
  assert.deepEqual(recipeFormValues(recipe).fields.secondaryChance, '2,5'); assert.equal(recipeFormValues({ ...recipe, limits: undefined }).fields.secondaryChance, '');
  assert.notDeepEqual(partValue(recipe, 'limits'), partValue({ ...recipe, limits: { secondary: { percent: 2.5, skillPoints: 4 } } }, 'limits'));
  assert.equal(partText(recipe, 'limits', [], {}), 'competência secundária em 2,5% dos sorteios, com pelo menos 3 em uma perícia');
  assert.deepEqual(applyArchetypes(recipe, [{ id: 'generalist', weight: 1 }], ['medicine'], Object.keys(conventionalMasteries)).recipe.limits.secondary, secondary);
});
test('a resposta só vale se foi pedida, fora do foco e com o que foi pedido', () => {
  const asked = { percent: 5, skillPoints: 3, masteryRank: 1 };
  const rows = (secondary, points = 3, rank = 1) => [{ secondary, skills: [{ id: 'medicine', points }], masteries: [{ id: 'swords', rank }] }];
  const both = { skillId: 'medicine', masteryId: 'swords' };
  assert.ok(respectsSecondary(rows(undefined), undefined)); assert.ok(respectsSecondary(rows(both), asked)); assert.ok(respectsSecondary(rows({}), asked));
  assert.ok(!respectsSecondary(rows(both), undefined)); assert.ok(!respectsSecondary(rows(both, 2), asked)); assert.ok(!respectsSecondary(rows(both, 3, 0), asked));
  assert.ok(!respectsSecondary(rows(both), asked, ['medicine'])); assert.ok(!respectsSecondary(rows(both), asked, [], ['swords'])); assert.ok(!respectsSecondary(rows(both), { percent: 5, skillPoints: 3 }));
  const names = [{ medicine: 'Medicina' }, { swords: 'Espadas' }];
  assert.equal(secondaryOutcomeText(both, asked, ...names), 'Competência secundária: Medicina e Espadas.');
  assert.equal(secondaryOutcomeText({ skillId: 'medicine' }, asked, ...names), 'Competência secundária: Medicina. A competência secundária saiu no sorteio, mas não coube em maestria; o resto segue normal.');
  assert.match(secondaryText(asked), /5% .* 3 em uma perícia e posto 1 em uma maestria$/);
});
