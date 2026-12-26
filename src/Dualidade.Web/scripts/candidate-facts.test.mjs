import test from 'node:test';
import assert from 'node:assert/strict';
import { factOrigins, matchesExplanation, parameterText } from '../src/candidateFacts.ts';
import { conventionalMasteries } from '../src/generationReview.ts';

const candidate = (slot, masteries = [{ id: 'bows', rank: 2 }]) => ({ slot, level: 3, genetics: { potential: 2, energyStock: 70 },
  attributes: [{ kind: 5, natural: 10, cost: 2, invested: 4, base: 14, modifier: 1 }], skills: [{ id: 'athletics', points: 2 }], masteries, provisionalResources: {} });
const preview = { campaignRevision: 3, level: 1, potential: 1, energyStock: 5, levelChoices: [{ level: 3, weight: 1 }], genetics: {}, candidates: [candidate(0), candidate(1, null)] };
const fact = (property, value, origin = 5, parameters = []) => ({ property, value, origin, parameters });
const base = [fact('level', 3), fact('potential', 2), fact('stock', 70), fact('natural:5', 10), fact('attribute:5', 4), fact('skill:athletics', 2, 7, [{ kind: 5, value: 1 }, { kind: 7 }])];
const masteries = Object.keys(conventionalMasteries).map(id => fact(`mastery:${id}`, id === 'bows' ? 2 : 0));
const answer = () => JSON.parse(JSON.stringify({ campaignRevision: 3, candidates: [{ slot: 0, facts: [...base, ...masteries] }, { slot: 1, facts: base }] }));

test('an answer is only used when it speaks of every value of this very preview', () => {
  assert.equal(matchesExplanation(answer(), preview), true);
  const broken = change => { const copy = answer(); change(copy, copy.candidates[0].facts); return matchesExplanation(copy, preview); };
  for (const change of [copy => { copy.campaignRevision = 4; }, copy => { copy.candidates.pop(); }, copy => { copy.candidates.reverse(); },
    (_, facts) => { facts[4].value = 5; }, (_, facts) => { facts[0].value = 1; }, (_, facts) => { facts.pop(); }, (_, facts) => { facts[1] = facts[0]; },
    (_, facts) => { facts[3].property = 'natural:4'; }, (_, facts) => { facts[0].origin = 10; }, (_, facts) => { facts[5].parameters[0].kind = 10; },
    (_, facts) => { delete facts[5].parameters[0].value; }, (_, facts) => { facts[5].parameters[1].value = 1; },
    // O evento só explica o atributo favorecido de quem o teve.
    (_, facts) => { facts[4].origin = 9; }, (_, facts) => { facts[0].origin = 9; },
    // Sem lista de maestrias, qualquer linha sobre elas seria inventada.
    copy => { copy.candidates[1].facts.push(...masteries); }]) assert.equal(broken(change), false, String(change));
});
test('the rare event is accepted only on the favored attribute of who had it', () => {
  const copy = answer(); copy.candidates[0].facts[4].origin = 9;
  const having = extreme => ({ ...preview, candidates: [{ ...candidate(0), extreme }, candidate(1, null)] });
  assert.equal(matchesExplanation(copy, having({ kind: 5, free: 4, points: 4 })), true);
  assert.equal(matchesExplanation(copy, having({ kind: 4, free: 4, points: 4 })), false);
  assert.equal(matchesExplanation(copy, having({ kind: 5, free: 4, problem: 2 })), false);
});
test('the names never claim a cause or a chance, and drawn is not used for what was calculated', () => {
  assert.equal(factOrigins.length, 11);
  assert.equal(new Set(factOrigins.map(item => item.title)).size, 11);
  assert.doesNotMatch(JSON.stringify(factOrigins), /porque|graças|por causa|chance|%/i);
  assert.deepEqual(factOrigins.filter(item => /^Sorteado/.test(item.title)).map(item => factOrigins.indexOf(item)), [7]);
});
test('parameters say what the recipe asked, and an attribute limit says what it counts', () => {
  assert.equal(parameterText({ kind: 0, value: 1000 }), 'peso 1.000');
  assert.equal(parameterText({ kind: 7 }), 'excluída');
  assert.equal(parameterText({ kind: 5, value: 15 }, 'attribute:1'), 'mínimo 15 (natural mais investido)');
  assert.equal(parameterText({ kind: 6, value: 6 }, 'skill:athletics'), 'máximo 6');
  assert.equal(parameterText({ kind: 8, value: 10 }, 'natural:1'), 'natural convencional 10');
});
