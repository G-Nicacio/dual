import assert from 'node:assert/strict';
import { readFileSync, writeFileSync } from 'node:fs';
import process from 'node:process';
import test from 'node:test';
import { URL } from 'node:url';
import { applyArchetypes, archetypeOf, archetypes } from '../src/archetypes.ts';
import { conventionalMasteries } from '../src/generationReview.ts';
import { starterIds, starterName, starterRecipe } from '../src/starterTemplates.ts';
import { recipeFormValues, toQuickTemplate } from '../src/templateLibrary.ts';

const skillIds = ['athletics', 'acrobatics', 'stealth', 'sleight-of-hand', 'reflexes', 'instinct', 'perception', 'investigation', 'insight', 'medicine', 'knowledge', 'manipulation', 'persuasion', 'deception', 'intimidation', 'performance'];
const masteryIds = Object.keys(conventionalMasteries);
const form = { level: 4, potential: 1, energyStock: 10000, variability: .25, variabilityOverrides: { skills: 1 }, specialization: 0, primary: [], secondary: [] };
const attributes = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const use = (id, current = form) => starterRecipe(id, current, skillIds, masteryIds, attributes).recipe;

test('D09-159: quinze iniciais, um por arquétipo, todos aceitos como template', () => {
  assert.deepEqual(starterIds.map(starterName), ['Generalista', 'Brutamontes', 'Duelista', 'Assassino', 'Tanque', 'Protetor', 'Atirador', 'Pugilista', 'Escaramuçador', 'Controlador', 'Conjurador', 'Artilheiro', 'Suporte', 'Investigador', 'Social']);
  for (const id of starterIds) {
    const recipe = use(id);
    assert.ok(toQuickTemplate(recipe), id);
    assert.equal(archetypeOf(recipe), archetypes[id].strength ? archetypes[id].label : undefined);
    assert.deepEqual([recipe.variability, recipe.variabilityOverrides, recipe.optimization], [.25, { skills: 1 }, { quality: 60, coherence: 50 }]);
    // Sem âncora: nem ataque nem maestria obrigatórios.
    const { fields } = recipeFormValues(recipe);
    assert.deepEqual([fields.smartAttribute, fields.smartMastery, fields.smartEffort], ['', '', 'quick']);
  }
});

test('D09-159: o inicial é igual ao arquétipo aplicado à mão com os mesmos valores', () => {
  for (const id of starterIds) {
    const byHand = applyArchetypes({ ...form, optimization: { quality: 60, coherence: 50 } }, [{ id, weight: 1 }], skillIds, masteryIds).recipe;
    assert.deepEqual(use(id), byHand);
  }
});

test('D09-159: nível, Potencial, estoque, sorteios, origem e limites do formulário passam sem mudança', () => {
  const outside = { level: 2, potential: 3, energyStock: 7000, levelChoices: [{ level: 2, weight: 1 }, { level: 4, weight: 3 }], originPreset: 'hybrid-demonic-unawareness', extremeChance: 5,
    genetics: { potentialChoices: [{ potential: 1, weight: 1 }, { potential: 3, weight: 1 }], stockRange: { minimum: 5000, maximum: 8000, mode: 7000 } } };
  const limits = { attributes: [{ kind: 0, minimum: 12 }], skills: [{ id: 'athletics', excluded: true }, { id: 'medicine', minimum: 1, maximum: 3 }], secondary: { percent: 10, skillPoints: 2 } };
  const before = JSON.stringify({ ...form, ...outside, limits });
  const current = JSON.parse(before);
  for (const id of starterIds) {
    const recipe = use(id, current);
    for (const key of Object.keys(outside)) assert.deepEqual(recipe[key], outside[key], `${id} ${key}`);
    const bounds = limit => Object.fromEntries(Object.entries(limit).filter(([key]) => key !== 'weight'));
    assert.deepEqual(recipe.limits.attributes.map(bounds).filter(limit => Object.keys(limit).length > 1), limits.attributes);
    assert.deepEqual(recipe.limits.skills.map(bounds).filter(limit => Object.keys(limit).length > 1), limits.skills);
    assert.deepEqual(recipe.limits.secondary, limits.secondary);
    assert.ok(!(recipe.skillPriorities ?? []).includes('athletics'));
  }
  assert.equal(JSON.stringify(current), before);
});

test('D09-159: formulário que não vale para template é recusado sem mudar nada', () => {
  assert.match(starterRecipe('tank', { ...form, level: 99 }, skillIds, masteryIds, attributes).error, /não vale para um template/);
});

test('D09-159: âncora e focos só medem, são trocados e a tela diz quais', () => {
  const asked = { ...form, optimization: { quality: 80, coherence: 10, attribute: 3, mastery: 'bows', focus: { attack: 3, endurance: 1, energy: 1, mobility: 1, skills: 1 } } };
  const result = starterRecipe('duelist', asked, skillIds, masteryIds, attributes);
  assert.deepEqual(result.replaced, ['ataque medido com PRE', 'maestria medida Arcos', 'focos da avaliação']);
  assert.deepEqual(result.recipe.optimization, { quality: 60, coherence: 50 });
  for (const current of [form, { ...form, optimization: { quality: 80, coherence: 10 } }]) assert.deepEqual(starterRecipe('duelist', current, skillIds, masteryIds, attributes).replaced, []);
});

// O motor lê este arquivo e gera com ele: a tela e o servidor provam as mesmas quinze receitas. Para refazer, rode com UPDATE_STARTERS=1.
test('D09-159: o arquivo lido pelos testes do motor é o que a tela usa', () => {
  const file = new URL('../../Dualidade.Tests/starter-templates.json', import.meta.url);
  const text = `${JSON.stringify(starterIds.map(id => ({ id, name: starterName(id), recipe: use(id) })), null, 2)}\n`;
  if (process.env.UPDATE_STARTERS) writeFileSync(file, text);
  assert.equal(readFileSync(file, 'utf8').replaceAll('\r\n', '\n'), text);
});
