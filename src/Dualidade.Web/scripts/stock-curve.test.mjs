import assert from 'node:assert/strict';
import { test } from 'node:test';
import { matchesOdds, stockOdds } from '../src/generationStatistics.ts';
import { normalizeStockRange, parseStockForm, stockFields, stockShare, stockText } from '../src/stockCurve.ts';
import { partText, recipeFormValues } from '../src/templateLibrary.ts';

const mixed = { minimum: 8000, maximum: 12000, mode: 10000, curve: 1, spread: 500, mixture: { weight: 3, others: [{ minimum: 40000, maximum: 50000, weight: 1 }, { minimum: 60000, mode: 61000, maximum: 62000, weight: 2 }] } };

test('o formulário guarda e devolve a mesma faixa, e metade dela é recusada', () => {
  const back = range => { const f = stockFields(range); return parseStockForm({ minimum: f.stockMinimum, maximum: f.stockMaximum, mode: f.stockMode, curve: f.stockCurve, spread: f.stockSpread, weight: f.stockWeight, others: f.stockOthers }); };
  for (const range of [mixed, { minimum: 1, maximum: 2 }, { minimum: 1, maximum: 9, mode: 3, curve: 2, spread: 100 }]) assert.deepEqual(back(range), range);
  assert.equal(parseStockForm({ minimum: '', maximum: '', mode: '' }), undefined);
  const base = { minimum: '1', maximum: '9', mode: '5' };
  for (const wrong of [{ curve: '1' }, { spread: '2' }, { weight: '1' }, { others: '1;;2;1' }, { others: '1;2;1', weight: '1' }, { others: '1;;2;1.5', weight: '1' }, { curve: '2', spread: '1001' }]) assert.equal(parseStockForm({ ...base, ...wrong }), null, JSON.stringify(wrong));
  assert.equal(parseStockForm({ minimum: '', maximum: '', mode: '', curve: '1', spread: '2' }), null); assert.equal(normalizeStockRange({ ...mixed, curva: 1 }), null);
  assert.equal(normalizeStockRange({ minimum: 0, maximum: 9, mode: 5, curve: 2, spread: 5 }), null); assert.equal(normalizeStockRange({ minimum: 1, maximum: 9, curve: 1, spread: 5 }), null);
});

test('as chances somam um e batem com a conta de cada curva', () => {
  const close = (a, b, e = 1e-6) => assert.ok(Math.abs(a - b) < e, `${a} ${b}`);
  for (const range of [mixed, { minimum: 0, maximum: 20000, mode: 10000, curve: 1, spread: 1000 }, { minimum: 1, maximum: 1e9, mode: 10000, curve: 2, spread: 100 }, { minimum: 3, maximum: 9, mode: 3 }, { minimum: 3, maximum: 9 }])
    close(stockOdds({ ...range, status: 0 }).rows.reduce((sum, row) => sum + row.requestedShare, 0), 1);
  close(stockShare({ minimum: 0, maximum: 20000, mode: 10000, curve: 1, spread: 1000 }, 9000, 11000), .6829, .001);
  close(stockShare({ minimum: 1, maximum: 1e9, mode: 10000, curve: 2, spread: 100 }, 5000, 20000), .6827, .001);
  close(stockShare(mixed, 40000, 50000), 1 / 6); close(stockShare(mixed, 60000, 62000), 1 / 3); close(stockShare(mixed, 12001, 39999), 0);
  close(stockShare({ minimum: 7, maximum: 10 }, 7, 7), .25);
  assert.deepEqual([stockOdds({ ...mixed, status: 0 }).rows[0].lower, stockOdds({ ...mixed, status: 0 }).rows.at(-1).upper], [8000, 62000]);
});

test('a resposta precisa ter a mesma forma, e o template a mostra e devolve ao formulário', () => {
  const odds = stock => ({ campaignRevision: 1, potentials: [], stock, skills: { status: 1, drawnPoints: 0, skills: [] } });
  assert.equal(matchesOdds(odds({ ...mixed, status: 1 }), { stockRange: mixed }, 1), true);
  for (const wrong of [{ ...mixed, spread: 501 }, { ...mixed, curve: 2 }, { ...mixed, mixture: undefined }, { ...mixed, mixture: { ...mixed.mixture, weight: 4 } }]) assert.equal(matchesOdds(odds({ ...wrong, status: 1 }), { stockRange: mixed }, 1), false);
  const recipe = { level: 1, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [], genetics: { stockRange: mixed } };
  assert.equal(partText(recipe, 'energyStock', [], {}), `sorteado ${stockText(mixed)}`); assert.match(stockText(mixed), /curva normal com desvio de 500 \(peso 3\); 40\.000 a 50\.000 \(peso 1\)/);
  assert.equal(recipeFormValues(recipe).fields.stockPreset, 'custom'); assert.equal(recipeFormValues(recipe).fields.stockOthers, '40000;;50000;1\n60000;61000;62000;2');
});
