import test from 'node:test';
import assert from 'node:assert/strict';
import { compositeOrigins, compositeRequest, draftRows, impossibleText, matchesComposite, originChance, parseCounts, parseOrigins, partKey, recipeDifferences, samePopulation } from '../src/composite.ts';

const base = { level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
const group = (name, quantity = 2, more = {}) => ({ name, quantity, recipe: base, ...more });
const preview = (recipe, seed, count) => ({ campaignRevision: 7, seed, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, budget: {}, pending: [], masteryStatus: '', ...recipe,
  candidates: Array.from({ length: count }, (_, slot) => ({ slot, attributes: [], skills: [], masteries: [], provisionalResources: {} })) });

test('counts are read only when they are exact', () => {
  assert.deepEqual(parseCounts('3;1\n 1 ; 4 ', 'level'), [{ value: 3, count: 1 }, { value: 1, count: 4 }]);
  assert.deepEqual(parseCounts('0,5;3\n2;1', 'potential'), [{ value: .5, count: 3 }, { value: 2, count: 1 }]);
  for (const bad of ['', '1', '1;0', '1;50%', '1;2.5', '1;2\n1;3', '-1;2', '1;2;3', '1,5;2']) assert.equal(parseCounts(bad, 'level'), null, bad);
  assert.equal(parseCounts('1;1\n1,0;2', 'potential'), null);
});

test('an origin is left out only when its field is empty', () => {
  assert.deepEqual(parseOrigins({ 'pure-demon': ' 2 ', human: '3', 'pure-goddess': '' }, 'origin'), [{ origin: 'human', value: 3 }, { origin: 'pure-demon', value: 2 }]);
  // Profano é escolha individual, então nem aparece.
  assert.equal(Object.keys(compositeOrigins).length, 13); assert.ok(!('profane-authored' in compositeOrigins));
  for (const bad of [{}, { human: ' ' }, { human: '0' }, { human: '1.5' }, { human: '50%' }, { human: '-1' }, { human: '21' }, { human: '1', 'pure-demon': 'x' }, { human: '0', 'pure-demon': '1' }]) assert.equal(parseOrigins(bad, 'origin'), null, JSON.stringify(bad));
  // Peso zero é escolha e fica na lista. Só zeros, ou zero escrito de outro jeito, não é peso.
  assert.deepEqual(parseOrigins({ human: ' 0 ', 'pure-demon': '1000000' }, 'originWeight'), [{ origin: 'human', value: 0 }, { origin: 'pure-demon', value: 1000000 }]);
  for (const bad of [{}, { human: '0' }, { human: '0', 'pure-demon': '0' }, { human: '00', 'pure-demon': '1' }, { human: '1000001' }, { human: '-1', 'pure-demon': '1' }, { human: '0,5', 'pure-demon': '1' }, { human: '7', 'pure-demon': '50%' }])
    assert.equal(parseOrigins(bad, 'originWeight'), null, JSON.stringify(bad));
});

test('a request is refused with a reason instead of being adjusted', () => {
  const ask = (groups, seed = '42') => compositeRequest(groups, seed, 7);
  assert.deepEqual(ask([group(' Guardas ')]), { expectedRevision: 7, seed: '42', groups: [group('Guardas')] });
  assert.equal(ask([group('Sa\u0303o')]).groups[0].name, 'S\u00e3o');
  for (const [groups, seed] of [[[]], [[group('')]], [[group('A'), group('a')]], [[group('São'), group('SÃO')]], [[group('A', 0)]], [[group('A', 1.5)]], [[group('A', 20), group('B', 1)]],
    [Array.from({ length: 9 }, (_, i) => group(`G${i}`, 1))], [[group('A')], '-1'], [[group('A')], '18446744073709551616']]) assert.equal(typeof ask(groups, seed), 'string');
});

test('a response that hides a gap, moves a count or swaps a recipe is not shown', () => {
  const request = compositeRequest([group('Guardas', 3, { levels: [{ level: 4, count: 1 }, { level: 1, count: 2 }] }), group('Brutos', 2)], '42', 7);
  const good = () => ({ campaignRevision: 7, seed: '42', recipeVersion: '', algorithmVersion: 1, requested: 5, generated: 3, groups: [
    { name: 'Guardas', requested: 3, generated: 3, parts: [{ level: 1, requested: 2, seed: '8', preview: preview({ ...base, level: 1 }, '8', 2) }, { level: 4, requested: 1, seed: '9', preview: preview({ ...base, level: 4 }, '9', 1) }] },
    { name: 'Brutos', requested: 2, generated: 0, parts: [{ requested: 2, seed: '10', error: 'generation_quick_limits_infeasible' }] }] });
  assert.ok(matchesComposite(good(), request));
  for (const spoil of [r => { r.generated = 5; }, r => { r.requested = 3; }, r => { r.seed = '43'; }, r => { r.campaignRevision = 8; }, r => { r.groups.reverse(); }, r => { r.groups.pop(); },
    r => { r.groups[1].generated = 2; r.generated = 5; }, r => { delete r.groups[1].parts[0].error; }, r => { r.groups[0].parts[0].error = 'x'; }, r => { r.groups[0].parts.reverse(); },
    r => { r.groups[0].parts[0].requested = 1; }, r => { r.groups[0].parts[0].preview.candidates.pop(); r.groups[0].generated = 2; r.generated = 2; },
    r => { r.groups[0].parts[0].preview.level = 2; }, r => { r.groups[0].parts[1].preview.seed = '8'; }, r => { r.groups[0].parts[0].preview.potential = 2; }, r => { r.groups[0].name = 'Outro'; }]) {
    const result = good(); spoil(result); assert.equal(matchesComposite(result, request), false, String(spoil));
  }
});

test('drawn origins must follow the typed weights and never land on an impossible one', () => {
  const recipe = { ...base, level: 5, originPreset: 'pure-goddess' };
  const ask = more => compositeRequest([group('Corte', 3, { recipe, ...more })], '42', 7);
  const weights = [{ origin: 'pure-demon', weight: 2 }, { origin: 'human', weight: 7 }, { origin: 'pure-goddess', weight: 1 }];
  const part = (origin, count, seed) => ({ origin, requested: count, seed, preview: preview({ ...recipe, originPreset: origin === 'human' ? undefined : origin }, seed, count) });
  const answer = (parts, originOdds) => { const generated = parts.reduce((sum, item) => sum + (item.preview?.candidates.length ?? 0), 0);
    return { campaignRevision: 7, seed: '42', recipeVersion: '', algorithmVersion: 1, requested: 3, generated, groups: [{ name: 'Corte', requested: 3, generated, parts, ...(originOdds && { originOdds }) }] }; };
  const odds = () => [{ origin: 'human', weight: 7, requested: .7, effective: 0, drawn: 0 }, { origin: 'pure-demon', weight: 2, requested: .2, effective: 2 / 3, drawn: 2 }, { origin: 'pure-goddess', weight: 1, requested: .1, effective: 1 / 3, drawn: 1 }];
  const good = () => answer([part('pure-demon', 2, '8'), part('pure-goddess', 1, '9')], odds());
  assert.ok(matchesComposite(good(), ask({ originWeights: weights })));
  for (const spoil of [g => { delete g.originOdds; }, g => { g.originOdds[0].effective = .7; }, g => { g.originOdds[1].effective = .2; }, g => { delete g.originOdds[1].effective; }, g => { g.originOdds[0].requested = 0; },
    g => { g.originOdds[1].weight = 3; }, g => { g.originOdds.reverse(); }, g => { g.originOdds[0].origin = 'hybrid-divine-conflict'; }, g => { g.originOdds[1].drawn = 1; g.originOdds[0].drawn = 1; }, g => { g.originOdds[1].drawn = 1; g.originOdds[2].drawn = 2; }, g => { g.originOdds[1].drawn = 3; },
    g => { g.parts[0].origin = 'pure-goddess'; }, g => { delete g.parts[0].origin; }, g => { g.parts[0].preview.originPreset = 'pure-goddess'; }, g => { g.parts.reverse(); }]) {
    const result = good(); spoil(result.groups[0]); assert.equal(matchesComposite(result, ask({ originWeights: weights })), false, String(spoil));
  }
  // Nível sorteado: o nível fixo 5 não é usado, então humano é possível e a chance não muda.
  const mixed = { ...recipe, levelChoices: [{ level: 1, weight: 3 }, { level: 4, weight: 1 }] }, group2 = { recipe: mixed, originWeights: weights.slice(0, 2) };
  const drawnPart = (level, origin, seed) => { const made = preview({ ...mixed, level, originPreset: origin === 'human' ? undefined : origin }, seed, 1);
    return { origin, requested: 1, seed, preview: { ...made, candidates: made.candidates.map(row => ({ ...row, level: 1, budget: {} })) } }; };
  const both = (level, effective) => { const base = answer([drawnPart(level, 'human', '8'), drawnPart(5, 'pure-demon', '9')], [{ origin: 'human', weight: 7, requested: 7 / 9, effective, drawn: 1 }, { origin: 'pure-demon', weight: 2, requested: 2 / 9, effective: effective ? 2 / 9 : 1, drawn: 1 }]);
    base.requested = 2; base.groups[0].requested = 2; return base; };
  const drawnRequest = compositeRequest([group('Corte', 2, group2)], '42', 7);
  assert.ok(matchesComposite(both(1, 7 / 9), drawnRequest));
  assert.equal(matchesComposite(both(5, 7 / 9), drawnRequest), false); assert.equal(matchesComposite(both(1, 0), drawnRequest), false);
  const refusedPart = { requested: 1, seed: '7', error: 'generation_composite_origin_level' };
  const swapped = odds(); swapped[0].drawn = 1; swapped[1].drawn = 1;
  assert.equal(matchesComposite(answer([{ ...refusedPart, origin: 'human' }, part('pure-demon', 1, '8'), part('pure-goddess', 1, '9')], swapped), ask({ originWeights: weights })), false);
  const short = odds(); short[2].drawn = 0;
  assert.equal(matchesComposite(answer([part('pure-demon', 2, '8')], short), ask({ originWeights: weights })), false);
  const nothing = [{ origin: 'human', weight: 7, requested: 1, drawn: 0 }], refused = { requested: 3, seed: '8', error: 'generation_composite_origin_level' };
  assert.ok(matchesComposite(answer([refused], nothing), ask({ originWeights: [weights[1]] })));
  assert.equal(matchesComposite(answer([refused], [{ ...nothing[0], effective: 0 }]), ask({ originWeights: [weights[1]] })), false);
  // Nível sorteado malformado: só a resposta sem chance e sem sorteado vale, e o outro grupo do lote continua aceito.
  for (const levelChoices of [[{ level: 1, weight: 1 }, { level: 5, weight: 1 }], [{ level: 1, weight: 0 }], [{ level: 1, weight: 1 }, { level: 1, weight: 2 }], []]) {
    const two = compositeRequest([group('Torta', 3, { recipe: { ...recipe, levelChoices }, originWeights: weights }), group('Corte', 3, { recipe, originWeights: weights })], '42', 7);
    const both = originOdds => { const right = good(); return { ...right, requested: 6, groups: [{ name: 'Torta', requested: 3, generated: 0, parts: [{ requested: 3, seed: '6', error: 'invalid_generation_quick_levels' }], originOdds }, right.groups[0]] }; };
    const honest = odds().map(row => ({ ...row, effective: undefined, drawn: 0 }));
    assert.ok(matchesComposite(both(honest), two), JSON.stringify(levelChoices));
    assert.equal(matchesComposite(both(honest.map(row => ({ ...row, effective: row.requested }))), two), false);
    assert.equal(matchesComposite(both(honest.map((row, index) => ({ ...row, drawn: index === 0 ? 3 : 0 }))), two), false);
  }
  // Cota exata: a origem impossível fica vazia com o motivo, e não vira outra.
  const exact = ask({ origins: [{ origin: 'pure-demon', count: 1 }, { origin: 'human', count: 2 }] });
  assert.ok(matchesComposite(answer([{ ...refused, origin: 'human', requested: 2 }, part('pure-demon', 1, '9')]), exact));
  assert.equal(matchesComposite(answer([{ ...refused, origin: 'hybrid-divine-conflict', requested: 2 }, part('pure-demon', 1, '9')]), exact), false);
  assert.equal(matchesComposite(answer([part('human', 2, '8'), part('pure-demon', 1, '9')]), exact), false);
  assert.equal(matchesComposite(answer([part('pure-demon', 1, '9'), { ...refused, origin: 'human', requested: 2 }]), exact), false);
  assert.equal(matchesComposite(answer([{ ...refused, origin: 'human', requested: 2 }, part('pure-demon', 1, '9')], odds()), exact), false);
  assert.deepEqual(recipeDifferences([group('A', 1, { origins: [{ origin: 'human', count: 1 }] }), group('B', 1, { originWeights: [{ origin: 'human', weight: 1 }] })]), ['origin']);
});

test('drafts carry the group in the name without repeating a number', () => {
  const parts = [{ level: 1, requested: 2, seed: '8', error: 'x' }, { level: 4, requested: 1, seed: '9', preview: preview(base, '9', 1) }];
  assert.deepEqual(draftRows({ name: 'Guardas', requested: 3, generated: 1, parts }, parts[1]).map(row => [row.slot, row.name, row.selected]), [[0, 'Guardas 3', false]]);
});

test('a part keeps its draft address across campaign revisions, but never shares it with another population', () => {
  const part = (change = {}) => ({ level: 2, requested: 2, seed: '8', preview: { ...preview(base, '8', 2), ...change } });
  const key = partKey('Guardas', part());
  assert.equal(partKey('Guardas', part({ campaignRevision: 9 })), key);
  assert.ok(samePopulation(part().preview, part({ campaignRevision: 9 }).preview));
  for (const other of [partKey('Vigias', part()), partKey('Guardas', part({ seed: '9' })), partKey('Guardas', part({ level: 3 })), partKey('Guardas', part({ potential: 2 })),
    partKey('Guardas', part({ limits: { skills: [{ id: 'medicine', excluded: true }] } })), partKey('Guardas', { ...part(), preview: preview(base, '8', 3) })]) assert.notEqual(other, key);
});

test('only what differs between recipes is listed, and an exact count differs from a fixed value', () => {
  assert.deepEqual(recipeDifferences([group('A'), group('B', 5)]), []);
  assert.deepEqual(recipeDifferences([group('A'), { ...group('B'), recipe: { ...base, variability: .5 } }, group('C', 2, { levels: [{ level: 2, count: 2 }] })]), ['level', 'variability']);
});

test('peso zero numa origem possível é escolha, e só a origem que o nível impede é impossível', () => {
  const row = (origin, weight, requested, effective, drawn = 0) => ({ origin, weight, requested, ...(effective !== undefined && { effective }), drawn });
  const court = { ...group('Corte', 1), recipe: { ...base, level: 5, originPreset: 'pure-demon' } };
  const mixed = [row('human', 3, .75, 0), row('pure-demon', 1, .25, 1, 1), row('pure-goddess', 0, 0, 0)];
  assert.deepEqual(mixed.map(item => originChance(court, item)), ['impossível neste nível', '100%', 'peso zero, sem chance']);
  assert.match(impossibleText(court, mixed), /foi dividida entre as origens possíveis/);
  const nothing = [row('human', 1, 1), row('pure-demon', 0, 0)];
  assert.deepEqual(nothing.map(item => originChance(court, item)), ['impossível neste nível', 'peso zero, sem chance']);
  assert.match(impossibleText(court, nothing), /têm peso zero, então nada foi sorteado/);
  assert.match(impossibleText(court, [row('human', 1, 1)]), /Nenhuma origem escolhida é possível/);
  // A impossível já tinha peso zero: não havia chance para dividir.
  assert.doesNotMatch(impossibleText(court, [row('human', 0, 0, 0), row('pure-demon', 1, 1, 1, 1)]), /dividida|sorteado/);
  // No nível 2, ou com nível sorteado, ninguém é impossível.
  for (const recipe of [base, { ...court.recipe, levelChoices: [{ level: 1, weight: 1 }] }]) {
    assert.equal(originChance({ ...court, recipe }, row('human', 0, 0, 0)), 'peso zero, sem chance'); assert.equal(impossibleText({ ...court, recipe }, mixed), '');
  }
  assert.equal(originChance(court, row('pure-demon', 1, 1)), 'nada foi sorteado');

  const answer = (odds, part) => ({ campaignRevision: 7, seed: '42', recipeVersion: '', algorithmVersion: 1, requested: 1, generated: part.preview ? 1 : 0, groups: [{ name: 'Corte', requested: 1, generated: part.preview ? 1 : 0, parts: [part], originOdds: odds }] });
  const ask = odds => compositeRequest([{ ...court, originWeights: odds.map(({ origin, weight }) => ({ origin, weight })) }], '42', 7);
  const demon = { origin: 'pure-demon', requested: 1, seed: '8', preview: preview(court.recipe, '8', 1) }, empty = { requested: 1, seed: '8', error: 'generation_composite_origin_weightless' };
  assert.ok(matchesComposite(answer(mixed, demon), ask(mixed))); assert.ok(matchesComposite(answer(nothing, empty), ask(nothing)));
  const stolen = mixed.map((item, index) => ({ ...item, drawn: [0, 0, 1][index] }));
  assert.equal(matchesComposite(answer(stolen, { ...demon, origin: 'pure-goddess', preview: preview({ ...court.recipe, originPreset: 'pure-goddess' }, '8', 1) }), ask(mixed)), false);
});
