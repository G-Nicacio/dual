import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { URL } from 'node:url';
import { applyArchetypes, archetypeOf, archetypes, archetypeProblem, ownArchetype } from '../src/archetypes.ts';
import { conventionalMasteries, normalizeQuickLimits } from '../src/generationReview.ts';
import { recipeFormValues } from '../src/templateLibrary.ts';

const skillIds = ['athletics', 'acrobatics', 'stealth', 'sleight-of-hand', 'reflexes', 'instinct', 'perception', 'investigation', 'insight', 'medicine', 'knowledge', 'manipulation', 'persuasion', 'deception', 'intimidation', 'performance'];
const masteryIds = Object.keys(conventionalMasteries);
const base = { level: 1, potential: 1, energyStock: 10000, variability: .25, specialization: 100, primary: [0, 1], secondary: [2, 3], skillPriorities: ['medicine'], masteryPriorities: ['bows'] };
const apply = (parts, current = base) => applyArchetypes(current, parts, skillIds, masteryIds);
const one = id => apply([{ id, weight: 1 }]).recipe;

test('D09-029: os quinze presets são os da tabela aprovada', () => {
  const kinds = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'], names = list => list.map(kind => kinds[kind]).join(' ');
  assert.deepEqual(Object.values(archetypes).map(item => [item.label, names(item.primary), names(item.secondary), item.strength]), [
    ['Generalista', '', '', 0], ['Brutamontes', 'FOR CON', 'VEL VON', 75], ['Duelista', 'VEL PRE', 'FOR CON', 50], ['Assassino', 'VEL PRE', 'FOR INT', 75],
    ['Tanque', 'CON VON', 'FOR PRE', 75], ['Protetor', 'CON PRE', 'FOR VON', 50], ['Atirador', 'PRE VEL', 'INT CON', 75], ['Pugilista', 'FOR VEL', 'CON PRE', 50],
    ['Escaramuçador', 'VEL CON', 'PRE FOR', 50], ['Controlador', 'INT VON', 'PRE VEL', 50], ['Conjurador', 'VON INT', 'CON PRE', 75], ['Artilheiro', 'INT PRE', 'VON CON', 50],
    ['Suporte', 'INT VON', 'CON PRE', 50], ['Investigador', 'INT PRE', 'VEL VON', 50], ['Social', 'INT VON', 'PRE VEL', 75]]);
  // Todo id citado existe no catálogo do motor.
  const engine = readFileSync(new URL('../../Dualidade.Rules/SheetCatalog.cs', import.meta.url), 'utf8');
  for (const item of Object.values(archetypes)) {
    for (const id of [...item.skills, ...(item.lesserSkills ?? []), ...item.masteries, ...(item.lesserMasteries ?? [])]) assert.ok(engine.includes(`"${id}"`), id);
    assert.equal(new Set([...item.primary, ...item.secondary]).size, item.strength ? 4 : 0);
  }
  for (const id of ['controller', 'caster', 'support', 'investigator', 'social', 'generalist']) assert.deepEqual(archetypes[id].masteries, []);
});

test('D09-029: usar um arquétipo troca só as preferências e respeita o que o mestre limitou', () => {
  const limits = { attributes: [{ kind: 0, minimum: 12, weight: 9 }], skills: [{ id: 'athletics', excluded: true }, { id: 'medicine', maximum: 3 }], masteries: [{ id: 'flexible', weight: 7 }] };
  const { recipe, kept } = apply([{ id: 'tank', weight: 1 }], { ...base, specialization: 0, primary: [], secondary: [], skillPriorities: undefined, limits, genetics: { stockRange: { minimum: 1, maximum: 2 } } });
  assert.deepEqual(kept, ['athletics']);
  assert.deepEqual([recipe.specialization, recipe.primary, recipe.secondary], [75, [2, 5], [0, 3]]);
  assert.deepEqual(recipe.skillPriorities, ['instinct', 'intimidation']); assert.deepEqual(recipe.masteryPriorities, ['shields']);
  assert.deepEqual(recipe.limits, { attributes: [{ kind: 0, minimum: 12 }], skills: [{ id: 'athletics', excluded: true }, { id: 'medicine', maximum: 3 }], masteries: [{ id: 'blunt', weight: 2 }], role: 2 });
  assert.deepEqual(recipe.genetics, { stockRange: { minimum: 1, maximum: 2 } });
  const plain = one('generalist');
  assert.deepEqual([plain.specialization, plain.primary, plain.skillPriorities, plain.masteryPriorities, plain.limits], [0, [], undefined, undefined, { attributes: [0, 1, 2, 3, 4, 5].map(kind => ({ kind, weight: 1 })), role: 0 }]);
  assert.equal(recipeFormValues(one('tank')).fields['limit-mastery-blunt-weight'], '2');
});

