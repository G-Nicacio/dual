import test from 'node:test';
import { activeLocks, matchesLocks, samePiece, canAddCopy, matchesAdvice as advised, matchesIntegrity as whole, parseProfile, profileText } from '../src/equipmentSets.ts';
import assert from 'node:assert/strict';
import { chanceText, checkSet, drawnRarities, exactNumber, integrityText, matchesOccasional, occasionalText, matchesAdvice, matchesChances, matchesIntegrity, parseIntegrity, parseWeights, pieceIntegrity } from '../src/equipmentSets.ts';

const models = [{ id: 'a', version: '1', name: 'A', rarity: 0 }, { id: 'b', version: '1', name: 'B', rarity: 4 }, { id: 'p', version: '1', name: 'P', rarity: 2 }];
const row = (modelId, placement) => ({ modelId, version: '1', placement, quantity: 1 });
const items = [row('b', 1), row('p', 0), row('a', 1)];

test('only drawn positions need a weight, and a blank one is never assumed', () => {
  assert.deepEqual(drawnRarities(items, models), [0, 4]);
  assert.deepEqual(parseWeights({ 0: '0', 4: ' 12 ' }, [0, 4]), [{ rarity: 0, weight: 0 }, { rarity: 4, weight: 12 }]);
  for (const text of ['', ' ', '-1', '1.5', '1,5', '1e3', '50%', '1000001', 'x']) assert.equal(parseWeights({ 0: '1', 4: text }, [0, 4]), null, text);
  assert.equal(parseWeights({ 0: '1' }, [0, 4]), null);
  assert.equal(parseWeights({}, []), null);
});

test('small and nearly certain chances are not rounded into never or always', () => {
  assert.equal(chanceText(0), '0%'); assert.equal(chanceText(1), '100%'); assert.equal(chanceText(1e-7), 'menos de 0,01%'); assert.equal(chanceText(.9999999), 'mais de 99,99%');
  assert.equal(chanceText(.25), '25%');
});

test('chances must cover every option once, add up per position and only come when weights were typed', () => {
  const selection = { assisted: true, items, rarityWeights: [{ rarity: 0, weight: 1 }, { rarity: 4, weight: 1 }] };
  const chances = [{ placement: 1, modelId: 'a', version: '1', chance: .5 }, { placement: 1, modelId: 'b', version: '1', chance: .25 }, { placement: 1, modelId: null, version: null, chance: .25 }];
  assert.ok(matchesChances(chances, selection));
  for (const wrong of [undefined, null, [], chances.slice(1), [...chances, chances[0]], chances.map(item => ({ ...item, chance: .5 })), chances.map((item, index) => index ? item : { ...item, modelId: 'p' }), chances.map((item, index) => index ? item : { ...item, chance: NaN })])
    assert.equal(matchesChances(wrong, selection), false);
  assert.ok(matchesChances(undefined, { assisted: true, items }));
  assert.equal(matchesChances(chances, { assisted: true, items }), false);
});

test('peça ocasional só da mochila, pedida, e a lista de itens conta a mesma história', () => {
  const asked = [row('p', 0), { ...row('a', 0), percent: 5 }], made = id => [row('p', 0), ...(id ? [row(id, 0)] : [])], drawn = (fits, percent = 5) => [{ modelId: 'a', version: '1', percent, fits }];
  assert.ok(matchesOccasional(undefined, made(), asked)); assert.ok(matchesOccasional(drawn(true), made('a'), asked)); assert.ok(matchesOccasional(drawn(false), made(), asked));
  assert.ok(!matchesOccasional(undefined, made('a'), asked)); assert.ok(!matchesOccasional(drawn(true), made(), asked)); assert.ok(!matchesOccasional(drawn(false), made('a'), asked));
  assert.ok(!matchesOccasional(drawn(true, 6), made('a'), asked)); assert.ok(!matchesOccasional([...drawn(true), ...drawn(true)], made('a'), asked)); assert.ok(!matchesOccasional(drawn(true), made('a'), items));
  assert.equal(occasionalText({}), ''); assert.equal(occasionalText({ percent: 2.5 }), ' · às vezes, 2,5% por NPC');
});

