import test from 'node:test';
import assert from 'node:assert/strict';
import { matchesPeak, parsePeakWeights, peakPending } from '../src/resurgencePeak.ts';

test('peso em branco, quebrado, negativo ou fora do teto não vira número', () => {
  const good = ['3', ' 1 ', '0', '0', '0', '1000000'];
  assert.deepEqual(parsePeakWeights(good), [3, 1, 0, 0, 0, 1000000].map((weight, kind) => ({ kind, weight })));
  for (const wrong of ['', ' ', '-1', '1.5', '1,5', '1e3', '1000001', 'x']) assert.equal(parsePeakWeights([wrong, ...good.slice(1)]), null, wrong);
  assert.equal(parsePeakWeights(good.slice(1)), null);
  assert.equal(parsePeakWeights(good.map(() => '0')), null);
});

test('só aceita a leitura desta ficha, desta revisão, destes pesos e sem ativação', () => {
  const weights = parsePeakWeights(['3', '1', '0', '0', '0', '0']);
  const reading = { characterId: 'a', campaignRevision: 7, class: 0, levelNow: 1, levelAtPeak: 6, potential: 1, attributeBudget: 911, activationAvailable: false, pending: [],
    hpMaximumNow: 1, hpMaximumAtPeak: 2, energyStock: 1, protectedEnergy: 1, energyMaximumAtPeak: 0, experimentalIntegrity: 300,
    attributes: weights.map(row => ({ ...row, natural: 10, investedNow: 0, investedAtPeak: 1, valueNow: 10, valueAtPeak: 11, modifierNow: 0, modifierAtPeak: 0 })) };
  assert.equal(matchesPeak(reading, 'a', 7, weights), true);
  assert.equal(matchesPeak(reading, 'b', 7, weights), false);
  assert.equal(matchesPeak(reading, 'a', 8, weights), false);
  assert.equal(matchesPeak(reading, 'a', 7, parsePeakWeights(['1', '1', '0', '0', '0', '0'])), false);
  assert.equal(matchesPeak({ ...reading, activationAvailable: true }, 'a', 7, weights), false);
  assert.equal(matchesPeak({ ...reading, hpMaximumAtPeak: null }, 'a', 7, weights), false);
});

test('toda pendência que o servidor devolve tem explicação', () => {
  for (const code of ['resurgence_kit_evaluator_pending', 'resurgence_arsenal_and_limit_pending', 'resurgence_power_index_pending', 'resurgence_peak_and_bot_required']) assert.ok(peakPending[code]);
});
