import test from 'node:test';
import assert from 'node:assert/strict';
import { generatorTalents, matchesTalentPlan, parsePreferences, unrecognized } from '../src/talentPreferences.ts';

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
