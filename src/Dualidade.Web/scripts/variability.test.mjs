import assert from 'node:assert/strict';
import test from 'node:test';
import { exportQuickTemplate, parseQuickTemplate, quickTemplateRequest, stageSeeds } from '../src/generationReview.ts';
import { partValue, recipeFormValues } from '../src/templateLibrary.ts';
import { canReroll, convertedVariability, normalizeVariability, parseVariabilityForm, variabilityOf, variabilityText } from '../src/variability.ts';

const recipe = { level: 1, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
const all = item => ['attributes', 'skills', 'masteries'].map(category => variabilityOf(item, category));

test('categoria em branco herda a geral, zero explícito vale zero e receita antiga não muda', () => {
  assert.deepEqual(all({ ...recipe, variabilityOverrides: {} }), [.25, .25, .25]);
  assert.deepEqual(all({ ...recipe, variabilityOverrides: { attributes: 0, masteries: 1 } }), [0, .25, 1]);
  assert.deepEqual(all(recipe), [.25, 1, 0]);
  // Maestria antiga saía fixa, mas podia ser regenerada; com o campo, zero não regenera.
  assert.equal(canReroll(recipe, 'masteries'), true);
  assert.equal(canReroll({ ...recipe, variabilityOverrides: { masteries: 0 } }, 'masteries'), false);
  assert.equal(canReroll({ ...recipe, variability: 0, variabilityOverrides: {} }, 'skills'), false);
  assert.equal(canReroll({ ...recipe, variability: 0 }, 'skills'), true);
});

test('formulário e receita vão e voltam, e valor malformado segura tudo', () => {
  const read = fields => parseVariabilityForm(name => fields[name] ?? '');
  assert.deepEqual(read({}), {});
  assert.deepEqual(read({ 'variability-skills': '0,5', 'variability-attributes': '0' }), { attributes: 0, skills: .5 });
  for (const bad of ['2', '-1', 'x', 'NaN']) assert.equal(read({ 'variability-masteries': bad }), null, bad);
  for (const bad of [null, [], 1, { skill: 1 }, { skills: '1' }, { skills: null }]) assert.equal(normalizeVariability(bad), null, JSON.stringify(bad));
  assert.equal(normalizeVariability(undefined), undefined);
  for (const own of [{}, { skills: 0 }, { attributes: .1, skills: .2, masteries: .3 }]) assert.deepEqual(read(recipeFormValues({ ...recipe, variabilityOverrides: own }).fields), own);
  // Abrir receita antiga no formulário não a converte: o campo continua ausente, e não vazio.
  const legacy = recipeFormValues(recipe).fields;
  assert.equal(read(legacy), undefined); assert.equal(legacy.variabilityMode, 'legacy');
  assert.equal(read({ ...legacy, 'variability-attributes': '0.5' }), null);
  assert.equal(recipeFormValues({ ...recipe, variabilityOverrides: {} }).fields.variabilityMode, 'own');
  // Converter parte do que a receita antiga já usava.
  assert.deepEqual(all({ ...recipe, variabilityOverrides: convertedVariability }), all(recipe));
  assert.equal(variabilityText({ ...recipe, variabilityOverrides: { masteries: 0, skills: .5 } }), '0,25 (perícias 0,5, maestrias 0)');
  assert.equal(variabilityText(recipe), '0,25 só nos atributos, como nas receitas antigas');
  assert.equal(variabilityText({ ...recipe, variabilityOverrides: {} }), '0,25');
});

test('template portátil leva o campo, e biblioteca não confunde ausente com vazio', () => {
  const preview = { ...recipe, campaignRevision: 1, seed: '1', recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, candidates: [], pending: [], masteryStatus: 'conventional_only' };
  assert.ok(!('variabilityOverrides' in parseQuickTemplate(exportQuickTemplate(preview))));
  const own = parseQuickTemplate(exportQuickTemplate({ ...preview, variabilityOverrides: { skills: 0 } }));
  assert.deepEqual(own.variabilityOverrides, { skills: 0 });
  assert.deepEqual(quickTemplateRequest(own, '1', 1, 1).variabilityOverrides, { skills: 0 });
  assert.equal(parseQuickTemplate(JSON.stringify({ ...own, variabilityOverrides: { skills: 2 } })), null);
  const part = variabilityOverrides => JSON.stringify(partValue({ ...recipe, variabilityOverrides }, 'variability'));
  assert.equal(new Set([part(undefined), part({}), part({ skills: 0 }), part({ masteries: 0 })]).size, 4);
});

test('regenerar uma etapa sem variabilidade é recusado antes do pedido', () => {
  const candidate = { slot: 0, attributes: [], skills: [], masteries: [] };
  const preview = own => ({ ...recipe, candidates: [candidate], masteryStatus: 'conventional_only', variabilityOverrides: own });
  const rows = [{ slot: 0, selected: true, favorite: false, discarded: false }];
  const ask = (own, skills, attributes, masteries) => stageSeeds(preview(own), rows, '2', skills, attributes, [], [], [], masteries);
  assert.equal(ask({ attributes: 0 }, false, true, false), null); assert.equal(ask({ skills: 0 }, true, false, false), null); assert.equal(ask({ masteries: 0 }, false, false, true), null);
  assert.ok(ask({ attributes: 0, masteries: 0 }, true, false, false)); assert.ok(ask(undefined, true, true, true));
});
