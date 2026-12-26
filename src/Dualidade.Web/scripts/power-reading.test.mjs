import assert from 'node:assert/strict';
import { test } from 'node:test';
import { dimensionNames, indexText, matchesPower, opponentScenario, parseReference, powerNames } from '../src/powerReading.ts';

const reference = { level: 4, potential: 1, energyStock: 10000 };
const reading = () => ({ campaignRevision: 7, version: 'power-reading-v1', reference: { ...reference }, opponent: { level: 4, potential: 1, hp: 370, attack: 10, passive: 22, dodge: 23, block: 31, parry: 31 },
  measured: [0, 2, 3, 4, 9, 8], unmeasured: dimensionNames.map((_, index) => index).filter(index => ![0, 2, 3, 4, 9, 8].includes(index)),
  candidates: [0, 1].map(slot => ({ slot, partial: false, reading: { attribute: 3, mastery: 'bows', dimensions: powerNames.map((_, measure) => ({ measure, value: 5, reference: 10, index: 50 })) } })) });
const preview = { campaignRevision: 7, candidates: [{ slot: 0 }, { slot: 1 }] };

test('a referência vai inteira ou fica em branco', () => {
  assert.deepEqual(parseReference({ level: '', potential: ' ', stock: '' }), {});
  assert.deepEqual(parseReference({ level: '4', potential: '1,5', stock: '10000' }), { reference: { level: 4, potential: 1.5, energyStock: 10000 } });
  for (const wrong of [{ level: '4', potential: '', stock: '' }, { level: '0', potential: '1', stock: '0' }, { level: '11', potential: '1', stock: '0' }, { level: '1', potential: '0', stock: '0' }, { level: 'x', potential: '1', stock: '0' }, { level: '1', potential: '1', stock: '-1' }])
    assert.equal(typeof parseReference(wrong), 'string', JSON.stringify(wrong));
});

test('só vale resposta desta prévia, desta referência e com todas as áreas', () => {
  assert.equal(matchesPower(reading(), preview, reference), true);
  const wrong = [value => { value.campaignRevision = 8; }, value => { value.reference.level = 5; }, value => { value.opponent.level = 5; }, value => { value.opponent.hp = 0; }, value => { value.unmeasured.pop(); },
    value => { value.candidates.pop(); }, value => { value.candidates[1].slot = 2; }, value => { value.candidates[0].reading.dimensions.pop(); }, value => { value.candidates[0].reading.dimensions[2].index = undefined; },
    value => { value.candidates[0].reading.dimensions[2].reference = 0; }, value => { value.candidates[0].reading.dimensions[2].value = -1; }, value => { value.candidates[0].reading.mastery = 'vox'; }, value => { value.candidates[0].reading.attribute = 6; }];
  for (const change of wrong) { const value = reading(); change(value); assert.equal(matchesPower(value, preview, reference), false, String(change)); }
});

test('índice sem referência não vira zero, e o oponente preenche com a maior defesa sem postura', () => {
  assert.equal(indexText({ measure: 2, value: 5, reference: 0 }), 'sem referência');
  assert.equal(indexText({ measure: 0, value: 1, reference: 40, index: 2.5 }), '2,5'); assert.equal(indexText({ measure: 0, value: 1, reference: 1, index: 123.4 }), '123');
  assert.deepEqual(opponentScenario(reading().opponent), { defense: '23', hp: '370', attack: '10' });
});
