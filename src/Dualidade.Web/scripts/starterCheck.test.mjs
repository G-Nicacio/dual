import test from 'node:test';
import assert from 'node:assert/strict';
import { checkSummary, matchesCheck } from '../src/starterCheck.ts';

const answer = (...errors) => ({ draftRevision: 3, candidates: errors.map((error, slot) => ({ slot, ...(error && { error }) })) });
test('a conferência só vale para esta seleção e esta revisão', () => {
  assert.ok(matchesCheck(answer('x', undefined), 3, [1, 0])); assert.equal(matchesCheck(answer('x', undefined), 2, [0, 1]), false); assert.equal(matchesCheck(answer('x'), 3, [0, 1]), false);
  assert.equal(matchesCheck({ draftRevision: 3, candidates: [{ slot: 0, error: '' }] }, 3, [0]), false);
});
test('o resumo diz se o problema é de alguns, de todos ou do conjunto', () => {
  assert.match(checkSummary(answer('x', undefined, undefined)), /^2 de 3 fecham com este pedido, e um não fecha/); assert.match(checkSummary(answer('x', 'y', undefined)), /e 2 não fecham/);
  assert.match(checkSummary(answer('x', 'x')), /^Nenhum/); assert.match(checkSummary(answer(undefined, undefined)), /^Todos fecham/);
  const joint = { ...answer(undefined, undefined, 'x'), together: 'y' };
  assert.ok(matchesCheck(joint, 3, [0, 1, 2])); assert.equal(matchesCheck({ ...answer(undefined, 'x'), together: 'y' }, 3, [0, 1]), false); assert.equal(matchesCheck({ ...joint, together: '' }, 3, [0, 1, 2]), false);
  assert.match(checkSummary(joint), /^2 de 3 fecham.*um não fecha\. Os que fecham sozinhos ainda não fecham juntos\.$/); assert.match(checkSummary({ ...answer(undefined, undefined), together: 'y' }), /não fecha é o conjunto/);
});