test('D09-029: cada arquétipo é reconhecido, e ajuste à mão perde o nome', () => {
  for (const [id, item] of Object.entries(archetypes)) assert.equal(archetypeOf(one(id)), item.strength ? item.label : undefined);
  const tank = one('tank');
  for (const change of [{ specialization: 50 }, { masteryPriorities: ['shields', 'bows'] }, { skillPriorities: [] }, { limits: undefined }, { primary: [2, 4] }]) assert.equal(archetypeOf({ ...tank, ...change }), undefined);
});

test('D09-048: Generalista prefere o equilíbrio, mas não apaga a chance de especialização extrema', () => {
  const daring = { ...base, extremeChance: 5 };
  for (const parts of [[{ id: 'generalist', weight: 1 }], [{ id: 'tank', weight: 1 }], [{ id: 'generalist', weight: 1 }, { id: 'tank', weight: 1 }]])
    assert.equal(applyArchetypes(daring, parts, skillIds, masteryIds).recipe.extremeChance, 5);
  // Receita que não autorizava continua sem autorizar.
  assert.equal(applyArchetypes(base, [{ id: 'generalist', weight: 1 }], skillIds, masteryIds).recipe.extremeChance, undefined);
});

test('D09-030: a mistura soma preferências em um orçamento só', () => {
  const weights = recipe => recipe.limits.attributes.map(item => item.weight);
  const share = list => list.map(value => value / list.reduce((sum, item) => sum + item, 0));
  const near = (a, b) => a.forEach((value, i) => assert.ok(Math.abs(value - b[i]) < 1e-12, `${a} ${b}`));
  // Tanque FOR .125 VEL .05 CON .325 PRE .125 INT .05 VON .325; Duelista FOR .145 VEL .275 CON .145 PRE .275 INT .08 VON .08.
  const mixed = apply([{ id: 'tank', weight: 3 }, { id: 'duelist', weight: 1 }]).recipe;
  near(share(weights(mixed)), [.125, .05, .325, .125, .05, .325].map((value, i) => (3 * value + [.145, .275, .145, .275, .08, .08][i]) / 4));
  assert.equal(mixed.specialization, 0); assert.equal(mixed.skillPriorities, undefined);
  const mastery = Object.fromEntries(mixed.limits.masteries.map(item => [item.id, item.weight]));
  assert.deepEqual([mastery.shields, mastery.blunt, mastery['long-blades'], mastery.bows], [13, 7, 7, 4]);
  // Com o Generalista, a mistura só suaviza; dobrar os pesos não muda nada.
  near(share(weights(apply([{ id: 'generalist', weight: 1 }, { id: 'tank', weight: 1 }]).recipe)), [.125, .05, .325, .125, .05, .325].map(value => (value + 1 / 6) / 2));
  assert.deepEqual(apply([{ id: 'tank', weight: 6 }, { id: 'duelist', weight: 2 }]), apply([{ id: 'tank', weight: 3 }, { id: 'duelist', weight: 1 }]));
  // Dois sem preferência de maestria não inventam peso.
  assert.equal(apply([{ id: 'caster', weight: 1 }, { id: 'social', weight: 1 }]).recipe.limits.masteries, undefined);
});

test('D09-030: mistura vazia, repetida, grande demais ou com peso inválido é recusada', () => {
  for (const parts of [[], [{ id: 'tank', weight: 1 }, { id: 'tank', weight: 1 }], ['tank', 'duelist', 'brute', 'caster'].map(id => ({ id, weight: 1 }))]) assert.ok('error' in apply(parts));
  for (const weight of [0, -1, 1.5, 101, NaN]) assert.ok('error' in apply([{ id: 'tank', weight }, { id: 'duelist', weight: 1 }]));
});

