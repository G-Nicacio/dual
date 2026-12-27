import test from 'node:test';
import assert from 'node:assert/strict';
import { catalogText, checkTalentSet, depthText, formOf, generatorTalents, matchesTalentPlan, parsePreferences, preferenceText, strandedPreferences, unrecognized, withoutPreference } from '../src/talentPreferences.ts';

const talent = (id, version = 'g09-starter-1') => ({ id, version });
const talents = ['A', 'B', 'C', 'D', 'E', 'F'].map(id => talent(id));

test('a lista separa o que tem a versão do gerador do que tem também autorização', () => {
  const catalog = [talent('Z', 'g09-starter-4'), talent('A'), talent('M', 'g09-starter-2'), talent('X', 'g09-starter-5'), talent('Y', 'g09-starter-10'), talent('W', 'imported')];
  const allow = (id, version) => ({ definition: { id, version } });
  const split = authorizations => Object.values(generatorTalents(catalog, authorizations)).map(rows => rows.map(item => item.id));
  assert.deepEqual(split([allow('Z', 'g09-starter-4'), allow('A', 'g09-starter-1'), allow('M', 'g09-starter-1'), allow('X', 'g09-starter-5')]), [['A', 'Z'], ['M']]);
  for (const none of [[], null, undefined]) assert.deepEqual(split(none), [[], ['A', 'M', 'Z']]);
});
test('talento que o servidor não reconheceu aparece com nome, sem ganhar chance', () => {
  assert.deepEqual(unrecognized({ preferences: [], chances: [{ id: 'A', name: 'A', chance: 1 }, { id: 'B', name: 'B', chance: 0 }] }, talents.slice(0, 3)).map(item => item.id), ['C']);
});
test('nenhuma preferência não é uma lista vazia, e o automático não vai no pedido', () => {
  assert.equal(parsePreferences({}, talents), undefined);
  assert.equal(parsePreferences({ A: { mode: 0, factor: '7' } }, talents), undefined);
  assert.deepEqual(parsePreferences({ F: { mode: 1, factor: '9' }, A: { mode: 2, factor: ' 10 ' }, B: { mode: 0, factor: '' }, C: { mode: 4, factor: '' } }, talents),
    [{ id: 'A', mode: 2, factor: 10 }, { id: 'C', mode: 4 }, { id: 'F', mode: 1 }]);
});
test('o fator faltando ou fora da faixa segura o pedido', () => {
  for (const factor of ['', ' ', '0', '1', '1001', '2,5', '-3', 'dez', '1e2']) for (const mode of [2, 3])
    assert.equal(parsePreferences({ A: { mode, factor } }, talents), null, `${mode} ${factor}`);
  for (const factor of ['2', '1000']) assert.deepEqual(parsePreferences({ A: { mode: 3, factor } }, talents), [{ id: 'A', mode: 3, factor: Number(factor) }]);
});
test('a prévia só é aceita se repetir o pedido e as chances fecharem', () => {
  const preferences = [{ id: 'A', mode: 1 }, { id: 'B', mode: 2, factor: 3 }, { id: 'F', mode: 4 }];
  const chances = Object.entries({ A: 1, B: 1, C: .9, D: .8, E: .3, F: 0 }).map(([id, chance]) => ({ id, name: id, chance }));
  const chosen = ['A', 'B', 'C', 'D'].map(id => ({ id })), plan = { preferences, chances };
  const altered = changes => ({ preferences, chances: chances.map(item => ({ ...item, chance: changes[item.id] ?? item.chance })) });
  assert.ok(matchesTalentPlan(plan, preferences, chosen, 4));
  assert.ok(matchesTalentPlan({ preferences: preferences.map(item => ({ ...item, factor: item.factor ?? null })), chances }, preferences, chosen, 4));
  // Sorteado com chance minúscula vale; com chance zero, não.
  const rare = (tiny, sure) => [{ preferences: [preferences[1]], chances: Object.entries({ A: sure, B: sure, C: sure, D: 1, E: tiny }).map(([id, chance]) => ({ id, name: id, chance })) }, [preferences[1]], ['A', 'B', 'D', 'E'].map(id => ({ id })), 4];
  assert.ok(matchesTalentPlan(...rare(4e-18, 1 - 2 ** -53))); assert.ok(!matchesTalentPlan(...rare(0, 1 - 2 ** -53)));
  assert.ok(matchesTalentPlan(undefined, undefined, chosen, 4));
  assert.ok(!matchesTalentPlan(plan, undefined, chosen, 4)); assert.ok(!matchesTalentPlan(undefined, preferences, chosen, 4));
  assert.ok(!matchesTalentPlan({ preferences: preferences.slice(1), chances }, preferences, chosen, 4));
  assert.ok(!matchesTalentPlan({ preferences: [preferences[0], { id: 'B', mode: 2, factor: 4 }, preferences[2]], chances }, preferences, chosen, 4));
  assert.ok(!matchesTalentPlan(altered({ E: .2 }), preferences, chosen, 4));
  assert.ok(!matchesTalentPlan(altered({ A: .9, E: .4 }), preferences, chosen, 4));
  assert.ok(!matchesTalentPlan(altered({ E: .2, F: .1 }), preferences, chosen, 4));
  assert.ok(!matchesTalentPlan(altered({ B: 1.2, E: .1 }), preferences, chosen, 4));
  assert.ok(!matchesTalentPlan({ preferences, chances: [...chances, { id: 'E', name: 'E', chance: 0 }] }, preferences, chosen, 4));
  assert.ok(!matchesTalentPlan(plan, preferences, ['B', 'C', 'D', 'E'].map(id => ({ id })), 4));
  assert.ok(!matchesTalentPlan(plan, preferences, ['A', 'B', 'C', 'F'].map(id => ({ id })), 4));
  assert.ok(!matchesTalentPlan(plan, preferences, chosen.slice(0, 3), 4));
});

