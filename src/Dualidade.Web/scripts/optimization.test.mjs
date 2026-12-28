import test from 'node:test';
import assert from 'node:assert/strict';
import { effectRow, normalizeOptimization, optimizationFields, optimizationText, parseOptimizationForm, capabilityAnchors, respectsOptimization, setAnchor, weaponAnchor } from '../src/optimization.ts';
import { conventionalMasteries, exportQuickTemplate, initialReview, manualTransferPlan, parseQuickTemplate, quickTemplateRequest, respectsStageLocks, stageSeeds } from '../src/generationReview.ts';
import { partText, partValue, rebase, recipeFormValues } from '../src/templateLibrary.ts';

const masteries = Object.keys(conventionalMasteries);
const attributes = ['Força', 'Velocidade', 'Constituição', 'Precisão', 'Inteligência', 'Vontade'];
const form = values => name => values[name] ?? optimizationFields()[name] ?? '';
const parse = values => parseOptimizationForm(form(values), masteries);
const effect = { measure: 0, before: .05, after: .2, mirror: .1 };
const outcome = { status: 0, operations: 900, attribute: 1, mastery: 'bows', effects: [effect] };

test('em branco desliga, o padrão não enche a receita e valor fora da faixa é recusado', () => {
  assert.equal(parse({}), undefined);
  assert.deepEqual(parse({ smartQuality: '100' }), { quality: 100, coherence: 50 });
  assert.deepEqual(parse({ smartQuality: '0', smartCoherence: '0', smartEffort: 'careful', 'smartFocus-attack': '3', smartAttribute: '0', smartMastery: 'bows' }),
    { quality: 0, coherence: 0, careful: true, focus: { attack: 3, endurance: 1, energy: 1, mobility: 1, skills: 1 }, attribute: 0, mastery: 'bows' });
  const nothing = Object.fromEntries(['attack', 'endurance', 'energy', 'mobility', 'skills'].map(key => [`smartFocus-${key}`, '0']));
  for (const wrong of [{ smartQuality: '101' }, { smartQuality: '1.5' }, { smartCoherence: '' }, { 'smartFocus-energy': '11' }, nothing, { smartAttribute: '6' }, { smartMastery: 'vox' }])
    assert.equal(parse({ smartQuality: '50', ...wrong }), null, JSON.stringify(wrong));
  for (const wrong of [null, [], { quality: 50 }, { quality: 50, coherence: 50, extra: 1 }, { quality: 50, coherence: 50, focus: { attack: 1 } }]) assert.equal(normalizeOptimization(wrong, masteries), null);
});
test('o formulário devolve a mesma receita, com o atalho certo', () => {
  for (const own of [{ quality: 100, coherence: 50 }, { quality: 40, coherence: 5, careful: true, focus: { attack: 0, endurance: 9, energy: 1, mobility: 1, skills: 1 }, attribute: 5, mastery: 'shields' }])
    assert.deepEqual(parseOptimizationForm(name => optimizationFields(own)[name], masteries), own);
  assert.equal(optimizationFields().smartPreset, ''); assert.equal(optimizationFields({ quality: 100, coherence: 50 }).smartPreset, '100'); assert.equal(optimizationFields({ quality: 41, coherence: 50 }).smartPreset, 'own');
  assert.equal(optimizationText({ quality: 60, coherence: 50, attribute: 3, mastery: 'bows' }, attributes, conventionalMasteries), 'qualidade 60%, coerência 50%, busca rápida, ataque com Precisão, maestria Arcos');
});
test('o relato só vale com pedido, completo e com a âncora pedida', () => {
  const own = { quality: 50, coherence: 50 };
  assert.equal(respectsOptimization([{ optimization: outcome }], own), true); assert.equal(respectsOptimization([{}], undefined), true);
  assert.equal(respectsOptimization([{ optimization: outcome }], undefined), false); assert.equal(respectsOptimization([{}], own), false);
  assert.equal(respectsOptimization([{ optimization: outcome }], { ...own, attribute: 3 }), false); assert.equal(respectsOptimization([{ optimization: outcome }], { ...own, mastery: 'blunt' }), false);
  assert.equal(respectsOptimization([{ optimization: outcome }], { ...own, quality: 0 }), false);
  for (const wrong of [{ status: 3 }, { operations: 0 }, { effects: [] }, { effects: [effect, effect] }, { effects: [{ ...effect, measure: 9 }] }, { effects: [{ ...effect, mirror: 0 }] }])
    assert.equal(respectsOptimization([{ optimization: { ...outcome, ...wrong } }], own), false, JSON.stringify(wrong));
  assert.deepEqual(effectRow(effect), { name: 'Dano esperado por ataque', before: '0,5×', after: '2×', mirror: '1×' });
  assert.deepEqual(effectRow({ measure: 5, before: .4513, after: .5, mirror: .5 }), { name: 'Agir antes do espelho', before: '45,1%', after: '50%', mirror: '50%' });
  assert.equal(effectRow({ measure: 4, before: 12, after: 16, mirror: 14 }).after, '16 m');
});

