import test from 'node:test';
import assert from 'node:assert/strict';
import { buildCheck, checkText } from '../src/checks.ts';
import { defaultWeights, emptyAptitude, matchesAptitudes, parseAptitudeWeights } from '../src/aptitude.ts';
import { castingText, wholeEnergy } from '../src/rituals.ts';
import { emptyPurchase, matchesPurchase, parsePurchase } from '../src/purchase.ts';

const form = extra => ({ kind: 0, character: 'a', skill: 'perception', attribute: '', context: '', against: '', difficulty: '', opponent: 'b', opponentSkill: 'stealth', secret: false, implants: false, ...extra });

test('o jogador manda só a perícia, mesmo que campos do mestre tenham sobrado', () => {
  assert.deepEqual(buildCheck(form({ against: 'number', difficulty: '15', secret: true, context: '3' }), false).change, { kind: 0, characterId: 'a', skill: 'perception' });
  // Dizer que a situação é a do implante é do mestre: marcado por quem joga, não vai.
  assert.deepEqual(buildCheck(form({ attribute: '4', implants: true }), false).change, { kind: 0, characterId: 'a', skill: 'perception', attribute: 4 });
  assert.deepEqual(buildCheck(form({ implants: true }), true).change, { kind: 0, characterId: 'a', skill: 'perception', implants: true });
});
test('o teste do mestre leva dificuldade ou oponente, nunca os dois', () => {
  assert.deepEqual(buildCheck(form({ against: 'number', difficulty: '15,5', secret: true }), true).change, { kind: 0, characterId: 'a', skill: 'perception', secret: true, difficulty: 15.5 });
  assert.deepEqual(buildCheck(form({ against: 'person', difficulty: '15' }), true).change, { kind: 0, characterId: 'a', skill: 'perception', opponentId: 'b', opponentSkill: 'stealth' });
  assert.deepEqual(buildCheck(form({ kind: 1, difficulty: '12', implants: true }), true).change, { kind: 1, characterId: 'a', difficulty: 12 });
  assert.deepEqual(buildCheck(form({ kind: 3, difficulty: '12' }), false).change, { kind: 3, characterId: 'a', opponentId: 'b' });
});
test('o que falta é dito antes de enviar', () => {
  for (const [extra, gm] of [[{ against: 'number' }, true], [{ against: 'number', difficulty: '1001' }, true], [{ kind: 2 }, true], [{ kind: 3, opponent: '' }, false], [{ skill: 'performance' }, false], [{ against: 'person', opponent: '' }, true]]) {
    const { change, problem } = buildCheck(form(extra), gm); assert.equal(change, null); assert.notEqual(problem, '');
  }
});
test('a repetição mostra os dois dados e o resultado', () => {
  const row = { id: '1', at: 0, characterId: 'a', kind: 0, skill: 'insight', natural: 3, again: 17, total: 20, difficulty: 15, passed: true };
  assert.equal(checkText(row, id => id.toUpperCase()), 'A · Intuição: d20 3 e 17, vale o maior · total 20 · dificuldade 15 · passou');
});

test('a compra pede mercado existente e dinheiro inteiro', () => {
  const on = extra => parsePurchase({ ...emptyPurchase, on: true, markets: ['m'], budget: '10.000', ...extra }, ['m']);
  assert.deepEqual(parsePurchase(emptyPurchase, ['m']), { recipe: null, problem: '' }); assert.deepEqual(on({}).recipe, { markets: ['m'], budget: 10000 });
  for (const wrong of [{ markets: [] }, { markets: ['sumiu'] }, { budget: '' }, { budget: '-1' }, { budget: '1,5' }, { budget: '1000000000001' }]) { assert.equal(on(wrong).recipe, null); assert.notEqual(on(wrong).problem, ''); }
});
test('a compra devolvida só vale se a conta fecha', () => {
  const recipe = { markets: ['m'], budget: 100 }, plan = extra => ({ lines: [{ modelId: 'x', version: '1', name: 'X', marketId: 'm', market: 'M', quantity: 1, total: 60 }], total: 60, left: 40, ...extra });
  assert.ok(matchesPurchase(plan({}), recipe)); assert.ok(matchesPurchase(undefined, null)); assert.ok(!matchesPurchase(plan({}), null)); assert.ok(!matchesPurchase(undefined, recipe));
  for (const wrong of [{ total: 50 }, { left: 30 }, { left: -40 }]) assert.ok(!matchesPurchase(plan(wrong), recipe));
  assert.ok(!matchesPurchase(plan({}), { markets: ['outro'], budget: 100 }));
});

test('as chances de aptidão somam 100, com até duas casas', () => {
  const on = weights => parseAptitudeWeights({ on: true, weights });
  assert.deepEqual(parseAptitudeWeights(emptyAptitude), { weights: null, problem: '' }); assert.deepEqual(on(defaultWeights).weights, [15, 60, 20, 4, 1]); assert.deepEqual(on(['33,33', '66,67', '0', '0', '0']).weights, [33.33, 66.67, 0, 0, 0]);
  for (const wrong of [['15', '60', '20', '4', '2'], ['', '60', '20', '4', '1'], ['-1', '61', '35', '4', '1'], ['15,001', '60', '20', '4', '1']]) { assert.equal(on(wrong).weights, null); assert.notEqual(on(wrong).problem, ''); }
});
test('a aptidão devolvida só vale se foi pedida e pode sair', () => {
  const rows = [{ masteryId: 'a', aptitude: 1 }, { masteryId: 'b', aptitude: 4 }];
  assert.ok(matchesAptitudes(rows, [0, 50, 0, 0, 50])); assert.ok(matchesAptitudes(undefined, null)); assert.ok(!matchesAptitudes(rows, null)); assert.ok(!matchesAptitudes(undefined, [15, 60, 20, 4, 1]));
  assert.ok(!matchesAptitudes(rows, [0, 100, 0, 0, 0])); assert.ok(!matchesAptitudes([rows[0], rows[0]], [0, 100, 0, 0, 0])); assert.ok(!matchesAptitudes([], [0, 100, 0, 0, 0]));
});
test('a Energy do ritual é inteira e o registro mostra só o que veio', () => {
  assert.equal(wholeEnergy('8.500'), 8500); assert.equal(wholeEnergy('0'), 0); for (const wrong of ['', '1,5', '-1', 'x', '1000000001']) assert.equal(wholeEnergy(wrong), null);
  const casting = { id: '1', ritualId: 'r', name: 'Rito', characterId: 'a', at: 0, factor: 2, status: 1, preparationMinutes: 45, executionMinutes: 30, cost: 8500, paid: 500, terms: { transferShare: .8 } };
  assert.deepEqual(castingText(casting, id => id.toUpperCase()), ['A: 45 min de preparo, 30 min de execução, 8.500 de Energy. Investido: 500 de 8.500.', 'Fora do Inferno, conta com: componente demoníaco.']);
  assert.match(castingText({ ...casting, donorId: 'a', receiverId: 'b', transfer: 5000, flaw: 'Verso errado' }, id => id.toUpperCase()).join(' '), /A entrega 5\.000 de Energy a B, que recebe 4\.000\. Erro no preparo: Verso errado/);
});
