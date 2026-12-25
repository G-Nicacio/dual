import test from 'node:test';
import assert from 'node:assert/strict';
import { generatorTalents, matchesTalentPlan, parsePreferences } from '../src/talentPreferences.ts';

const talent = (id, version = 'g09-starter-1') => ({ id, version });
const talents = ['A', 'B', 'C', 'D', 'E', 'F'].map(id => talent(id));

test('só as revisões que o gerador distribui aparecem', () => {
  assert.deepEqual(generatorTalents([talent('Z', 'g09-starter-4'), talent('A'), talent('X', 'g09-starter-5'), talent('Y', 'g09-starter-10'), talent('W', 'imported')]).map(item => item.id), ['A', 'Z']);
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
