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
test('vários turnos pedem algo para repetir, e custo pede turnos', () => {
  assert.deepEqual(parseScenario({ ...form('14'), turns: '3' }), { target: { defense: 14 }, horizon: { turns: 3 } });
  assert.deepEqual(parseScenario({ ...form(), turns: '20', cost: '30', upkeep: '5', vox: true }), { horizon: { turns: 20, energy: { cost: 30, maintenance: 5, vox: true } } });
  assert.match(parseScenario({ ...form('14'), cost: '3' }), /quantidade de turnos/); assert.match(parseScenario({ ...form('', '', '5'), turns: '3' }), /defesa do alvo ou um custo/);
  for (const turns of ['0', '21', '2,5', 'x']) assert.match(parseScenario({ ...form('14'), turns }), /1 a 20/);
  for (const part of [{ cost: '0' }, { upkeep: '-1' }, { cost: '1.5' }]) assert.match(parseScenario({ ...form('14'), turns: '3', ...part }), /números inteiros, de 1/);
  assert.deepEqual(parseScenario({ ...form('14'), vox: true }), { target: { defense: 14 } });
});
test('a conta por turnos precisa fechar com o golpe e com o saldo', () => {
  const asked = { ...input, horizon: { turns: 2, energy: { cost: 10, maintenance: 8 } } };
  const energy = { start: 100, turns: [{ turn: 1, maintenance: 0, cost: 13, balance: 87 }, { turn: 2, maintenance: 10, cost: 16, balance: 61 }], stop: null };
  const full = (row = {}, paid = energy) => ({ ...answer(), scenario: asked, candidates: [{ slot: 0, name: 'x', report: report({ weapons: [{ ...weapon, horizon: { expected: 4, down: [.1, .3], downUnavailable: null, ...row } }], energy: paid }) }, { slot: 2, name: 'y', report: report({ energy: paid }) }] });
  assert.ok(ok(full(), asked)); assert.ok(!ok(full())); assert.ok(!ok(answer({}, { scenario: asked }), asked));
  for (const bad of [{ expected: 5 }, { down: [.3, .1] }, { down: [.1] }, { down: null }, { down: [.1, 1.2] }, { downUnavailable: 'x' }]) assert.ok(!ok(full(bad), asked), JSON.stringify(bad));
  assert.ok(ok(full({ down: null, downUnavailable: 'horizon_enumeration_limit' }), asked));
  assert.ok(ok(full({}, { ...energy, turns: energy.turns.slice(0, 1), stop: 'insufficient_energy' }), asked));
  for (const bad of [{ start: 99 }, { stop: 'insufficient_energy' }, { turns: energy.turns.slice(0, 1) }, { turns: [energy.turns[1], energy.turns[0]] }, { start: null }]) assert.ok(!ok(full({}, { ...energy, ...bad }), asked), JSON.stringify(bad));
});