test('o peso da escolha inteligente só vale com ela ligada, em arma sorteável e dentro do teto', () => {
  const selection = { assisted: true, items }, advice = [{ placement: 1, modelId: 'b', version: '1', factor: 10 }];
  assert.ok(matchesAdvice(undefined, selection, false)); assert.ok(matchesAdvice(advice, selection, true)); assert.ok(!matchesAdvice(advice, selection, false));
  assert.ok(!matchesAdvice(advice, { ...selection, assisted: false }, true)); assert.ok(!matchesAdvice([], selection, true)); assert.ok(!matchesAdvice([...advice, ...advice], selection, true));
  for (const wrong of [{ factor: 1 }, { factor: 11 }, { factor: 2.5 }, { modelId: 'p' }, { version: '2' }, { placement: 2 }, { placement: 0 }]) assert.ok(!matchesAdvice([{ ...advice[0], ...wrong }], selection, true));
  const chances = [{ placement: 1, modelId: 'a', version: '1', chance: .25 }, { placement: 1, modelId: 'b', version: '1', chance: .5 }, { placement: 1, modelId: null, version: null, chance: .25 }];
  assert.ok(matchesChances(chances, selection, true)); assert.ok(!matchesChances(undefined, selection, true));
});

test('a set with a reason stays visible, a malformed one is refused', () => {
  const set = { setId: 'x', revision: 1, latestRevision: 2, name: 'Patrulha', recipe: { assisted: true, items } };
  assert.equal(checkSet(set), set);
  assert.ok(checkSet({ setId: 'x', revision: 1, latestRevision: 1, problem: 'equipment_set_unreadable' }));
  for (const change of [{ recipe: undefined }, { name: undefined }, { revision: 0 }, { latestRevision: 0 }, { recipe: { assisted: true, items: [] } }, { recipe: { assisted: true, items: [row('a', 9)] } }, { recipe: { assisted: true, items, rarityWeights: [{ rarity: 0, weight: -1 }] } }])
    assert.throws(() => checkSet({ ...set, ...change }));
});

test('integridade em branco é a máxima, e número errado segura a adição sem ser corrigido', () => {
  assert.deepEqual(parseIntegrity(' ', 100), {}); assert.deepEqual(parseIntegrity(' 12,5 ', 100), { integrity: 12.5 }); assert.deepEqual(parseIntegrity('0.01', 100), { integrity: .01 });
  assert.deepEqual(parseIntegrity('100', 100), { integrity: 100 });
  for (const text of ['0', '0,00', '-1', '100,01', '101', '1e1', '12,', ',5', '1.000,5', '12,34567890123456', 'x', '50%']) assert.equal(parseIntegrity(text, 100), null, text);
  assert.deepEqual(parseIntegrity('0,00001', 100), { integrity: .00001 }); assert.deepEqual(parseIntegrity('12,3456789012345', 100), { integrity: 12.3456789012345 }); assert.deepEqual(parseIntegrity('0,005', .005), { integrity: .005 }); assert.deepEqual(parseIntegrity('0,00000000000000001', 100), { integrity: 1e-17 });
  assert.equal(integrityText({}), ''); assert.equal(integrityText({ integrity: 1234.5 }), ' · Integridade inicial 1.234,5');
});

test('integridade aparece com todos os algarismos, e só zero aparece como zero', () => {
  for (const [value, text] of [[0, '0'], [.00001, '0,00001'], [1e-7, '0,0000001'], [1.25e-9, '0,00000000125'], [1e-28, `0,${'0'.repeat(27)}1`], [.1, '0,1'], [99.99999, '99,99999'], [1234.5, '1.234,5'], [100, '100'], [1e21, '1.000.000.000.000.000.000.000'], [1.5e21, '1.500.000.000.000.000.000.000']]) assert.equal(exactNumber(value), text);
  assert.equal(integrityText({ integrity: .00001 }), ' · Integridade inicial 0,00001');
  assert.equal(pieceIntegrity({ integrity: .00001, maximumIntegrity: .005 }), 'Integridade 0,00001 de 0,005'); assert.equal(pieceIntegrity({ integrity: 100 }), 'Integridade 100'); assert.equal(pieceIntegrity({ integrity: 7, maximumIntegrity: null }), 'Integridade 7');
});

test('a ficha precisa trazer a integridade pedida, e só dizer que a peça está gasta quando foi pedido', () => {
  const asked = [{ ...row('a', 1), integrity: 40 }, { ...row('a', 2), integrity: 100 }, row('b', 1)];
  const made = (modelId, placement, integrity, maximumIntegrity) => ({ modelId, version: '1', placement, integrity, ...(maximumIntegrity !== undefined && { maximumIntegrity }) });
  assert.ok(matchesIntegrity([made('a', 1, 40, 100), made('a', 2, 100), made('b', 1, 60)], asked)); assert.ok(matchesIntegrity([], asked)); assert.ok(matchesIntegrity([made('b', 1, 60, null)], asked));
  for (const wrong of [made('a', 1, 100), made('a', 1, 41, 100), made('a', 1, 40, 40), made('a', 2, 40, 100), made('b', 1, 60, 100)]) assert.equal(matchesIntegrity([wrong], asked), false, JSON.stringify(wrong));
});

