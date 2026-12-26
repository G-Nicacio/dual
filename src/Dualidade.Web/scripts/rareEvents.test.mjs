import test from 'node:test';
import assert from 'node:assert/strict';
import { checkSet } from '../src/equipmentSets.ts';
import { defaultInjuryWeights, injuryAtLeastOne, injuryEffectiveText, injuryKinds, injuryShares, matchesUnavailable, injuryText, legendaryText, matchesInjury, matchesLegendary, parseInjuryWeights, parsePriceLimit, rareCount } from '../src/rareEvents.ts';

const item = (modelId, placement = 1) => ({ modelId, version: '1', placement, quantity: 1 });
const rarityOf = ({ modelId }) => modelId.startsWith('legend') ? 4 : 0;
const asked = [item('common'), item('legend'), item('legend-bag', 0)];
const legendary = (made, outcome, chance = { percent: 1 }) => matchesLegendary({ items: made, legendary: outcome }, chance, asked, rarityOf);

test('teto de preço em branco é sem teto, e número errado não é corrigido', () => {
  assert.equal(parsePriceLimit(' '), undefined); assert.equal(parsePriceLimit('0'), 0); assert.equal(parsePriceLimit('12,5'), 12.5);
  for (const text of ['-1', '1,234', 'x', '1e3', '1234567890']) assert.equal(parsePriceLimit(text), null, text);
});
test('cada condição precisa de peso, e ao menos uma acima de zero', () => {
  assert.equal(injuryKinds.length, 10); assert.equal(defaultInjuryWeights.length, 10); assert.equal(defaultInjuryWeights.reduce((a, b) => a + b), 100);
  const ones = Array(10).fill('1'), at = (index, text) => ones.map((value, i) => i === index ? text : value);
  assert.deepEqual(parseInjuryWeights(['1', '0', ' 2 ', '1000000', ...ones.slice(4)]), [1, 0, 2, 1_000_000, 1, 1, 1, 1, 1, 1].map((weight, kind) => ({ kind, weight })));
  for (const wrong of [ones.slice(1), at(9, ''), ones.map(() => '0'), at(4, '1000001'), at(4, '-1'), at(4, '1,5')]) assert.equal(parseInjuryWeights(wrong), null, String(wrong));
});
test('a chance nominal divide o evento pelos pesos, e a efetiva é zero em quem não pode carregar a marca', () => {
  const weights = parseInjuryWeights(defaultInjuryWeights.map(String));
  injuryShares(.5, weights).forEach((share, kind) => assert.ok(Math.abs(share - [.35, .05, .02, .035, .015, .01, .005, .005, .005, .005][kind]) < 1e-12));
  const chance = value => ({ priorInjuryEffective: value });
  assert.equal(injuryEffectiveText([chance(.5), chance(.5)], .5), 'igual à pedida em todos');
  assert.equal(injuryEffectiveText([chance(.5), chance(.15), chance(0), chance(0)], .5), 'igual à pedida em 1; menor em 1 (0,15%), que já tem parte dessas lesões; zero em 2, que não podem receber a marca');
  assert.equal(injuryEffectiveText([chance(.2), chance(.15)], .5), 'menor em 2 (de 0,15% a 0,2%), que já têm parte dessas lesões');
  assert.equal(injuryAtLeastOne([chance(50), chance(50), chance(0)]), injuryAtLeastOne([chance(75)])); assert.notEqual(injuryAtLeastOne([chance(50)]), injuryAtLeastOne([chance(0)]));
  const asked = { percent: 1, weights }, got = { kind: 0, region: 'r', condition: 'c' };
  for (const [row, recipe, ok] of [[{}, asked, false], [chance(1), undefined, false], [{}, undefined, true], [chance(1.1), asked, false], [{ ...chance(.3), priorInjuryUnavailable: 0 }, asked, false], [{ ...chance(0), priorInjury: got }, asked, false],
    [chance(1), asked, true], [chance(.3), asked, true], [{ ...chance(1), priorInjury: got }, asked, true], [{ ...chance(0), priorInjury: { ...got, problem: 1 } }, asked, true], [{ ...chance(1), priorInjury: { ...got, problem: 0 } }, asked, false],
    [{ ...chance(0), priorInjuryUnavailable: 0 }, asked, true], [{ priorInjuryUnavailable: 0 }, undefined, false], [{ ...chance(0), priorInjuryUnavailable: 1 }, asked, false], [{ ...chance(0), priorInjuryUnavailable: 3 }, asked, false],
    [{ priorInjuryUnavailable: 0, priorInjury: got }, asked, false], [{ ...chance(0), priorInjuryUnavailable: 0, priorInjury: { ...got, problem: 0 } }, asked, true], [{ priorInjuryUnavailable: 2, priorInjury: { ...got, problem: 0 } }, asked, false]])
    assert.equal(matchesUnavailable(row, recipe), ok, JSON.stringify(row));
});
test('a peça relatada precisa ser a única lendária da ficha e estar entre as indicadas', () => {
  const outcome = { modelId: 'legend', version: '1' };
  assert.equal(legendary([item('legend')], outcome), true);
  assert.equal(legendary([item('legend'), item('legend-bag', 0)], outcome), true);
  assert.equal(legendary([item('common')], outcome), false);
  assert.equal(legendary([item('legend'), item('legend', 2)], outcome), false);
  assert.equal(legendary([item('legend-other')], { modelId: 'legend-other', version: '1' }), false);
  // Duas indicadas: relatar uma e trazer a outra não passa.
  assert.equal(matchesLegendary({ items: [item('legend')], legendary: { modelId: 'legend-other', version: '1' } }, { percent: 1 }, [...asked, item('legend-other')], rarityOf), false);
  assert.equal(legendary([item('legend')], undefined), false); assert.equal(legendary([item('common')], undefined), true);
  assert.equal(legendary([item('common')], undefined, { percent: 100 }), false);
  assert.equal(legendary([item('common')], { problem: 1 }), true); assert.equal(legendary([item('legend')], { problem: 1 }), false); assert.equal(legendary([item('common')], { problem: 3 }), false);
  // Sem a chance por NPC, o sorteio antigo pode trazer a peça, mas não pode relatar o evento.
  assert.equal(matchesLegendary({ items: [item('legend')] }, undefined, asked, rarityOf), true); assert.equal(matchesLegendary({ items: [], legendary: outcome }, undefined, asked, rarityOf), false);
  assert.equal(matchesLegendary(undefined, undefined, [], rarityOf), true);
});
test('a lesão só vale quando foi pedida, com peso acima de zero', () => {
  const recipe = { percent: 1, weights: [{ kind: 0, weight: 1 }, { kind: 1, weight: 0 }, { kind: 2, weight: 1 }, { kind: 3, weight: 1 }] }, got = { kind: 0, region: 'Corpo', condition: 'Cicatriz antiga' };
  assert.equal(matchesInjury(got, recipe), true); assert.equal(matchesInjury(got, undefined), false); assert.equal(matchesInjury({ ...got, kind: 1 }, recipe), false);
  assert.equal(matchesInjury({ ...got, problem: 1 }, recipe), true); assert.equal(matchesInjury({ ...got, problem: 3 }, recipe), false); assert.equal(matchesInjury({ ...got, region: '' }, recipe), false);
  assert.equal(matchesInjury(undefined, undefined), true); assert.equal(matchesInjury(undefined, recipe), true); assert.equal(matchesInjury(undefined, { ...recipe, percent: 100 }), false);
});
test('os textos dizem o que saiu, o que não foi cumprido e que a lesão é só descrição', () => {
  assert.equal(legendaryText({ modelId: 'legend', version: '1' }, () => 'Espada'), 'Peça lendária, pelo sorteio raro: Espada.');
  assert.match(legendaryText({ problem: 0 }, () => ''), /não foi cumprido: nenhuma peça lendária foi indicada/);
  assert.match(injuryText({ kind: 2, region: 'Olho, lado a definir pelo mestre', condition: 'Cegueira de um olho' }), /É só descrição: o sistema não aplica penalidade/);
  assert.match(injuryText({ kind: 2, region: 'r', condition: 'c', problem: 0 }), /\(olho cego\), mas não foi registrado: o corpo dele se reconstrói/);
  assert.equal(rareCount([undefined, { problem: 1 }, {}]), 'saiu em 2 de 3, cumprido em 1');
});
test('o conjunto guardado só leva a chance quando é sorteio por NPC', () => {
  const set = recipe => ({ setId: 'x', revision: 1, latestRevision: 1, name: 'Patrulha', recipe: { assisted: true, items: asked, ...recipe } });
  assert.ok(checkSet(set({ legendary: { percent: .2 } }))); assert.ok(checkSet(set({ legendary: { percent: 100, maximumPrice: 0 } })));
  for (const wrong of [{ legendary: { percent: 0 } }, { legendary: { percent: 101 } }, { legendary: { percent: 1, maximumPrice: -1 } }, { assisted: false, legendary: { percent: 1 } }]) assert.throws(() => checkSet(set(wrong)));
});
