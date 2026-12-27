import test from 'node:test';
import assert from 'node:assert/strict';
import { cyberTally, emptyCyber, matchesCyber, parseCyber } from '../src/cyberRecipe.ts';

const on = extra => parseCyber({ ...emptyCyber, on: true, ...extra });
const piece = (price, rarity = 0) => ({ modelId: `${price}`, name: 'Peça', rarity, price });
const plan = extra => ({ plan: { system: piece(1000), implants: [piece(100)], totalPrice: 1100, integrationUsed: 40, integrationMaximum: 100, charge: 100, quickhacks: [], notEvaluated: [], ...extra } });

test('desligada não pede nada, e o que fica em branco não entra no pedido', () => {
  assert.deepEqual(parseCyber({ ...emptyCyber, price: '-1' }), { recipe: null, problem: '' });
  assert.deepEqual(on({}).recipe, { quality: 0, maximumRarity: 0, maximumImplants: 3 });
  assert.deepEqual(on({ price: '1500,5', percent: '2,5', legendary: '0', architecture: '0', purposes: [2], approve: true }).recipe,
    { quality: 0, maximumRarity: 0, maximumImplants: 3, architectures: [0], purposes: [2], maximumPrice: 1500.5, maximumLegendary: 0, percent: 2.5, approveOrigin: true });
});

test('número fora do limite é recusado com o motivo, e nunca corrigido em silêncio', () => {
  for (const wrong of [{ quality: '101' }, { quality: '' }, { implants: '61' }, { implants: '1,5' }, { legendary: '-1' }, { price: '-1' }, { price: 'caro' }, { percent: '0' }, { percent: '100,1' }, { percent: '1,23456' }]) {
    const read = on(wrong); assert.equal(read.recipe, null, JSON.stringify(wrong)); assert.notEqual(read.problem, '');
  }
});

test('o que volta precisa caber no que foi pedido', () => {
  const recipe = on({ price: '1100' }).recipe;
  assert.ok(matchesCyber(plan({}), recipe)); assert.ok(matchesCyber({ problem: 'generation_cyber_unavailable' }, recipe));
  assert.ok(matchesCyber(undefined, null)); assert.ok(!matchesCyber(plan({}), null));
  assert.ok(!matchesCyber(undefined, recipe)); assert.ok(matchesCyber(undefined, { ...recipe, percent: 5 }));
  assert.ok(!matchesCyber(plan({ totalPrice: 1099 }), recipe)); assert.ok(!matchesCyber(plan({}), { ...recipe, maximumPrice: 1099 })); assert.ok(!matchesCyber(plan({}), { ...recipe, maximumImplants: 0 }));
  assert.ok(!matchesCyber(plan({ integrationUsed: 101 }), recipe)); assert.ok(!matchesCyber(plan({ implants: [piece(100, 1)] }), recipe));
  const legends = plan({ system: piece(1000, 4), implants: [piece(100, 4)] });
  assert.ok(!matchesCyber(legends, { ...recipe, maximumRarity: 4 })); assert.ok(matchesCyber(legends, { ...recipe, maximumRarity: 4, maximumLegendary: 2 }));
});

test('sorte, recusa e instalação são contadas separadas', () => {
  const out = cyberTally([undefined, plan({}), { problem: 'cyber_innate_active' }, plan({}), { problem: 'cyber_innate_active' }, { problem: 'novo' }, undefined]);
  assert.deepEqual([out.drawn, out.installed], [5, 2]); assert.deepEqual(out.refused.map(row => row.count), [2, 1]); assert.match(out.refused[0].reason, /inata/); assert.match(out.refused[1].reason, /recusado/);
  assert.deepEqual(cyberTally([]), { drawn: 0, installed: 0, refused: [] });
});

test('receita de elite fixa o sistema lendário e muda o teto de lendárias', () => {
  const { recipe } = on({ quality: '100', rarity: 4, architecture: '5', system: 'alvo', systemRarity: '4', legendary: '4', price: '400000' });
  assert.deepEqual(recipe, { quality: 100, maximumRarity: 4, maximumImplants: 3, architectures: [5], maximumPrice: 400000, maximumLegendary: 4, system: { modelId: 'alvo', rarity: 4 } });
  const back = system => plan({ system: { ...piece(1000, 4), ...system } });
  assert.ok(matchesCyber(back({ modelId: 'alvo' }), recipe)); assert.ok(!matchesCyber(back({}), recipe)); assert.ok(!matchesCyber(back({ modelId: 'alvo', rarity: 3 }), recipe));
  assert.equal(on({ rarity: 3, system: 'alvo', systemRarity: '4' }).recipe, null);
});
