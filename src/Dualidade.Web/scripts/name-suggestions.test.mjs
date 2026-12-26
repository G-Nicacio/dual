import assert from 'node:assert/strict';
import { test } from 'node:test';
import { nameStyles, suggestNames } from '../src/nameSuggestions.ts';

test('a mesma semente dá a mesma lista, e pedir mais conserva os primeiros', () => {
  for (const style of Object.keys(nameStyles)) {
    const ten = suggestNames(style, 10, '42');
    assert.equal(ten.length, 10);
    assert.deepEqual(suggestNames(style, 10, '42'), ten);
    assert.deepEqual(suggestNames(style, 60, '42').slice(0, 10), ten);
    assert.notDeepEqual(suggestNames(style, 10, '43'), ten);
  }
  // Valores fixos: mudar a conta ou as sílabas muda o que uma semente antiga dá.
  assert.deepEqual(suggestNames('firm', 3, '42'), ['Vordan', 'Darck', 'Morrogar']);
});

test('nenhum nome se repete, nem os que já estão na lista, e todos cabem no campo', () => {
  for (const [style, { starts, middles, ends }] of Object.entries(nameStyles)) {
    for (const parts of [starts, middles, ends]) assert.equal(new Set(parts).size, parts.length);
    const first = suggestNames(style, 100, 'x');
    assert.equal(first.length, 100);
    const more = suggestNames(style, 100, 'x', first.map(name => name.toLowerCase()));
    assert.equal(new Set([...first, ...more].map(name => name.toUpperCase())).size, 200);
    for (const name of first) assert.match(name, /^[A-Z][a-z]{3,15}$/);
  }
});

test('nenhuma combinação de sílabas forma palavrão ou termo ofensivo conhecido', () => {
  for (const { starts, middles, ends } of Object.values(nameStyles))
    for (const start of starts) for (const middle of ['', ...middles]) for (const end of ends)
      assert.doesNotMatch(start + middle + end, /shit|puta|merd|bost|porr|caralh|nazi|hitler|rape|dick|cunt|fag|anus|bicha|viad|negr|cona|pica/i);
});

test('quantidade fora de 1 a 100 não gera nada', () => {
  for (const quantity of [0, 101, 1.5, NaN]) assert.deepEqual(suggestNames('soft', quantity, '1'), []);
});
