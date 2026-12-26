import test from 'node:test';
import assert from 'node:assert/strict';
import { groupsAndTrainingFields, respectsTraining, trainingText } from '../src/groupsAndTraining.ts';
import { conventionalMasteries, manualTransferPlan, initialReview, normalizeQuickLimits, parseLimitsForm } from '../src/generationReview.ts';
import { partText, partValue, recipeFormValues } from '../src/templateLibrary.ts';

const limits = { skillGroups: [{ name: 'Lábia', skills: ['deception', 'persuasion'], weight: 6 }], training: [{ id: 'bows', ranks: [{ rank: 0, weight: 7 }, { rank: 2, weight: 3 }] }] };
const read = fields => parseLimitsForm(name => fields[name] ?? '');

test('grupos e treino vão ao formulário e voltam iguais, em ordem única', () => {
  const { fields, checked } = groupsAndTrainingFields(limits.skillGroups, limits.training);
  const form = { ...fields, ...Object.fromEntries(checked.map(item => item.split('='))) };
  assert.deepEqual(read(form), limits);
  assert.deepEqual(normalizeQuickLimits({ skillGroups: [{ ...limits.skillGroups[0], skills: ['persuasion', 'deception'] }], training: [{ id: 'bows', ranks: [...limits.training[0].ranks].reverse() }] }), limits);
  assert.equal(read({}), undefined);
});
test('pela metade ou fora da faixa é recusado, sem supor', () => {
  for (const fields of [{ 'skill-group-1-name': 'Lábia' }, { 'skill-group-1-name': 'Lábia', 'skill-group-1-weight': '6' }, { 'skill-group-1-weight': '6', 'skill-group-1-insight': 'on' },
    { 'skill-group-1-name': 'Lábia', 'skill-group-1-weight': '1', 'skill-group-1-insight': 'on' }, { 'skill-group-1-name': 'Lábia', 'skill-group-1-weight': '6', 'skill-group-1-insight': 'on', 'limit-skill-insight-excluded': 'on' },
    { 'training-bows': '2' }, { 'training-bows': '6:1' }, { 'training-bows': '0:1' }, { 'training-bows': '1:1 1:2' }, { 'training-bows': '1:0' }]) assert.equal(read(fields), null, JSON.stringify(fields));
});
test('template mostra os dois por extenso e percebe a diferença', () => {
  const recipe = { level: 1, potential: 1, energyStock: 5, variability: 0, specialization: 0, primary: [], secondary: [] };
  assert.notDeepEqual(partValue({ ...recipe, limits }, 'limits'), partValue({ ...recipe, limits: { training: limits.training } }, 'limits'));
  assert.equal(partText({ ...recipe, limits }, 'limits', [], { deception: 'Enganação', persuasion: 'Persuasão' }), 'grupo Lábia (Enganação, Persuasão) com peso 6, treino anterior em Arcos: nenhum em 70%, posto 2 em 30%');
  const values = recipeFormValues({ ...recipe, limits });
  assert.equal(values.fields['training-bows'], '0:7 2:3'); assert.ok(values.checked.includes('skill-group-1-deception=on'));
  assert.match(trainingText(limits.training[0], {}), /30%/);
});
test('o que é treino aparece separado e não sai para outra família', () => {
  const row = (rank, purchasedPoints) => [{ masteries: [{ id: 'bows', rank, purchasedPoints }] }];
  assert.ok(respectsTraining(row(3, 1), limits.training)); assert.ok(respectsTraining(row(1, 1), limits.training));
  assert.ok(!respectsTraining(row(2, 1), limits.training)); assert.ok(!respectsTraining(row(3, 1), undefined));
  assert.ok(!respectsTraining([{ masteries: [] }], [{ id: 'bows', ranks: [{ rank: 2, weight: 1 }] }]));
  const candidate = { slot: 0, attributes: [], skills: [], masteries: [{ id: 'bows', name: 'Arcos', rank: 3, purchasedPoints: 1, experience: 0 }, { id: 'blunt', name: 'Contundentes', rank: 1, purchasedPoints: 1, experience: 0 }] };
  const preview = { seed: '1', budget: { masteries: 2 }, masteryStatus: 'conventional_only', candidates: [candidate] }, review = initialReview(preview);
  const move = amount => manualTransferPlan(preview, review, 0, 'mastery', 'bows', 'blunt', amount);
  assert.equal(move('2'), null); assert.equal(move('1').seeds[0].masteryPins.find(pin => pin.id === 'bows').rank, 2);
  assert.equal(Object.keys(conventionalMasteries).length, 10);
});
