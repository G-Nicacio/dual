import test from 'node:test';
import assert from 'node:assert/strict';
import { lineText, milestoneText, observed, scoreRows, unattributed } from '../src/combatScore.ts';
import { rewardAmount, rewardText } from '../src/combat.ts';
const name = id => ({ a: 'Ana', b: 'Bia', c: 'Caio' })[id] ?? 'Participante';
const line = (category, targetId, amount, more = {}) => ({ category, targetId, amount, ...more });

test('zero observado, valor mínimo e desconhecido são textos diferentes', () => {
  assert.equal(observed(0, false), '0'); assert.equal(observed(0, true), 'desconhecido');
  assert.equal(observed(12.5, false), '12,5'); assert.equal(observed(12.5, true), 'pelo menos 12,5');
});
test('dano sem autoria fica fora do total de todos e continua visível', () => {
  const score = { lines: [line(0, 'b', 30, { authorId: 'a', overkill: 5 }), line(0, 'b', 7), line(0, 'a', 4, { authorId: 'a' })], milestones: [] };
  const [a, b] = scoreRows(score, ['a', 'b']);
  assert.deepEqual([a.caused, a.overkill, a.received, b.caused, b.received], [30, 5, 4, 0, 37]);
  assert.deepEqual(unattributed(score), { amount: 7, overkill: 0 });
  assert.equal(unattributed({ lines: [], milestones: [] }), null);
});
test('cura, prevenção e custo vital nunca viram dano, e autor de fora da luta ganha linha própria', () => {
  const rows = scoreRows({ lines: [line(2, 'b', 9, { authorId: 'c' }), line(3, 'b', 50, { authorId: 'c', stage: 0, againstId: 'a' }), line(1, 'a', 20, { authorId: 'a' })], milestones: [] }, ['a', 'b']);
  assert.deepEqual(rows.map(r => [r.id, r.caused, r.received, r.healed, r.recovered, r.prevented, r.vitalCost]), [['a', 0, 0, 0, 0, 0, 20], ['b', 0, 0, 0, 9, 0, 0], ['c', 0, 0, 9, 0, 50, 0]]);
});
test('morte sem golpe conhecido nunca sugere autor, nem com dano acumulado', () => {
  const unknown = milestoneText({ death: true, targetId: 'c', at: 12, damageSoFar: [{ authorId: 'a', effective: 70 }] }, name);
  assert.equal(unknown, 'Morte de Caio aos 12 s: causa e autoria desconhecidas');
  assert.equal(milestoneText({ death: true, targetId: 'c', at: 0, cause: 3 }, name), 'Morte de Caio aos 0 s: falha no teste de morte, sem golpe associado');
  assert.match(milestoneText({ death: true, targetId: 'c', at: 0, cause: 4 }, name), /decisão do mestre/);
  assert.match(milestoneText({ death: false, targetId: 'c', at: 0, cause: 0, impact: [{ effective: 3 }] }, name), /autoria desconhecida \(efetivo 3, excesso 0\)/);
});
test('queda e execução citam cada golpe sem escolher responsável', () => {
  assert.equal(milestoneText({ death: true, targetId: 'c', at: 6, cause: 0, impact: [{ authorId: 'a', effective: 0, overkill: 40 }] }, name), 'Morte de Caio aos 6 s: dano de Ana (efetivo 0, excesso 40)');
  const both = milestoneText({ death: false, targetId: 'c', at: 6, cause: 0, impact: [{ authorId: 'a', effective: 5 }, { authorId: 'b', effective: 5, originatorId: 'c' }] }, name);
  assert.match(both, /Ana \(efetivo 5, excesso 0\); Bia \(efetivo 5, excesso 0, golpe original de Caio\)/);
});
test('cada linha mostra contexto conhecido e nomeia o que falta', () => {
  assert.equal(lineText(line(3, 'b', 10, { authorId: 'b', stage: 3, detail: 'armor:a', againstId: 'a', frozen: true }), name), 'Prevenção em Bia, por Bia: 10 na etapa de mitigação (armor:a), contra Ana; durante Trwanie');
  assert.match(lineText(line(3, 'b', 10, { authorId: 'b', stage: 1 }), name), /contra atacante desconhecido$/);
  assert.equal(lineText(line(6, 'b', 40, { detail: 'modifier:curse' }), name), 'Mudança de HP máximo de Bia: −40 HP (modifier:curse)');
  assert.equal(lineText(line(4, 'b', -1), name), 'Retorno no teste de morte de Bia: +1 HP');
  assert.match(lineText(line(8, 'b', 3), name), /^Mudança sem explicação/);
});
test('recompensa vai e volta como texto, sem perder algarismo nem adivinhar ponto', () => {
  for (const [typed, amount] of [['12,5', '12.5'], ['9007199254740993', '9007199254740993'], ['0,1234567890123456789012345678', '0.1234567890123456789012345678']]) assert.deepEqual(rewardAmount(typed), { amount });
  for (const typed of ['1.000', '12.5', '1e3', '-1', '', '0', '0,000', '0,12345678901234567890123456789', '1'.repeat(29)]) assert.ok('error' in rewardAmount(typed), typed);
  assert.equal(rewardText({ unit: 1, amount: '9007199254740993' }), '9.007.199.254.740.993 XP bruto de maestria (boss)');
  assert.equal(rewardText({ unit: 0, amount: '0.1234567890123456789012345678' }), '0,1234567890123456789012345678% por maestria relevante'); assert.equal(rewardText(null), 'não configurada');
});
