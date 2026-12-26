import assert from 'node:assert/strict';
import test from 'node:test';
import { emptyInitial, fromDraftRows, normalizeQuickGenetics, parseGeneticsForm, parseInitial, sameInitial, toDraftRows } from '../src/generationReview.ts';
import { matchesOdds, stockOdds } from '../src/generationStatistics.ts';
import { presetInitial, statePresetOf, statePresets } from '../src/statePresets.ts';
import { stockPresetOf, stockPresets } from '../src/stockPresets.ts';
import { recipeFormValues } from '../src/templateLibrary.ts';

test('D09-024: faixas aprovadas, reconhecidas pelos números e nunca pelo nome', () => {
  assert.deepEqual(Object.values(stockPresets).map(item => [item.label, item.minimum, item.mode, item.maximum]), [
    ['Muito baixo', 1000, 3000, 5000], ['Baixo', 5000, 7000, 8000], ['Comum', 8000, 10000, 12000],
    ['Alto', 12000, 14000, 20000], ['Fora da curva', 20000, 25000, 40000], ['Excepcional', 40000, 50000, 100000]]);
  for (const [id, { minimum, mode, maximum }] of Object.entries(stockPresets)) assert.equal(stockPresetOf({ minimum, mode, maximum }), id);
  assert.equal(stockPresetOf(undefined), 'fixed');
  assert.equal(stockPresetOf({ minimum: 8000, maximum: 12000 }), 'custom');
  assert.equal(stockPresetOf({ minimum: 8000, mode: 10001, maximum: 12000 }), 'custom');
  const recipe = { level: 1, potential: 1, energyStock: 10000, variability: 0, specialization: 0, primary: [], secondary: [] };
  assert.deepEqual((({ stockPreset, stockMinimum, stockMode, stockMaximum }) => [stockPreset, stockMinimum, stockMode, stockMaximum])(recipeFormValues({ ...recipe, genetics: { stockRange: { minimum: 8000, maximum: 12000, mode: 10000 } } }).fields), ['common', '8000', '10000', '12000']);
  assert.deepEqual((({ stockPreset, stockMode }) => [stockPreset, stockMode])(recipeFormValues(recipe).fields), ['fixed', '']);
});

test('D09-024: o valor mais comum é opcional, inteiro e fica dentro da faixa', () => {
  assert.deepEqual(parseGeneticsForm('', '8000', '12000', '10000'), { stockRange: { minimum: 8000, maximum: 12000, mode: 10000 } });
  assert.deepEqual(parseGeneticsForm('', '8000', '12000', ''), { stockRange: { minimum: 8000, maximum: 12000 } });
  for (const mode of ['7999', '12001', '9,5', 'x']) assert.equal(parseGeneticsForm('', '8000', '12000', mode), null);
  assert.equal(parseGeneticsForm('', '', '', '10000'), null);
  assert.equal(normalizeQuickGenetics({ stockRange: { minimum: 1, maximum: 2, moda: 1 } }), null);
});

test('D09-024: a chance de cada faixa da tabela é a área exata do triângulo', () => {
  const near = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-12, `${actual} ${expected}`);
  const triangle = { minimum: 0, maximum: 4, mode: 2, status: 0 };
  // Cinco inteiros em cinco faixas, conferidos à mão: 1/32, 1/4, 7/16, 1/4 e 1/32.
  stockOdds(triangle, undefined, 5).rows.forEach((row, i) => near(row.requestedShare, [1 / 32, 1 / 4, 7 / 16, 1 / 4, 1 / 32][i]));
  for (const { minimum, mode, maximum } of [...Object.values(stockPresets), { minimum: 0, mode: 0, maximum: 9 }, { minimum: 0, mode: 9, maximum: 9 }])
    near(stockOdds({ minimum, maximum, mode, status: 0 }).rows.reduce((sum, row) => sum + row.requestedShare, 0), 1);
  assert.equal(stockOdds({ minimum: 7, maximum: 7, mode: 7, status: 0 }).rows[0].requestedShare, 1);
  assert.equal(stockOdds({ ...triangle, status: 2 }).rows[0].effectiveShare, null);
  const odds = stock => ({ campaignRevision: 1, potentials: [], stock, skills: { status: 2, drawnPoints: 0, skills: [] } });
  assert.equal(matchesOdds(odds(triangle), { stockRange: { minimum: 0, maximum: 4, mode: 2 } }, 1), true);
  for (const mode of [undefined, 1]) assert.equal(matchesOdds(odds({ ...triangle, mode }), { stockRange: { minimum: 0, maximum: 4, mode: 2 } }, 1), false);
});

test('D09-116: presets de estado só mexem em HP e Energy, e cheio não vira registro', () => {
  assert.deepEqual(Object.values(statePresets).map(item => [item.label, item.hp, item.energy]), [
    ['Descansado', 100, 100], ['Levemente cansado', 100, 80], ['Cansado', 100, 60], ['Exausto', 100, 20],
    ['Ferido', 65, 100], ['Ferido e cansado', 65, 60], ['Muito ferido', 30, 50], ['Crítico', 10, 10]]);
  for (const id of Object.keys(statePresets)) assert.equal(statePresetOf({ ...emptyInitial, ...presetInitial(id) }), id);
  assert.equal(parseInitial({ ...emptyInitial, ...presetInitial('rested') }), undefined);
  assert.deepEqual(parseInitial({ ...emptyInitial, ...presetInitial('tired') }), { energyShare: { percent: 60, source: 'Preset Cansado' } });
  assert.deepEqual(parseInitial({ ...emptyInitial, ...presetInitial('critical') }), { hpShare: { percent: 10, source: 'Preset Crítico' }, energyShare: { percent: 10, source: 'Preset Crítico' } });
  assert.equal(statePresetOf({ ...emptyInitial, hp: '3', hpSource: 'x' }), 'custom');
  assert.equal(statePresetOf({ ...emptyInitial, hpPercent: '64' }), 'custom');
});

test('D09-116: porcentagem malformada, sem fonte, com déficit junto ou HP zerado segura o rascunho', () => {
  const form = change => parseInitial({ ...emptyInitial, hpSource: 'Fonte', energySource: 'Fonte', ...change });
  assert.deepEqual(parseInitial({ ...emptyInitial, energyPercent: '0', energySource: 'Fonte' }), { energyShare: { percent: 0, source: 'Fonte' } });
  for (const bad of [{ hpPercent: '0' }, { hpPercent: '100,01' }, { hpPercent: '5,001' }, { hpPercent: 'x' }, { hpPercent: '50', hp: '3' }, { hpPercent: '50', hpSource: '' }, { energyPercent: '101' }])
    assert.equal(form({ energySource: bad.energyPercent ? 'Fonte' : '', ...bad }), null, JSON.stringify(bad));
  const rows = [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'A', description: '', initialState: { hpShare: { percent: 32.5, source: 'F' }, energyShare: { percent: 60, source: 'G' } } }];
  assert.deepEqual(toDraftRows(fromDraftRows(rows)), rows);
  assert.equal(sameInitial(rows[0].initialState, { ...rows[0].initialState, hpShare: { percent: 32, source: 'F' } }), false);
});