test('sugestão da escolha inteligente só vale com ela ligada, com teto e fora do que o mestre marcou', () => {
  const own = [{ id: 'A', mode: 1 }], suggested = { id: 'B', mode: 2, factor: 10 }, chosen = ['A', 'B'].map(id => ({ id }));
  const chances = [['A', 1], ['B', .75], ['C', .25]].map(([id, chance]) => ({ id, name: id, chance }));
  const plan = (change = {}) => ({ preferences: [...own, suggested], chances, suggested: ['B'], ...change });
  assert.ok(matchesTalentPlan(plan(), own, chosen, 2, true)); assert.ok(!matchesTalentPlan(plan(), own, chosen, 2, false));
  assert.ok(matchesTalentPlan(plan({ preferences: [suggested], chances: [['A', .5], ['B', 1], ['C', .5]].map(([id, chance]) => ({ id, name: id, chance })) }), undefined, chosen, 2, true));
  assert.ok(!matchesTalentPlan(plan({ suggested: undefined }), own, chosen, 2, true)); assert.ok(!matchesTalentPlan(plan({ suggested: ['A', 'B'] }), own, chosen, 2, true));
  assert.ok(!matchesTalentPlan(plan({ suggested: ['B', 'C'] }), own, chosen, 2, true)); assert.ok(!matchesTalentPlan(plan({ preferences: own, suggested: [] }), undefined, chosen, 2, true));
  for (const wrong of [{ mode: 3 }, { factor: 11 }, { factor: undefined }]) assert.ok(!matchesTalentPlan(plan({ preferences: [...own, { ...suggested, ...wrong }] }), own, chosen, 2, true));
});
test('escolha para talento que saiu da lista é nomeada e segura o pedido inteiro, sem ser descartada', () => {
  const form = { C: { mode: 1, factor: '' }, A: { mode: 2, factor: '7' }, B: { mode: 0, factor: '9' }, F: { mode: 4, factor: '' } }, catalog = [{ ...talent('C'), name: 'Arrancada' }, { ...talent('A'), name: 'Corredor' }];
  const offered = talents.filter(item => item.id !== 'C' && item.id !== 'A');
  assert.deepEqual(strandedPreferences(form, talents, catalog), []);
  assert.deepEqual(strandedPreferences(form, offered, catalog), [{ id: 'A', name: 'Corredor', mode: 2, factor: '7' }, { id: 'C', name: 'Arrancada', mode: 1, factor: '' }]);
  assert.equal(strandedPreferences(form, offered, [])[0].name, 'A');
  assert.equal(parsePreferences(form, offered), null); assert.equal(parsePreferences({ C: form.C }, offered), null); assert.equal(parsePreferences({ C: form.C }, []), null);
  // Automático não é escolha: não segura nada.
  assert.equal(parsePreferences({ C: { mode: 0, factor: '3' } }, []), undefined); assert.deepEqual(strandedPreferences({ C: { mode: 0, factor: '3' } }, [], catalog), []);
  const less = withoutPreference(withoutPreference(form, 'C'), 'A');
  assert.deepEqual(form.C, { mode: 1, factor: '' }); assert.deepEqual(parsePreferences(less, offered), [{ id: 'F', mode: 4 }]);
  // Se a autorização volta, a escolha e o fator ainda estão lá.
  assert.deepEqual(parsePreferences(form, talents), [{ id: 'A', mode: 2, factor: 7 }, { id: 'C', mode: 1 }, { id: 'F', mode: 4 }]);
});

