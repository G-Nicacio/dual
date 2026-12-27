import test from 'node:test';
import assert from 'node:assert/strict';
import { applyCharacter, characterOffers, originOf, readRecipeForm } from '../src/characterRecipe.ts';

const skills = { athletics: 'Atletismo', stealth: 'Furtividade', perception: 'Percepção' };
const names = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
const own = (extra = {}, secrets = {}) => ({ secrets: { potential: 1.5, energyStock: 12000, access: null, ...secrets }, historicalClass: 0, racialIdentity: { origin: 0, nature: 0, stage: null, source: 'x' }, ...extra });
const sheet = (extra = {}) => ({ level: 2, attributes: [40, 20, 10, 10.5, 10, 10].map((base, kind) => ({ kind, base, effective: base + 99, modifier: 1 })),
  investments: [30, 10, 0, 0, 0, 0].map((investedPoints, kind) => ({ kind, investedPoints })), skills: [{ id: 'athletics', points: 6, externalBonus: 9 }, { id: 'stealth', points: 0, externalBonus: 2 }],
  masteries: [{ groupId: 'polearms', rank: 2, purchasedPoints: 2 }, { groupId: 'bows', rank: 1, purchasedPoints: 0 }, { groupId: 'vox', rank: 3, purchasedPoints: 3 }], private: own(), ...extra });
const form = { level: 1, potential: 1, energyStock: 10000, variability: 0.25, specialization: 0, primary: [], secondary: [] };
const take = (choices, current = form, from = sheet()) => applyCharacter(current, from, choices, skills);

