import test from 'node:test';
import assert from 'node:assert/strict';
import { checkTemplate, partNames, partText, planParts, rebase, recipeFormValues, toQuickTemplate } from '../src/templateLibrary.ts';
import { parseGeneticsForm, parseLevelsForm, parseLimitsForm } from '../src/generationReview.ts';

const base = { level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
const full = { ...base, level: 3, skillPriorities: ['athletics', 'stealth'], masteryPriorities: ['polearms'], originPreset: 'hybrid-demonic-unawareness',
  genetics: { potentialChoices: [{ potential: .5, weight: 3 }, { potential: 2, weight: 1 }], stockRange: { minimum: 500, maximum: 1500 } },
  limits: { attributes: [{ kind: 0, minimum: 12, weight: 3 }, { kind: 1, maximum: 30 }], skills: [{ id: 'medicine', excluded: true }, { id: 'performance', minimum: 1, maximum: 4 }] },
  levelChoices: [{ level: 2, weight: 5 }, { level: 4, weight: 1 }] };
const pin = (templateId, revision = 1) => ({ templateId, revision });
const item = (recipe, own, parents) => ({ ...pin('child'), latestRevision: 1, name: 'Filho', parents, own, recipe, sources: Object.fromEntries(partNames.map(part => [part, pin('child')])) });
const from = plan => Object.fromEntries(plan.map(row => [row.part, row.from]));

test('without a base every part belongs to the template', () => {
  assert.ok(planParts(full, []).every(row => row.from === 'own'));
  assert.deepEqual(planParts(full, []).map(row => row.part), partNames);
});

test('equal parts are inherited, different ones are own, and bases that disagree are never settled silently', () => {
  assert.deepEqual(Object.entries(from(planParts({ ...base, variability: .5 }, [base]))).filter(([, value]) => value !== 'base'), [['variability', 'own']]);
  const plan = from(planParts(base, [base, { ...base, level: 4 }]));
  assert.equal(plan.level, 'conflict');
  assert.equal(plan.potential, 'base');
  // Potencial e estoque moram na mesma genética, mas são partes separadas.
  const genetics = from(planParts({ ...base, genetics: { stockRange: { minimum: 1, maximum: 2 } } }, [base]));
  assert.deepEqual([genetics.potential, genetics.energyStock], ['base', 'own']);
});

test('new base versions change only what is inherited, and report exactly what changes', () => {
  const child = item({ ...base, variability: .5 }, ['variability'], [{ ...pin('base'), name: 'Base', latestRevision: 2 }]);
  const next = rebase(child, [{ ...full, variability: .9, limits: undefined }]);
  assert.equal(next.recipe.variability, .5);
  assert.equal(next.recipe.level, 3);
  assert.deepEqual(next.changed, ['origin', 'level', 'potential', 'energyStock', 'skillPriorities', 'masteryPriorities']);
  assert.deepEqual(rebase(child, [base]).changed, []);
  assert.deepEqual(rebase(child, [base, { ...base, level: 4, variability: .1 }]), { conflict: ['level'] });
  // Peso próprio herdado não convive com especialização própria: a combinação é recusada, não ajustada.
  const special = item({ ...base, specialization: 75, primary: [0, 1], secondary: [2, 3] }, ['specialization'], []);
  assert.equal(rebase(special, [{ ...base, limits: { attributes: [{ kind: 0, weight: 3 }] } }]), null);
  assert.equal(rebase({ ...child, recipe: undefined }, [base]), null);
});

test('the form gets back exactly the recipe, and nothing the template does not define', () => {
  const { fields, checked } = recipeFormValues(full);
  assert.deepEqual(parseGeneticsForm(fields.potentialChoices, fields.stockMinimum, fields.stockMaximum), full.genetics);
  assert.deepEqual(parseLevelsForm(fields.levelChoices), full.levelChoices);
  const value = name => name.endsWith('-excluded') ? checked.includes(`${name}=on`) ? 'on' : '' : fields[name] ?? '';
  assert.deepEqual(parseLimitsForm(value, full.skillPriorities), full.limits);
  assert.deepEqual(checked.filter(id => id.includes('Priority')), ['skillPriority=athletics', 'skillPriority=stealth', 'masteryPriority=polearms']);
  const blank = recipeFormValues(base);
  assert.deepEqual([blank.checked, blank.fields.levelChoices, blank.fields.potentialChoices, blank.fields.stockMinimum], [[], '', '', '']);
  assert.ok(!('seed' in fields) && !('quantity' in fields) && !('primary1' in fields));
  const { primary1, secondary2 } = recipeFormValues({ ...base, specialization: 75, primary: [1, 0], secondary: [3, 2] }).fields;
  assert.deepEqual([primary1, secondary2], ['1', '2']);
});

test('a template that fails the local check stays listed with a reason but cannot be used', () => {
  const good = item(full, partNames, []);
  assert.equal(checkTemplate(good), good);
  for (const broken of [{ ...good, recipe: { ...full, level: 9 } }, { ...good, recipe: { ...full, relicId: 'x' } }, { ...good, sources: undefined }, { ...good, recipe: undefined }]) {
    const checked = checkTemplate(broken);
    assert.equal(checked.recipe, undefined);
    assert.equal(checked.problem, 'template_revision_unreadable');
    assert.equal(checked.name, 'Filho');
  }
  assert.equal(checkTemplate({ ...good, recipe: undefined, problem: 'template_revision_unavailable' }).problem, 'template_revision_unavailable');
  assert.equal(toQuickTemplate({ ...base, originPreset: 'profane-authored' }), null);
});

test('text shows drawn values as drawn and absent ones as absent', () => {
  const text = (recipe, part) => partText(recipe, part, ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'], { athletics: 'Atletismo', stealth: 'Furtividade', medicine: 'Medicina', performance: 'Atuação' });
  assert.equal(text(full, 'level'), 'sorteado (N2 peso 5, N4 peso 1)');
  assert.equal(text(full, 'potential'), 'sorteado (0,5 peso 3, 2 peso 1)');
  assert.equal(text(full, 'energyStock'), 'sorteado de 500 a 1.500');
  assert.equal(text(full, 'limits'), 'FOR pelo menos 12, peso 3, VEL até 30, Medicina excluída, Atuação de 1 a 4');
  assert.deepEqual([text(base, 'limits'), text(base, 'skillPriorities'), text(base, 'origin'), text(base, 'specialization')], ['nenhum', 'nenhuma', 'Humano · Marcial', 'equilibrada']);
});
