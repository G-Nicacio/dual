import assert from 'node:assert/strict';
import { test } from 'node:test';
import { powerNames } from '../src/powerReading.ts';
import { byArea, gapNames, matchesCharacterPower, matchesStarterPower, powerIndexText, shareable, shareText, validOwnPower, validReport } from '../src/sheetPower.ts';

const reference = { level: 3, potential: 1, energyStock: 10000 };
const report = () => ({ attribute: 0, mastery: 'bows', gaps: [], dimensions: powerNames.map((_, measure) => ({ measure, value: 12, reference: 10, index: 120, sheet: 100, talents: 25, protection: -5 })) });

test('as partes somam o índice e o índice é o do valor mostrado', () => {
  assert.equal(validReport(report()), true);
  for (const change of [value => { value.dimensions[1].talents = 26; }, value => { value.dimensions[1].index = 121; value.dimensions[1].sheet = 101; }, value => { value.dimensions.pop(); }, value => { value.gaps = [gapNames.length]; },
    value => { value.dimensions[2].value = null; }, value => { value.dimensions[2].reference = 0; }, value => { delete value.dimensions[2].protection; }]) { const value = report(); change(value); assert.equal(validReport(value), false, String(change)); }
  const unknown = report(); unknown.dimensions[1] = { measure: 1, value: null, reference: 10 }; assert.equal(validReport(unknown), true);
  assert.equal(powerIndexText(unknown.dimensions[1]), 'sem conta'); assert.equal(powerIndexText({ value: 5 }), 'sem referência'); assert.equal(powerIndexText({ index: 98.6 }), '98,6');
});

test('a resposta precisa ser desta ficha, deste selo e desta referência', () => {
  const starter = { seal: 'a', version: 'sheet-power-v2', reference: { ...reference }, candidates: [{ slot: 2, name: 'x', report: report() }] };
  assert.equal(matchesStarterPower(starter, 'a', [2], reference), true); assert.equal(matchesStarterPower(starter, 'b', [2], reference), false); assert.equal(matchesStarterPower(starter, 'a', [1], reference), false);
  assert.equal(matchesStarterPower(starter, 'a', [2], { ...reference, level: 4 }), false); assert.equal(matchesStarterPower({ ...starter, version: 'sheet-power-v1' }, 'a', [2], reference), false);
  const own = { campaignRevision: 1, characterId: 'c', version: 'sheet-power-v2', fingerprint: 'A'.repeat(64), reference, report: report(), grants: [] };
  assert.equal(matchesCharacterPower(own, 'c', reference), true); assert.equal(matchesCharacterPower(own, 'd', reference), false); assert.equal(matchesCharacterPower({ ...own, fingerprint: 'x' }, 'c', reference), false);
});

test('mostra só as fontes que mudaram algo, e só libera as dez réguas conhecidas', () => {
  assert.equal(shareText(report().dimensions[0]), 'ficha 100, talentos +25, proteção −5'); assert.equal(shareText({ index: 100, sheet: 100, talents: 0, protection: 0 }), 'ficha 100'); assert.equal(shareText({}), '');
  assert.equal(shareText({ index: 110, sheet: 100, talents: 0, protection: 0, cybernetics: 10 }), 'ficha 100, cibernética +10');
  const wired = report(); wired.dimensions[1].talents -= 5; wired.dimensions[1].cybernetics = 5; assert.equal(validReport(wired), true); wired.dimensions[1].cybernetics = 6; assert.equal(validReport(wired), false);
  assert.equal(shareable(reference), true); for (const other of [{ level: 11 }, { potential: 2 }, { energyStock: 5 }]) assert.equal(shareable({ ...reference, ...other }), false);
  const mine = [{ characterId: 'c', version: 'sheet-power-v2', reference, dimensions: powerNames.map((_, measure) => ({ measure, index: 90 })) }];
  assert.equal(validOwnPower(mine, 'c'), true); assert.equal(validOwnPower(mine, 'd'), false); assert.equal(validOwnPower([], 'c'), true);
});

test('a ordem é por uma área só, sem conta vai para o fim e empate mantém a ordem', () => {
  const row = (name, index) => { const value = report(); value.dimensions[1] = index === null ? { measure: 1, value: null, reference: 10 } : { ...value.dimensions[1], index }; return { name, report: value }; };
  const rows = [row('a', null), row('b', 90), row('c', 130), row('d', 90)];
  assert.deepEqual(byArea(rows, 1).map(item => item.name), ['c', 'b', 'd', 'a']); assert.deepEqual(byArea(rows, 0).map(item => item.name), ['a', 'b', 'c', 'd']); assert.equal(rows[0].name, 'a');
});