test('só muda o que foi escolhido, e escolher nada não é uma receita', () => {
  assert.ok('error' in take({})); assert.ok('error' in take({ level: 'keep' }));
  assert.deepEqual(take({ level: 'fix' }).recipe, { ...form, level: 2 });
  assert.deepEqual(take({ potential: 'fix', energyStock: 'fix' }).recipe, { ...form, potential: 1.5, energyStock: 12000 });
});
test('fixar troca o sorteio daquela parte e só dela', () => {
  const drawn = { ...form, genetics: { potentialChoices: [{ potential: 1, weight: 1 }, { potential: 2, weight: 1 }], stockRange: { minimum: 1, maximum: 5 } }, levelChoices: [{ level: 1, weight: 1 }, { level: 2, weight: 1 }] };
  assert.deepEqual(take({ potential: 'fix' }, drawn).recipe.genetics, { stockRange: { minimum: 1, maximum: 5 } });
  assert.deepEqual(take({ energyStock: 'fix' }, drawn).recipe.genetics, { potentialChoices: drawn.genetics.potentialChoices });
  assert.equal(take({ level: 'fix' }, drawn).recipe.levelChoices, undefined);
  assert.ok(take({ potential: 'fix' }, drawn).recipe.levelChoices);
});
test('atributo e perícia: fixar é o valor base, preferência é o ponto gasto, sortear apaga o que havia', () => {
  assert.deepEqual(take({ 'attribute-0': 'fix', 'attribute-1': 'prefer', 'skill-athletics': 'prefer', 'skill-stealth': 'fix' }).recipe.limits,
    { attributes: [{ kind: 0, minimum: 40, maximum: 40 }, { kind: 1, weight: 10 }], skills: [{ id: 'athletics', weight: 6 }, { id: 'stealth', minimum: 0, maximum: 0 }] });
  const limited = { ...form, skillPriorities: ['athletics', 'perception'], limits: { attributes: [{ kind: 0, maximum: 15 }, { kind: 5, minimum: 12 }] } };
  const free = take({ 'attribute-0': 'draw', 'skill-athletics': 'draw' }, limited).recipe;
  assert.deepEqual([free.limits, free.skillPriorities], [{ attributes: [{ kind: 5, minimum: 12 }] }, ['perception']]);
  // Peso e prioridade na mesma perícia não têm leitura única: a escolha tira a prioridade antiga.
  assert.deepEqual(take({ 'skill-athletics': 'prefer' }, limited).recipe.skillPriorities, ['perception']);
  // Perícia que a ficha nem lista tem zero ponto.
  assert.deepEqual(take({ 'skill-perception': 'fix' }).recipe.limits.skills, [{ id: 'perception', minimum: 0, maximum: 0 }]);
});
test('o que a ficha não sustenta não é oferecido nem aceito', () => {
  const offers = characterOffers(sheet(), names, skills);
  assert.deepEqual(offers.attributes[2].options, ['keep', 'fix', 'draw']); assert.deepEqual(offers.attributes[3].options, ['keep', 'draw']);
  assert.deepEqual(offers.skills[1].options, ['keep', 'fix', 'draw']);
  for (const wrong of [{ 'attribute-2': 'prefer' }, { 'attribute-3': 'fix' }, { 'skill-stealth': 'prefer' }, { level: 'draw' }, { nada: 'fix' }]) assert.ok('error' in take(wrong), JSON.stringify(wrong));
  const unknown = sheet({ private: own({}, { energyStock: null }) });
  assert.ok('error' in take({ energyStock: 'fix' }, form, unknown)); assert.match(characterOffers(unknown, names, skills).general[3].why, /não está registrado/);
});
test('cada maestria é fixada no posto exato, posta em faixa, preferida ou solta', () => {
  assert.deepEqual(take({ 'mastery-polearms': 'prefer' }).recipe.masteryPriorities, ['polearms']);
  assert.equal(take({ 'mastery-bows': 'draw' }, { ...form, masteryPriorities: ['bows'] }).recipe.masteryPriorities, undefined);
  // Fixar é o posto final, com o que foi aprendido: a escolha troca a prioridade antiga.
  const fixed = take({ 'mastery-bows': 'fix', 'mastery-polearms': 'range', 'mastery-blunt': 'fix', 'mastery-vox': 'fix' }, { ...form, masteryPriorities: ['bows', 'shields'], limits: { masteries: [{ id: 'flexible', weight: 3 }] } }).recipe;
  assert.deepEqual([fixed.masteryPriorities, fixed.limits], [['shields'], { masteries: [{ id: 'blunt', weight: 1, minimum: 0, maximum: 0 }, { id: 'bows', weight: 1, minimum: 1, maximum: 1 }, { id: 'flexible', weight: 3 }, { id: 'polearms', weight: 1, minimum: 2, maximum: 5 }], voxRank: 3 }]);
  const ranged = maximum => applyCharacter(form, sheet(), { 'mastery-polearms': 'range' }, skills, { 'mastery-polearms': { minimum: 3, maximum } });
  assert.deepEqual(ranged(4).recipe.limits.masteries, [{ id: 'polearms', weight: 1, minimum: 3, maximum: 4 }]); assert.match(ranged(2).error, /mínimo passa do máximo/);
  for (const wrong of [{ 'mastery-blunt': 'prefer' }, { 'mastery-vox': 'prefer' }, { 'mastery-racial-strahl': 'fix' }]) assert.ok('error' in take(wrong));
  assert.match(characterOffers(sheet(), names, skills).masteries.find(item => item.label === 'Arcos').value, /posto 1, sendo 1 de aprendizado/);
});
test('posto racial só vai com origem que o alcança, e supõe um papel', () => {
  const demon = sheet({ masteries: [{ groupId: 'racial-strahl', rank: 4, purchasedPoints: 4 }], private: own({ racialIdentity: { origin: 2, nature: 1, stage: null }, historicalClass: 1 }) });
  assert.match(take({ 'mastery-racial-strahl': 'fix' }, form, demon).error, /Strahl não cabe na origem/);
  const limits = { masteries: [{ id: 'racial-strahl', weight: 1, minimum: 4, maximum: 4 }] };
  assert.deepEqual(take({ origin: 'fix', 'mastery-racial-strahl': 'fix' }, form, demon).recipe.limits, { ...limits, role: 0 });
  assert.deepEqual(take({ origin: 'fix', 'mastery-racial-strahl': 'fix' }, { ...form, limits: { role: 2 } }, demon).recipe.limits, { ...limits, role: 2 });
});
test('origem ausente não vira Humano, e o que a receita não representa é recusado', () => {
  const origin = (racialIdentity, historicalClass = 0) => originOf(sheet({ private: own({ racialIdentity, historicalClass }) }));
  assert.deepEqual(origin({ origin: 0, nature: 0, stage: null }), { preset: undefined });
  assert.deepEqual(origin({ origin: 1, nature: 1, stage: 3 }), { preset: 'hybrid-demonic-acceptance-empty' });
  assert.deepEqual(origin({ origin: 1, nature: 2, stage: 0 }), { preset: 'hybrid-divine-unawareness' });
  assert.deepEqual(origin({ origin: 2, nature: 1, stage: null }, 1), { preset: 'pure-demon' });
  assert.deepEqual(origin({ origin: 3, nature: 2, stage: null }, 1), { preset: 'pure-goddess' });
  for (const [identity, kind] of [[null, 0], [{ origin: null }, 0], [{ origin: 0 }, null], [{ origin: 0 }, undefined], [{ origin: 0 }, 1], [{ origin: 1, nature: 1, stage: null }, 0], [{ origin: 1, nature: null, stage: 2 }, 0],
    [{ origin: 1, nature: 0, stage: 2 }, 0], [{ origin: 1, nature: 1, stage: 2 }, 1], [{ origin: 2, nature: 1 }, 0], [{ origin: 4 }, 1]]) assert.equal(typeof originOf(sheet({ private: own({ racialIdentity: identity, historicalClass: kind }) })), 'string', JSON.stringify([identity, kind]));
  assert.equal(take({ origin: 'fix' }, { ...form, originPreset: 'pure-demon' }).recipe.originPreset, undefined);
});
test('conflito com a especialização e nível fora da origem são recusados, sem escolher pelo mestre', () => {
  const special = { ...form, specialization: 50, primary: [0, 1], secondary: [2, 3] };
  assert.match(take({ 'attribute-0': 'prefer' }, special).error, /especialização/);
  assert.equal(take({ 'attribute-0': 'fix' }, special).recipe.specialization, 50);
  assert.match(take({ level: 'fix' }, form, sheet({ level: 7 })).error, /até o nível 4/);
  assert.match(take({ level: 'fix' }, { ...form, originPreset: 'pure-demon' }, sheet({ level: 7 })).error, /até o nível 6/);
});
test('o formulário é lido como está, e campo inválido não vira zero', () => {
  const data = values => { const all = { potential: '1', energyStock: '10000', variability: '0.25', ...values };
    return { get: name => all[name] ?? null, getAll: name => all[name] === undefined ? [] : [all[name]] }; };
  assert.deepEqual(readRecipeForm(data({}), 1, 0), { ...form, variabilityOverrides: {} });
  assert.deepEqual(readRecipeForm(data({ primary1: '0', primary2: '1', secondary1: '2', secondary2: '3', skillPriority: 'stealth', 'limit-attribute-5-min': '12' }), 1, 50, 'pure-demon'),
    { ...form, variabilityOverrides: {}, specialization: 50, primary: [0, 1], secondary: [2, 3], skillPriorities: ['stealth'], limits: { attributes: [{ kind: 5, minimum: 12 }] }, originPreset: 'pure-demon' });
  for (const wrong of [{ potential: '' }, { levelChoices: 'x' }, { 'limit-attribute-0-min': '-1' }, { stockMinimum: '5' }, { 'variability-skills': '2' }]) assert.equal(readRecipeForm(data(wrong), 1, 0), null, JSON.stringify(wrong));
});
test('a classe é a que o servidor projetou: Avatar, Primeiro Eco, acesso e nível não a mudam', () => {
  const none = { innate: false, relic: false, otherSupernatural: false, firstEcho: false, avatar: false };
  const origin = (racialIdentity, historicalClass, access, level = 2) => originOf(sheet({ level, private: own({ racialIdentity, historicalClass }, { access }) }));
  const human = { origin: 0, nature: 0, stage: null }, hybrid = { origin: 1, nature: 1, stage: 2 };
  for (const access of [null, none, { ...none, avatar: true }, { ...none, firstEcho: true }, { ...none, avatar: true, firstEcho: true }]) for (const level of [2, 6]) {
    assert.deepEqual(origin(human, 0, access, level), { preset: undefined });
    assert.deepEqual(origin(hybrid, 0, access, level), { preset: 'hybrid-demonic-coexistence' });
    // Marcial com Avatar ou Eco não vira origem pura; Sobrenatural histórico sem acesso continua Sobrenatural.
    assert.equal(typeof origin({ origin: 2, nature: 1, stage: null }, 0, access, level), 'string');
    for (const identity of [human, hybrid]) assert.match(origin(identity, 1, access, level), /Sobrenatural não tem origem/);
    assert.match(origin(human, null, access, level), /classe não está registrada/);
  }
});