test('conjunto com integridade impossível é recusado', () => {
  const set = integrity => ({ setId: 'x', revision: 1, latestRevision: 1, name: 'Gasto', recipe: { assisted: false, items: [{ ...row('a', 1), integrity }] } });
  assert.ok(checkSet(set(.5))); assert.ok(checkSet(set(undefined)));
  for (const integrity of [0, -1, NaN, '5', null]) assert.throws(() => checkSet(set(integrity)), String(integrity));
});

test('números no combate: armadura pede tipo, escudo não tem, e pela metade segura a adição', () => {
  assert.deepEqual(parseProfile(4, '3', '1', '0'), { profile: { armor: 3, defenseBonus: 1, blockBonus: 0 } });
  assert.deepEqual(parseProfile(3, '', '0', '5'), { profile: { armor: 0, defenseBonus: 0, blockBonus: 5 } });
  assert.deepEqual([parseProfile(4, '', '', ''), parseProfile(1, '3', '1', '1')], [{}, {}]);
  for (const bad of [[4, '', '1', '1'], [4, '3', '', '1'], [3, '1', '1', '1'], [3, '', '-1', '0'], [3, '', '1001', '0']]) assert.equal(parseProfile(...bad), null);
  assert.match(profileText({ profile: { armor: 3, defenseBonus: 1, blockBonus: 0 } }), /pesada, defesa \+1, bloqueio \+0/);
  const armor = { modelId: 'a', version: '1', placement: 4, quantity: 1 }, advice = [{ placement: 4, modelId: 'a', version: '1', factor: 10 }];
  assert.equal(advised(advice, { assisted: true, items: [armor] }, true), false);
  assert.equal(advised(advice, { assisted: true, items: [{ ...armor, profile: { armor: 1, defenseBonus: 0, blockBonus: 0 } }] }, true), true);
});
test('cópias da mochila são peças separadas; mão e ocasional continuam únicas', () => {
  const spare = { modelId: 'a', version: '1', placement: 0, quantity: 1 }, made = integrity => ({ ...spare, integrity, maximumIntegrity: integrity === 9 ? null : 9 });
  assert.ok(canAddCopy([spare], spare)); assert.ok(!canAddCopy([spare], spare, true)); assert.ok(canAddCopy([spare], { ...spare, integrity: 4 }, true)); assert.ok(!canAddCopy([spare], { ...spare, percent: 5 })); assert.ok(!canAddCopy([{ ...spare, percent: 5 }], spare));
  assert.ok(!canAddCopy([{ ...spare, placement: 1 }], { ...spare, placement: 1 }));
  assert.ok(whole([made(9), made(4)], [spare, { ...spare, integrity: 4 }])); assert.ok(!whole([made(5)], [spare, { ...spare, integrity: 4 }]));
});
test('a trava vale só para o que ainda está indicado, e a ficha precisa respeitá-la', () => {
  const items = [{ modelId: 'a', version: '1', placement: 1, quantity: 1 }, { modelId: 'b', version: '1', placement: 1, quantity: 1 }];
  const locks = [{ slot: 0, placement: 1, modelId: 'a', version: '1' }, { slot: 1, placement: 1 }, { slot: 2, placement: 1, modelId: 'c', version: '1' }, { slot: 3, placement: 4 }, { slot: 9, placement: 1 }];
  assert.deepEqual(activeLocks(locks, [0, 1, 2, 3], items), locks.slice(0, 2));
  const row = (slot, ...ids) => ({ slot, equipment: { items: ids.map(modelId => ({ modelId, version: '1', placement: 1 })) } });
  assert.ok(matchesLocks([row(0, 'a'), row(1)], locks.slice(0, 2))); assert.ok(matchesLocks([row(0, 'b')], []));
  assert.equal(matchesLocks([row(0, 'b'), row(1)], locks.slice(0, 2)), false); assert.equal(matchesLocks([row(0, 'a'), row(1, 'b')], locks.slice(0, 2)), false); assert.equal(matchesLocks([row(1)], locks.slice(0, 2)), false);
  assert.equal(samePiece(undefined, undefined), false); assert.ok(samePiece(locks[1], undefined));
});