test('preferências guardadas voltam para o formulário e saem iguais no pedido', () => {
  const preferences = [{ id: 'A', mode: 2, factor: 1000 }, { id: 'B', mode: 3, factor: 2 }, { id: 'C', mode: 1 }, { id: 'D', mode: 4 }];
  assert.deepEqual(parsePreferences(formOf({ preferences }), talents), preferences);
  assert.deepEqual(preferences.map(item => preferenceText(item, [{ id: 'A', name: 'Alfa' }])), ['Alfa: preferido, 1000 vezes', 'B: desfavorecido, 2 vezes', 'C: obrigatório', 'D: excluído']);
});
test('conjunto de preferências com motivo continua visível, e resposta malformada é recusada', () => {
  const set = { setId: 'x', revision: 1, latestRevision: 2, name: 'Guarda', recipe: { preferences: [{ id: 'A', mode: 2, factor: 7 }, { id: 'B', mode: 1 }] } };
  assert.equal(checkTalentSet(set), set);
  assert.ok(checkTalentSet({ ...set, problem: 'starter_talent_preference_withheld' }));
  assert.ok(checkTalentSet({ setId: 'x', revision: 1, latestRevision: 1, problem: 'talent_set_unreadable' }));
  for (const change of [{ setId: 1 }, { recipe: undefined }, { name: undefined }, { revision: 0 }, { revision: 1.5 }, { latestRevision: 0 }]) assert.throws(() => checkTalentSet({ ...set, ...change }), undefined, JSON.stringify(change));
  for (const wrong of [undefined, [], [{ id: 'A', mode: 0 }], [{ id: 'A', mode: 5 }], [{ id: 'A', mode: 1.5 }], [{ mode: 1 }], [{ id: 'A', mode: 2 }], [{ id: 'A', mode: 3, factor: 1 }], [{ id: 'A', mode: 2, factor: 1001 }],
    [{ id: 'A', mode: 2, factor: 2.5 }], [{ id: 'A', mode: 1, factor: 2 }], [{ id: 'A', mode: 1 }, { id: 'A', mode: 4 }]]) assert.throws(() => checkTalentSet({ ...set, recipe: { preferences: wrong } }), undefined, JSON.stringify(wrong));
});
test('profundidade só vale se foi pedida, e a tela diz o mesmo peso do servidor', () => {
  const plan = { preferences: [], chances: [{ id: 'A', name: 'A', chance: 1 }], depth: 50 };
  assert.ok(matchesTalentPlan(plan, undefined, [{ id: 'A' }], 1, false, 50)); assert.ok(!matchesTalentPlan(plan, undefined, [{ id: 'A' }], 1, false, 100));
  assert.ok(!matchesTalentPlan(plan, undefined, [{ id: 'A' }], 1)); assert.ok(!matchesTalentPlan(undefined, undefined, [{ id: 'A' }], 1, false, 50));
  assert.match(depthText(50), /continuam outros pesam 6 vezes/); assert.match(depthText(-100), /sem pré-requisito pesam 10 vezes/);
});

test('com um talento publicado fora dos revisados, a lista passa a ser o catálogo inteiro', () => {
  const published = (id, effects, extra = {}) => ({ id, version: '1', verified: true, public: true, effects, ...extra });
  const catalog = [{ ...talent('A'), verified: true, public: true }, published('N', [{ kind: 0 }]), published('X', [{ kind: 31 }]), published('R', [], { public: false })];
  const split = authorizations => Object.values(generatorTalents(catalog, authorizations)).map(rows => rows.map(item => item.id));
  assert.deepEqual(split([]), [['N'], ['A', 'X']]);
  assert.deepEqual(split([{ definition: { id: 'X', version: '1' } }, { definition: { id: 'A', version: 'g09-starter-1' } }]), [['A', 'N', 'X'], []]);
});
test('no catálogo inteiro vale a leitura de cada escolhido, sem chance inventada', () => {
  const chosen = ['A', 'B'].map(id => ({ id })), preferences = [{ id: 'A', mode: 1 }, { id: 'F', mode: 4 }];
  const catalog = { offered: 195, eligible: 160, exchanges: 2, chosen: chosen.map(item => ({ ...item, name: item.id, utility: .5, basis: 1 })) }, plan = { preferences, chances: [], catalog };
  const ok = (change = {}, smart = true, points = 3) => matchesTalentPlan({ ...plan, ...change }, preferences, chosen, points, smart);
  assert.ok(ok()); assert.ok(!ok({}, false)); assert.ok(!ok({}, true, 1)); assert.ok(!ok({ preferences: [] })); assert.ok(!ok({ preferences: [{ id: 'C', mode: 1 }] }));
  for (const wrong of [{ eligible: 196 }, { eligible: 1 }, { chosen: catalog.chosen.slice(1) }, { chosen: [catalog.chosen[0], { ...catalog.chosen[1], id: 'C' }] }]) assert.ok(!ok({ catalog: { ...catalog, ...wrong } }), JSON.stringify(wrong));
  assert.deepEqual(unrecognized(plan, talents), []); assert.match(catalogText(catalog, true), /195 talentos no catálogo, 160 possíveis.*avaliados, com 2 trocas/);
});
