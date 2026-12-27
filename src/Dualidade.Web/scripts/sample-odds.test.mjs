import assert from 'node:assert/strict';
import test from 'node:test';
import { interval, matchesSample, reaching, shareWithMargin, spread } from '../src/sampleOdds.ts';

const rows = [{ value: 0, count: 1 }, { value: 2, count: 5 }, { value: 9, count: 4 }];
const good = { campaignRevision: 2, version: 'quick-sample-v1', asked: 12, accepted: 10, refused: [{ error: 'generation_vox_mastery_budget', count: 2 }], attributes: [0, 1, 2, 3, 4, 5].map(kind => ({ kind, values: rows })), skills: [{ id: 'stealth', values: rows }], masteries: [{ id: 'bows', values: [{ value: 5, count: 10 }] }] };

test('amostra só vale quando cada linha soma as gerações aceitas e traz tudo que foi pedido', () => {
  const ok = change => matchesSample({ ...good, ...change }, 2, ['stealth'], ['bows']);
  assert.ok(ok({}));
  for (const wrong of [{ version: 'x' }, { campaignRevision: 3 }, { accepted: 11 }, { accepted: 13 }, { skills: [] }, { skills: [{ id: 'medicine', values: rows }] }, { masteries: [{ id: 'bows', values: [{ value: 6, count: 10 }] }] },
    { attributes: good.attributes.slice(1) }, { skills: [{ id: 'stealth', values: [rows[1], rows[0], rows[2]] }] }]) assert.equal(ok(wrong), false, JSON.stringify(wrong));
  const none = values => values.map(row => ({ ...row, values: [] }));
  for (const refused of [undefined, [{ error: 'x', count: 1 }], [{ error: '', count: 2 }]]) assert.equal(ok({ refused }), false);
  // Vox pedido vem rotulado no posto fixado, e sem pedido não aparece.
  const vox = values => matchesSample({ ...good, masteries: [...good.masteries, { id: 'vox', values }] }, 2, ['stealth'], ['bows'], 3);
  assert.ok(vox([{ value: 3, count: 10 }])); assert.equal(vox([{ value: 2, count: 10 }]), false); assert.equal(ok({ masteries: [...good.masteries, { id: 'vox', values: [{ value: 3, count: 10 }] }] }), false);
  assert.equal(matchesSample(good, 2, ['stealth'], ['bows'], 3), false);
  assert.ok(ok({ accepted: 0, refused: [{ error: 'x', count: 12 }], attributes: none(good.attributes), skills: none(good.skills), masteries: none(good.masteries) }));
});
test('margem nunca afirma 0% nem 100% por falta de amostra, e os quantis são valores que saíram', () => {
  assert.deepEqual(spread(rows), { mean: 4.6, low: 0, middle: 2, high: 9 }); assert.equal(spread([]), null); assert.equal(reaching(rows, 1), 9);
  const none = interval(0, 400), all = interval(400, 400), half = interval(200, 400);
  assert.ok(none.low === 0 && none.high > .005 && none.high < .015); assert.ok(all.high === 1 && all.low < .995); assert.ok(Math.abs(half.low - .451) < .001 && Math.abs(half.high - .549) < .001);
  assert.equal(shareWithMargin(200, 400), '50% (entre 45,1 e 54,9%)');
});
