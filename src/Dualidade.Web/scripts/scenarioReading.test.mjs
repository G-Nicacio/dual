import test from 'node:test';
import assert from 'node:assert/strict';
import { matchesScenario, parseScenario } from '../src/scenarioReading.ts';

const form = (defense = '', hp = '', attack = '') => ({ defense, hp, attack });
test('vazio fica fora do pedido, e nada é suposto', () => {
  assert.deepEqual(parseScenario(form(' 14 ')), { target: { defense: 14 } });
  assert.deepEqual(parseScenario(form('0', '1', '0')), { target: { defense: 0, hp: 1 }, incomingAttack: 0 });
  assert.deepEqual(parseScenario(form('', '', '-3')), { incomingAttack: -3 });
  assert.match(parseScenario(form(' ', '', ' ')), /Digite a defesa/); assert.match(parseScenario(form('', '20', '3')), /junto com a defesa/);
});
test('número inválido segura o pedido inteiro, sem arredondar nem cortar', () => {
  for (const bad of [form('-1'), form('1000001'), form('14,5'), form('1e3'), form('dez'), form('14', '0'), form('14', '-2'), form('14', 'x'), form('14', '', '1000001'), form('14', '', '2.5'), form('x', '', '3')])
    assert.match(parseScenario(bad), /números inteiros/, JSON.stringify(bad));
  assert.deepEqual(parseScenario(form('1000000', '1000000', '-1000000')), { target: { defense: 1000000, hp: 1000000 }, incomingAttack: -1000000 });
});

const input = { target: { defense: 14, hp: 5 }, incomingAttack: 6 };
const candidates = [{ slot: 0, equipment: { items: [{ modelId: 'sword', version: '1', placement: 1 }] } }, { slot: 2 }];
const weapon = { modelId: 'sword', version: '1', name: 'Espada', placement: 1, attribute: 0, hit: .5, critical: .05, minimumDamage: 1, maximumDamage: 6, expected: 2, expectedUpToHp: 1.5, needsAmmunition: false, unavailable: null };
const defenses = { passive: 11, dodge: 13, block: 11, parry: 11, evasion: { passive: .2, dodge: .3, parry: .2 } };
const report = (changes = {}) => ({ hpMaximum: 50, movementMetres: 9, weapons: [], defenses, defensesUnavailable: null, ...changes });
const answer = (first = {}, extra = {}) => ({ seal: 'A', version: 'v', scenario: { target: { defense: 14, hp: 5 }, incomingAttack: 6 }, candidates: [{ slot: 0, name: 'x', report: report({ weapons: [weapon], ...first }) }, { slot: 2, name: 'y', report: report() }], ...extra });
const ok = (value, asked = input) => matchesScenario(value, 'A', asked, candidates);
test('só aceita as contas destas fichas e deste pedido', () => {
  assert.ok(ok(answer()));
  assert.ok(!ok(answer({}, { seal: 'B' }))); assert.ok(!ok(answer({}, { scenario: { ...input, incomingAttack: 7 } }))); assert.ok(!ok(answer({}, { scenario: { target: { defense: 14 }, incomingAttack: 6 } })));
  assert.ok(!ok({ ...answer(), candidates: answer().candidates.slice(1) })); assert.ok(!ok({ ...answer(), candidates: answer().candidates.reverse() }));
  assert.ok(!ok({ ...answer(), candidates: answer().candidates.map(row => ({ ...row, slot: row.slot + 1 })) }));
  for (const other of [{ modelId: 'axe' }, { version: '2' }, { placement: 2 }]) assert.ok(!ok(answer({ weapons: [{ ...weapon, ...other }] })), JSON.stringify(other));
});
test('conta ausente vem com motivo, e conta que não foi pedida é recusada', () => {
  const none = { hit: null, critical: null, minimumDamage: null, maximumDamage: null, expected: null, expectedUpToHp: null };
  assert.ok(ok(answer({ weapons: [{ ...weapon, ...none, unavailable: 'weapon_profile_requires_arbitration' }] })));
  assert.ok(!ok(answer({ weapons: [{ ...weapon, ...none }] })));
  assert.ok(ok(answer({ defenses: null, defensesUnavailable: 'scenario_armor_profile_required' }))); assert.ok(!ok(answer({ defenses: null }))); assert.ok(!ok(answer({ defensesUnavailable: 'x' })));
  for (const bad of [{ hit: 1.2 }, { hit: null }, { critical: -1 }, { expectedUpToHp: null }]) assert.ok(!ok(answer({ weapons: [{ ...weapon, ...bad }] })), JSON.stringify(bad));
  assert.ok(!ok(answer({ weapons: null }))); assert.ok(!ok(answer({ defenses: { ...defenses, evasion: null } })));
});
