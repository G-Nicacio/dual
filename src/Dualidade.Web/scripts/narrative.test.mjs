import test from 'node:test';
import assert from 'node:assert/strict';
import { bodyRangeText, bodyText, checkNarrativeSet, emptyBand, emptyNarrative, matchesNarrative, narrativeForm, narrativeProblem, parseNarrative } from '../src/narrative.ts';

const adult = { age: { minimum: 18, maximum: 60 }, heightMetres: { minimum: 1.5, maximum: 2 }, weightKg: { minimum: 45, maximum: 120 }, weightPerSquareMetre: { minimum: 18.5, maximum: 30 } };
const child = { age: { minimum: 8, maximum: 12 }, heightMetres: { minimum: 1.2, maximum: 1.5 }, weightKg: { minimum: 25, maximum: 50 }, weightPerSquareMetre: { minimum: 14, maximum: 22 } };
const problem = (names, ...bodies) => narrativeProblem({ ...(names && { names }), ...(bodies.length && { bodies }) });

test('em branco não sorteia nada, e meio par ou texto não é completado', () => {
  assert.deepEqual(parseNarrative(emptyNarrative()), {});
  assert.match(parseNarrative({ ...emptyNarrative(), unique: true }).problem, /digite a lista/);
  const with_ = (key, pair) => parseNarrative({ ...emptyNarrative(), bands: [{ ...emptyBand(), [key]: pair }] });
  assert.deepEqual(with_('heightMetres', [' 1,5 ', '1.75']), { recipe: { bodies: [{ heightMetres: { minimum: 1.5, maximum: 1.75 } }] } });
  for (const pair of [['18', ''], ['', '18'], ['x', '18'], ['-1', '18'], ['1e2', '900']]) assert.match(with_('age', pair).problem, /mínimo e o máximo de idade na faixa 1/, String(pair));
  assert.match(with_('age', ['30', '20']).problem, /Confira idade na faixa 1/);
  assert.match(with_('age', ['1,5', '20']).problem, /número inteiro/);
  assert.match(with_('heightMetres', ['1,555', '2']).problem, /até 2 casas/);
  // Uma segunda faixa deixada em branco é avisada, não ignorada.
  assert.match(parseNarrative({ ...emptyNarrative(), bands: [{ ...emptyBand(), age: ['1', '2'] }, emptyBand()] }).problem, /faixa 2 está sem/);
});
test('a lista aceita linhas vazias e recusa repetido', () => {
  assert.deepEqual(parseNarrative({ ...emptyNarrative(), names: ' Ana \n\nBeto\n', unique: true }).recipe, { names: ['Ana', 'Beto'], uniqueNames: true });
  assert.match(problem(['Ana', 'Beto', 'ANA']), /“ANA” aparece mais de uma vez/);
  assert.match(problem(['Ana\tBeto']), /1 a 500/); assert.match(narrativeProblem({ uniqueNames: true, bodies: [adult] }), /lista de nomes/);
  assert.match(problem([]), /1 a 500/); assert.match(problem(['a'.repeat(101)]), /1 a 500/); assert.match(problem(Array.from({ length: 501 }, (_, i) => `N${i}`)), /1 a 500/);
});
test('faixas ambíguas são recusadas com o motivo', () => {
  assert.equal(problem(null, adult, child), '');
  assert.match(problem(null, { ...adult, weightPerSquareMetre: undefined }), /pedem também a relação/);
  assert.match(problem(null, { age: adult.age, weightPerSquareMetre: adult.weightPerSquareMetre }), /pedem também a relação/);
  assert.match(problem(null, adult, { ...child, age: undefined }), /todas precisam de idade/);
  assert.match(problem(null, adult, { age: child.age }), /mesmos campos/);
  assert.match(problem(null, adult, { ...child, age: { minimum: 8, maximum: 18 } }), /se cruzam/);
  assert.match(problem(null, ...Array.from({ length: 11 }, (_, i) => ({ age: { minimum: i, maximum: i } }))), /1 a 10 faixas/);
});
test('o conjunto guardado volta ao formulário sem perder nada', () => {
  const recipe = { names: ['Ana', 'Beto'], uniqueNames: true, bodies: [child, adult] };
  assert.deepEqual(parseNarrative(narrativeForm(recipe)).recipe, recipe);
  assert.deepEqual(parseNarrative(narrativeForm({ names: ['Ana'] })).recipe, { names: ['Ana'] });
  const set = value => ({ setId: 'x', revision: 1, latestRevision: 1, name: 'Vila', recipe: value });
  assert.ok(checkNarrativeSet(set(recipe))); assert.throws(() => checkNarrativeSet(set({ names: ['Ana', 'ana'] })));
});
test('a ficha só vale com nome da lista ou digitado e corpo na mesma faixa', () => {
  const recipe = { names: ['Ana', 'Beto'], uniqueNames: true, bodies: [child, adult] };
  const body = { age: 30, heightMetres: 2, weightKg: 80 };
  const ok = (rows, typed, asked = recipe) => matchesNarrative(rows, typed, asked);
  assert.equal(ok([{ name: 'Guarda', body }, { name: 'Ana', body }], ['Guarda', '']), true);
  assert.equal(ok([{ name: 'Ana', body }], ['Guarda']), false); assert.equal(ok([{ name: 'Caio', body }], ['']), false); assert.equal(ok([{ name: 'Ana', body }], []), false);
  assert.equal(ok([{ name: 'Ana', body }, { name: 'Ana', body }], ['', null]), false); assert.equal(ok([{ name: 'ana', body }, { name: 'Ana', body }], ['ana', '']), false);
  assert.equal(ok([{ name: 'Ana', body }, { name: 'Ana', body }], ['', ''], { names: ['Ana'], bodies: [adult] }), true);
  // Idade de uma faixa com altura da outra não passa, nem peso fora da relação.
  assert.equal(ok([{ name: 'Ana', body: { ...body, age: 10 } }], ['']), false); assert.equal(ok([{ name: 'Ana', body: { ...body, weightKg: 50 } }], ['']), false); assert.equal(ok([{ name: 'Ana', body: { ...body, weightKg: 120.1 } }], ['']), false);
  assert.equal(ok([{ name: 'Ana', body: { ...body, weightKg: 74 } }], ['']), true); assert.equal(ok([{ name: 'Ana', body: { ...body, weightKg: 120 } }], ['']), true);
  assert.equal(ok([{ name: 'Ana' }], ['']), false); assert.equal(matchesNarrative([{ name: 'Guarda', body }], ['Guarda'], undefined), false); assert.equal(matchesNarrative([{ name: 'Guarda' }], ['Guarda'], undefined), true);
  assert.equal(ok([{ name: 'Guarda', body: { age: 30, heightMetres: 1.8 } }], ['Guarda'], { bodies: [{ age: adult.age }] }), false);
});
test('os textos mostram só o que existe', () => {
  assert.equal(bodyText({ age: 30, heightMetres: 1.7, weightKg: 62.5 }), '30 anos · 1,70 m · 62,5 kg'); assert.equal(bodyText({ age: 1 }), '1 ano'); assert.equal(bodyText({ age: 10.5 }), '10,5 anos');
  assert.equal(bodyRangeText({ age: { minimum: 18, maximum: 60 }, heightMetres: { minimum: 2, maximum: 2 } }), 'idade de 18 a 60 anos, altura 2 m');
});
