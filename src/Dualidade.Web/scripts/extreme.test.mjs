import test from 'node:test';
import assert from 'node:assert/strict';
import { atLeastOne, extremeCount, extremeStatusText, extremeText, parseExtremeChance, respectsExtreme } from '../src/extreme.ts';
import { exportQuickTemplate, matchesQuickTemplate, parseQuickTemplate, quickTemplateRequest } from '../src/generationReview.ts';
import { matchesOdds } from '../src/generationStatistics.ts';
import { partText, partValue, recipeFormValues, rebase } from '../src/templateLibrary.ts';

const names = ['Força', 'Velocidade'];
const row = (extreme, invested = 95) => ({ slot: 0, attributes: [{ kind: 0, invested }, { kind: 1, invested: 5 }], extreme });
const recipe = { level: 1, potential: 1, energyStock: 5, variability: 0, specialization: 0, primary: [], secondary: [] };

test('em branco não autoriza, e zero, excesso ou texto são recusados', () => {
  assert.equal(parseExtremeChance('  '), undefined);
  assert.equal(parseExtremeChance('0,5'), .5); assert.equal(parseExtremeChance('100'), 100); assert.equal(parseExtremeChance('0.0001'), .0001);
  for (const text of ['0', '0,0', '-1', '100,1', '1e1', 'abc', '0,00001', '5%']) assert.equal(parseExtremeChance(text), null, text);
});
test('o evento relatado precisa estar na ficha e na faixa, e nenhum aparece sem autorização', () => {
  assert.equal(respectsExtreme([row({ kind: 0, free: 100, points: 95 })], .5), true);
  assert.equal(respectsExtreme([row({ kind: 0, free: 100, points: 95 })], undefined), false);
  assert.equal(respectsExtreme([row({ kind: 0, free: 100, points: 95 }, 94)], .5), false);
  for (const points of [89, 99, 95.5, undefined]) assert.equal(respectsExtreme([row({ kind: 0, free: 100, points }, 100)], .5), false, String(points));
  assert.equal(respectsExtreme([row({ kind: 5, free: 100, points: 95 })], .5), false);
  assert.equal(respectsExtreme([row({ free: 4, problem: 0 })], .5), true);
  assert.equal(respectsExtreme([row({ free: 4, points: 4, problem: 0 })], .5), false); assert.equal(respectsExtreme([row({ free: 4, problem: 3 })], .5), false);
  assert.equal(respectsExtreme([row(undefined)], .5), true); assert.equal(respectsExtreme([row(undefined)], 100), false);
});
test('os textos dizem o que saiu e o que não coube', () => {
  assert.equal(extremeText({ kind: 0, free: 1000, points: 943 }, names), 'Especialização extrema: Força recebeu 943 de 1.000 pontos livres (94,3%).');
  assert.match(extremeText({ free: 4, problem: 0 }, names), /^Especialização extrema sorteada, mas não cumprida: sobraram poucos/);
  assert.match(extremeText({ kind: 1, free: 50, problem: 2 }, names), /para Velocidade, mas não cumprida: os valores fixados.*segue comum\.$/);
  assert.deepEqual(extremeCount([row({ kind: 0, free: 100, points: 95 }), row({ free: 4, problem: 0 }), row(undefined)]), { drawn: 2, met: 1 });
  assert.equal(atLeastOne(.5, 20), '9,54%'); assert.equal(atLeastOne(100, 1), '100%');
  assert.match(extremeStatusText({ percent: .5, status: 0 }), /^0,5%/); assert.match(extremeStatusText({ percent: .5, status: 1 }), /^nenhuma/); assert.match(extremeStatusText({ percent: .5, status: 2 }), /^não calculada/);
});
test('as chances só valem para a receita pedida', () => {
  const odds = extreme => ({ campaignRevision: 1, potentials: [], skills: { status: 1, drawnPoints: 0, skills: [] }, extreme });
  assert.equal(matchesOdds(odds(undefined), undefined, 1), true); assert.equal(matchesOdds(odds({ percent: .5, status: 0 }), undefined, 1, undefined, .5), true);
  assert.equal(matchesOdds(odds(undefined), undefined, 1, undefined, .5), false); assert.equal(matchesOdds(odds({ percent: .5, status: 0 }), undefined, 1), false);
  assert.equal(matchesOdds(odds({ percent: .5, status: 3 }), undefined, 1, undefined, .5), false);
});
test('template, biblioteca e formulário levam a chance dentro da especialização', () => {
  const preview = { ...recipe, campaignRevision: 1, seed: '1', recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, candidates: [row(undefined)], pending: [], masteryStatus: 'conventional_only' };
  assert.ok(!('extremeChance' in parseQuickTemplate(exportQuickTemplate(preview))));
  const own = parseQuickTemplate(exportQuickTemplate({ ...preview, extremeChance: .5 }));
  assert.equal(own.extremeChance, .5); assert.equal(quickTemplateRequest(own, '1', 1, 1).extremeChance, .5);
  for (const extremeChance of [0, 101, '1', null]) assert.equal(parseQuickTemplate(JSON.stringify({ ...own, extremeChance })), null);
  assert.equal(matchesQuickTemplate({ ...preview, extremeChance: .5 }, own, '1', 1, 1), true); assert.equal(matchesQuickTemplate(preview, own, '1', 1, 1), false);
  assert.equal(matchesQuickTemplate({ ...preview, extremeChance: .5, candidates: [row({ kind: 0, free: 100, points: 50 })] }, own, '1', 1, 1), false);
  assert.notDeepEqual(partValue(recipe, 'specialization'), partValue({ ...recipe, extremeChance: .5 }, 'specialization'));
  assert.equal(partText(recipe, 'specialization', names, {}), 'equilibrada'); assert.equal(partText({ ...recipe, extremeChance: .5 }, 'specialization', names, {}), 'equilibrada, com 0,5% de chance de ser extrema');
  assert.equal(recipeFormValues({ ...recipe, extremeChance: .5 }).fields.extremeChance, '0,5'); assert.equal(recipeFormValues(recipe).fields.extremeChance, '');
  assert.deepEqual(rebase({ recipe, own: ['level'] }, [{ ...recipe, extremeChance: .5 }]).changed, ['specialization']);
});