test('peso de maestria é inteiro, conhecido, único e não se soma à prioridade', () => {
  assert.deepEqual(normalizeQuickLimits({ masteries: [{ id: 'shields', weight: 2 }, { id: 'blunt', weight: 1 }] }), { masteries: [{ id: 'blunt', weight: 1 }, { id: 'shields', weight: 2 }] });
  for (const bad of [[{ id: 'vox', weight: 1 }], [{ id: 'blunt' }], [{ id: 'blunt', weight: 0 }], [{ id: 'blunt', weight: 1.5 }], [{ id: 'blunt', weight: 1, minimum: 6 }], [{ id: 'blunt', weight: 1, minimum: 3, maximum: 2 }], [{ id: 'racial-strahl', weight: 1, minimum: 2, maximum: 2 }], [{ id: 'blunt', weight: 1 }, { id: 'blunt', weight: 2 }]])
    assert.equal(normalizeQuickLimits({ masteries: bad }), null);
  assert.equal(normalizeQuickLimits({ masteries: [{ id: 'blunt', weight: 1 }] }, [], ['blunt']), null);
  // Racial só com papel e posto exato.
  const racial = { role: 1, masteries: [{ id: 'racial-strahl', weight: 1, minimum: 2, maximum: 2 }] };
  assert.deepEqual(normalizeQuickLimits(racial), racial);
  assert.equal(normalizeQuickLimits({ ...racial, masteries: [{ ...racial.masteries[0], maximum: 3 }] }), null);
  for (const role of [-1, 8, 1.5, '1']) assert.equal(normalizeQuickLimits({ role }), null);
});

test('o arquétipo escolhe o papel, a mistura segue o maior peso e a faixa de maestria do mestre fica', () => {
  assert.deepEqual(Object.keys(archetypes).map(id => one(id).limits.role), [0, 5, 5, 5, 2, 3, 1, 5, 6, 4, 1, 1, 7, 0, 0]);
  assert.equal(apply([{ id: 'tank', weight: 1 }, { id: 'marksman', weight: 2 }]).recipe.limits.role, 1); assert.equal(apply([{ id: 'support', weight: 1 }, { id: 'marksman', weight: 1 }]).recipe.limits.role, 7);
  const { recipe } = apply([{ id: 'tank', weight: 1 }], { ...base, limits: { masteries: [{ id: 'shields', weight: 1, minimum: 4, maximum: 4 }, { id: 'bows', weight: 9 }] } });
  assert.deepEqual([recipe.masteryPriorities, recipe.limits.masteries], [undefined, [{ id: 'blunt', weight: 2 }, { id: 'shields', weight: 1, minimum: 4, maximum: 4 }]]);
});

test('arquétipo próprio usa a mesma conta dos quinze, sozinho e em mistura', () => {
  const { label, ...copy } = archetypes.protector; delete copy.note; const own = { 'x:1': ownArchetype({ ...copy, primary: [...copy.primary], secondary: [...copy.secondary], skills: [...copy.skills], masteries: [...copy.masteries], lesserSkills: [...copy.lesserSkills] }, `${label} da casa`) };
  const using = parts => applyArchetypes(base, parts, skillIds, masteryIds, own).recipe;
  // Arquétipo próprio não diz papel: fica o do formulário.
  const { role, ...limits } = apply([{ id: 'protector', weight: 1 }]).recipe.limits; assert.equal(role, 3);
  assert.deepEqual(using([{ id: 'x:1', weight: 1 }]), { ...apply([{ id: 'protector', weight: 1 }]).recipe, limits });
  const mixed = apply([{ id: 'protector', weight: 2 }, { id: 'duelist', weight: 1 }]).recipe; delete mixed.limits.role;
  assert.deepEqual(using([{ id: 'x:1', weight: 2 }, { id: 'duelist', weight: 1 }]), mixed);
  assert.ok('error' in applyArchetypes(base, [{ id: 'x:1', weight: 1 }], skillIds, masteryIds)); assert.ok('error' in applyArchetypes(base, [{ id: 'toString', weight: 1 }], skillIds, masteryIds, own));
});
test('arquétipo próprio incompleto, repetido ou vazio é recusado antes de salvar', () => {
  const good = { strength: 50, primary: [0, 1], secondary: [2, 3], skills: [skillIds[0]], masteries: [] };
  assert.equal(archetypeProblem(good, skillIds, masteryIds), '');
  for (const wrong of [{ strength: 60 }, { primary: [0] }, { primary: [0, NaN] }, { secondary: [1, 3] }, { skills: ['x'] }, { lesserSkills: [skillIds[0]] }, { lesserMasteries: [] }, { strength: 0 }, { strength: 0, primary: [], secondary: [], skills: [] }]) assert.notEqual(archetypeProblem({ ...good, ...wrong }, skillIds, masteryIds), '', JSON.stringify(wrong));
  assert.equal(archetypeProblem({ strength: 0, primary: [], secondary: [], skills: [skillIds[0]], masteries: [] }, skillIds, masteryIds), '');
});