const optimization = { quality: 100, coherence: 50 };
const row = { slot: 0, attributes: attributes.map((_, kind) => ({ kind, natural: 10, cost: 0, invested: 10, base: 20, modifier: 3 })),
  skills: ['athletics', 'acrobatics', 'stealth', 'sleight-of-hand', 'reflexes', 'instinct', 'perception', 'investigation', 'insight', 'medicine', 'knowledge', 'manipulation', 'persuasion', 'deception', 'intimidation', 'performance'].map((id, index) => ({ id, points: index < 9 ? 2 : 0 })),
  masteries: [{ id: 'bows', name: 'Arcos', rank: 2, purchasedPoints: 2, experience: 0 }], provisionalResources: {}, optimization: outcome };
const preview = { campaignRevision: 1, seed: '42', recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, level: 1, potential: 1, energyStock: 5, variability: .5, variabilityOverrides: {},
  budget: { attributes: 60, skills: 18, masteries: 2, talents: 4 }, candidates: [row], pending: [], specialization: 0, primary: [], secondary: [], masteryStatus: 'conventional_only', optimization };
const review = [{ ...initialReview(preview)[0], selected: true }];

test('sinergia só entra na receita quando pedida e recusa fora de 1 a 100', () => {
  const masteries = Object.keys(conventionalMasteries), own = { ...optimization, synergy: 40 };
  assert.deepEqual(normalizeOptimization(own, masteries), own);
  for (const synergy of [0, 101, 1.5, '40', null]) assert.equal(normalizeOptimization({ ...optimization, synergy }, masteries), null);
  const read = fields => parseOptimizationForm(name => fields[name] ?? '', masteries);
  assert.deepEqual(read(optimizationFields(own)), own); assert.deepEqual(read(optimizationFields(optimization)), optimization);
  assert.equal(read({ ...optimizationFields(own), smartSynergy: 'x' }), null);
  assert.match(optimizationText(own, attributes, conventionalMasteries), /sinergia entre talentos 40%/);
});
test('regenerar ou transferir uma parte segura as outras, para a nova busca não mexer nelas', () => {
  const [seed] = stageSeeds(preview, review, '7', false, false, [], [], [], true);
  assert.deepEqual([seed.attributesSeed, seed.skillsSeed, seed.masteriesSeed], ['42', '42', '7']);
  assert.deepEqual([seed.attributePins.length, seed.skillPins.length, seed.masteryPins], [6, 16, undefined]);
  assert.ok(seed.attributePins.every(pin => pin.invested === 10 && pin.origin === 1));
  const next = { ...preview, seedOverrides: [seed], candidates: [{ ...row, masteries: [{ ...row.masteries[0], id: 'blunt', name: 'Contundentes' }], optimization: { ...outcome, mastery: 'blunt' } }] };
  assert.equal(respectsStageLocks(preview, next, [0], false, [seed], false, true), true);
  const plan = manualTransferPlan(preview, review, 0, 'attribute', '0', '1', '3').seeds[0];
  assert.deepEqual(plan.attributePins.map(pin => [pin.invested, pin.origin]), [[7, 2], [13, 2], [10, 1], [10, 1], [10, 1], [10, 1]]);
  assert.equal(plan.skillPins.length, 16); assert.equal(plan.masteryPins.find(pin => pin.id === 'bows').rank, 2); assert.equal(plan.masteryPins.length, 10);
  // Sem escolha inteligente, ou com qualidade zero, nada muda no que era enviado.
  for (const own of [undefined, { quality: 0, coherence: 50 }]) {
    const [old] = stageSeeds({ ...preview, optimization: own }, review, '7', false, false, [], [], [], true);
    assert.deepEqual(old, { slot: 0, skillsSeed: null, masteriesSeed: '7' });
  }
});
test('template, biblioteca e formulário levam a escolha inteligente junto da variabilidade', () => {
  const template = parseQuickTemplate(exportQuickTemplate(preview));
  assert.deepEqual(template.optimization, optimization); assert.deepEqual(quickTemplateRequest(template, '1', 1, 1).optimization, optimization);
  assert.ok(!('optimization' in parseQuickTemplate(exportQuickTemplate({ ...preview, optimization: undefined }))));
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, optimization: { quality: 500, coherence: 0 } })), null);
  const recipe = { level: 1, potential: 1, energyStock: 5, variability: 0, specialization: 0, primary: [], secondary: [] };
  assert.notDeepEqual(partValue(recipe, 'variability'), partValue({ ...recipe, optimization }, 'variability'));
  assert.match(partText({ ...recipe, optimization }, 'variability', attributes, {}), /escolha inteligente: qualidade 100%/);
  assert.equal(recipeFormValues({ ...recipe, optimization }).fields.smartQuality, '100'); assert.equal(recipeFormValues(recipe).fields.smartQuality, '');
  assert.deepEqual(rebase({ recipe, own: ['level'] }, [{ ...recipe, optimization }]).changed, ['variability']);
  // Peso de maestria também conta como diferença entre versões.
  const weighed = { ...recipe, limits: { masteries: [{ id: 'bows', weight: 3 }] } };
  assert.notDeepEqual(partValue(weighed, 'limits'), partValue({ ...recipe, limits: { masteries: [{ id: 'bows', weight: 5 }] } }, 'limits'));
});
test('a arma do catálogo vira atributo e maestria, e o que é ambíguo continua do mestre', () => {
  const [names, masteries] = [['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'], ['bows', 'long-blades']];
  assert.deepEqual(weaponAnchor({ family: 'bows', allowedAttributes: [3] }, names, masteries), { attribute: '3', mastery: 'bows', note: '' });
  const open = weaponAnchor({ family: 'swords', allowedAttributes: [1, 0, 1] }, names, masteries);
  assert.deepEqual([open.attribute, open.mastery], ['', '']); assert.match(open.note, /FOR, VEL/); assert.match(open.note, /dez maestrias/);
});
test('conjunto e capacidade também viram âncora, sem escolher pelo mestre nem inventar atributo', () => {
  const [names, masteries] = [['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'], ['bows', 'long-blades', 'short-blades']];
  const long = { family: 'long-blades', allowedAttributes: [0] }, short = { family: 'short-blades', allowedAttributes: [0, 1] };
  assert.deepEqual(setAnchor([long, long], names, masteries), { attribute: '0', mastery: 'long-blades', note: '' });
  const mixed = setAnchor([long, short], names, masteries);
  assert.deepEqual([mixed.attribute, mixed.mastery], ['0', '']); assert.match(mixed.note, /maestrias diferentes/);
  const apart = setAnchor([long, { family: 'bows', allowedAttributes: [3] }], names, masteries);
  assert.equal(apart.attribute, ''); assert.match(apart.note, /não têm atributo em comum/);
  assert.match(setAnchor([], names, masteries).note, /não tem arma/);
  const technique = (id, more) => ({ id, version: '1', name: id, verified: true, category: 4, origin: { techniqueId: 't' }, targeting: { resolution: 1, attribute: 3 }, ...more });
  const found = capabilityAnchors([technique('golpe'), technique('rascunho', { verified: false }), technique('resistência', { targeting: { resolution: 2, attribute: 5 } }), technique('manual', { targeting: { resolution: 0 } })]);
  assert.deepEqual(found.filter(item => item.key.startsWith('[')).map(item => [item.name, item.attribute]), [['golpe (1)', 3]]);
  assert.deepEqual([found.find(item => item.key === 'vox').attribute, found.find(item => item.name === 'Strahl').attribute], [4, 5]);
});
