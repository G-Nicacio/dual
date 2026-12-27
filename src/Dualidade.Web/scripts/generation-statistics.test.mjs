import test from 'node:test';
import assert from 'node:assert/strict';
import { distribution, pairedMetrics, potentialOdds, levelOdds, stockOdds, skillOdds, chanceText, exclusionText, refusalCause, matchesOdds, matchesLimitCheck, conflictText, pinCheckFor, pinConflictText } from '../src/generationStatistics.ts';
import { initialReview, applyReview, editIdentity, selectedExport } from '../src/generationReview.ts';
const row = (slot, hp, energy) => ({ slot, attributes: [], skills: [], masteries: null, provisionalResources: { hpMaximum: hp, reserve: energy } });
const preview = { candidates: [row(0, 0, 30), row(1, 10, 20), row(2, 20, 10), row(3, 30, 0)] };
const rows = initialReview(preview);
test('interpolated percentiles and population deviation use all measured observations', () => {
  const s = distribution(preview, rows, 'hp', 3).summary;
  assert.equal(s.p05, 1.5000000000000002); assert.equal(s.p25, 7.5); assert.equal(s.median, 15);
  assert.equal(s.p75, 22.5); assert.ok(Math.abs(s.p95 - 28.5) < 1e-10); assert.equal(s.deviation, Math.sqrt(125));
});
test('histogram bins partition boundaries and include maximum exactly once', () => {
  const d = distribution(preview, rows, 'hp', 3);
  assert.deepEqual(d.bins.map(b => b.count), [1, 1, 2]); assert.equal(d.bins.reduce((n, b) => n + b.count, 0), d.measured);
  assert.deepEqual(d.bins.map(b => [b.lower, b.upper]), [[0, 10], [10, 20], [20, 30]]);
});
test('constant and singleton populations have a single occupied bin and zero deviation', () => {
  const p = { candidates: [row(0, 7, 0), row(1, 7, 0)] };
  for (const sample of [initialReview(p), initialReview(p).slice(0, 1)]) {
    const d = distribution(p, sample, 'hp', 8); assert.equal(d.summary.deviation, 0);
    assert.deepEqual(d.bins, [{ lower: 7, upper: 7, count: sample.length }]);
  }
});
test('missing and empty samples are not zero filled; bin count is bounded', () => {
  const d = distribution({ candidates: [row(0, NaN, 1), row(2, 20, 1)] }, rows, 'hp', 5);
  assert.equal(d.measured, 1); assert.equal(d.total, 4); assert.equal(d.summary.min, 20);
  assert.equal(distribution(preview, [], 'hp', 3).summary, null);
  assert.throws(() => distribution(preview, rows, 'hp', 0)); assert.throws(() => distribution(preview, rows, 'hp', 13));
});
test('Pearson pairs by slot, supports negative and positive correlation', () => {
  const p = pairedMetrics(preview, [...rows].reverse(), 'hp', 'energy');
  assert.equal(p.correlation, -1); assert.deepEqual(p.points.map(p => p.slot), [3, 2, 1, 0]);
  assert.equal(pairedMetrics(preview, rows, 'hp', 'hp').correlation, 1);
});
test('incomplete pairs, constant metrics and insufficient samples remain explicit', () => {
  const p = { candidates: [row(0, 10, 7), row(1, 20, 7), row(2, 30, NaN)] };
  const result = pairedMetrics(p, rows, 'hp', 'energy'); assert.equal(result.points.length, 2); assert.equal(result.total, 4);
  assert.equal(result.reason, 'constant_metric'); assert.equal(result.correlation, null);
  assert.equal(pairedMetrics(p, rows.slice(0, 1), 'hp', 'energy').reason, 'insufficient_pairs');
});
test('manual identities preserve slot and mechanical data; duplicate names allowed', () => {
  const a = editIdentity(rows, 0, { name: 'Capitão', description: 'Manual' });
  const b = editIdentity(a, 1, { name: 'Capitão', description: '' });
  assert.equal(rows[0].identity, undefined); assert.equal(b[0].identity.name, b[1].identity.name);
  assert.equal(b[0].slot, 0); assert.equal(preview.candidates[0].provisionalResources.hpMaximum, 0);
  assert.equal(editIdentity(b, 0, { name: 'a'.repeat(121), description: '' }), b);
  assert.equal(editIdentity(b, 99, { name: 'x', description: '' }), b);
});
test('manual identity is exported only for selected active rows, never into CSV formulas', () => {
  let a = editIdentity(rows, 0, { name: '=SUM(1,2)', description: 'GM' });
  a = editIdentity(a, 1, { name: 'Private excluded', description: '' });
  a = applyReview(a, 'select', [0, 1]); a = applyReview(a, 'discard', [1]);
  assert.equal(editIdentity(a, 1, { name: 'blocked', description: '' }), a);
  const data = selectedExport(preview, a); const parsed = JSON.parse(data.json);
  assert.deepEqual(parsed.manualIdentity, [{ slot: 0, name: '=SUM(1,2)', description: 'GM', provenance: 'manual' }]);
  assert.ok(!data.csv.includes('SUM')); assert.ok(!data.json.includes('Private excluded'));
  assert.equal(applyReview(a, 'restore', [1])[1].identity.name, 'Private excluded');
});

const oddsOf = (...status) => ({ campaignRevision: 9, potentials: [{ potential: .5, weight: 7 }, { potential: 1, weight: 2 }, { potential: 2, weight: 1 }].map((row, i) => ({ ...row, status: status[i] })), skills: { status: 1, drawnPoints: 0, skills: [] } });
const drawn = values => ({ candidates: values.map((potential, slot) => ({ slot, ...(potential === null ? {} : { genetics: { potential } }) })) });
const near = (actual, expected) => actual.forEach((value, i) => expected[i] === null ? assert.equal(value, null) : assert.ok(Math.abs(value - expected[i]) < 1e-12, `${value} != ${expected[i]}`));
test('QA-01: efetiva renormaliza só o que cabe; excluído e desconhecido não são zero', () => {
  const all = potentialOdds(oddsOf(0, 0, 0)); near(all.rows.map(row => row.effectiveShare), [.7, .2, .1]); near(all.rows.map(row => row.requestedShare), [.7, .2, .1]);
  const some = potentialOdds(oddsOf(1, 0, 0)); near(some.rows.map(row => row.requestedShare), [.7, .2, .1]); near(some.rows.map(row => row.effectiveShare), [null, 2 / 3, 1 / 3]); assert.equal(some.feasible, 3); assert.equal(some.requested, 10);
  const unknown = potentialOdds(oddsOf(2, 0, 1)); near(unknown.rows.map(row => row.effectiveShare), [null, null, null]); assert.equal(unknown.feasible, null);
  const none = potentialOdds(oddsOf(1, 1, 1)); near(none.rows.map(row => row.effectiveShare), [null, null, null]); assert.equal(none.feasible, 0);
});
test('observada conta o lote inteiro: zero medido, ausência e consulta sem lote são diferentes', () => {
  const seen = potentialOdds(oddsOf(0, 0, 0), drawn([.5, .5, 1, null]));
  assert.deepEqual(seen.rows.map(row => row.observed), [2, 1, 0]); assert.equal(seen.generated, 4); assert.equal(seen.measured, 3);
  assert.deepEqual(potentialOdds(oddsOf(0, 0, 0), drawn([null])).rows.map(row => row.observed), [null, null, null]);
  assert.deepEqual(potentialOdds(oddsOf(0, 0, 0)).rows.map(row => row.observed), [null, null, null]);
});
const stocked = values => ({ candidates: values.map((energyStock, slot) => ({ slot, ...(energyStock === null ? {} : { genetics: { potential: 1, energyStock } }) })) });
test('estoque: as faixas cobrem cada inteiro uma vez e a pedida é a contagem exata', () => {
  const odds = stockOdds({ minimum: 500, maximum: 1500, status: 0 });
  assert.equal(odds.values, 1001); assert.deepEqual(odds.rows.map(row => [row.lower, row.upper, row.count]), [[500, 750, 251], [751, 1000, 250], [1001, 1250, 250], [1251, 1500, 250]]);
  near(odds.rows.map(row => row.requestedShare), [251 / 1001, 250 / 1001, 250 / 1001, 250 / 1001]); near(odds.rows.map(row => row.effectiveShare), odds.rows.map(row => row.requestedShare));
  assert.deepEqual(stockOdds({ minimum: 7, maximum: 7, status: 0 }).rows.map(row => [row.lower, row.upper, row.requestedShare]), [[7, 7, 1]]);
  assert.deepEqual(stockOdds({ minimum: 0, maximum: 2, status: 0 }).rows.map(row => [row.lower, row.upper]), [[0, 0], [1, 1], [2, 2]]);
  for (const maximum of [3, 4, 5, 6, 1e9]) { const { rows, values } = stockOdds({ minimum: 0, maximum, status: 0 }); assert.equal(rows.reduce((sum, row) => sum + row.count, 0), values); assert.equal(rows.at(-1).upper, maximum); rows.slice(1).forEach((row, i) => assert.equal(row.lower, rows[i].upper + 1)); }
});
test('estoque: excluído ou desconhecido fica sem efetiva, e observada não confunde zero com ausência', () => {
  for (const status of [1, 2]) near(stockOdds({ minimum: 0, maximum: 3, status }).rows.map(row => row.effectiveShare), [null, null, null, null]);
  const range = { minimum: 0, maximum: 3, status: 0 }, seen = stockOdds(range, stocked([0, 0, 3, null]));
  assert.deepEqual(seen.rows.map(row => row.observed), [2, 0, 0, 1]); assert.equal(seen.generated, 4); assert.equal(seen.measured, 3);
  assert.deepEqual(stockOdds(range, stocked([null])).rows.map(row => row.observed), [null, null, null, null]);
});
test('a resposta precisa trazer a mesma faixa de estoque pedida', () => {
  const reply = stock => ({ campaignRevision: 9, potentials: [], skills: { status: 1, drawnPoints: 0, skills: [] }, ...(stock ? { stock } : {}) }), genetics = { stockRange: { minimum: 5, maximum: 9 } };
  assert.equal(matchesOdds(reply({ minimum: 5, maximum: 9, status: 0 }), genetics, 9), true);
  for (const stock of [undefined, { minimum: 4, maximum: 9, status: 0 }, { minimum: 5, maximum: 8, status: 0 }, { minimum: 5, maximum: 9, status: 3 }]) assert.equal(matchesOdds(reply(stock), genetics, 9), false);
  assert.equal(matchesOdds({ ...oddsOf(0, 0, 0), stock: { minimum: 5, maximum: 9, status: 0 } }, { potentialChoices: [{ potential: 2, weight: 1 }, { potential: .5, weight: 7 }, { potential: 1, weight: 2 }] }, 9), false);
});
const chance = { id: 'stealth', weight: 4, firstPoint: .2, maximum: 10, mean: 3.5, atLeastOne: .9, atMaximum: .01 };
test('perícias: a observada ignora quem foi fixado à mão e não confunde zero com ausência', () => {
  const preview = { candidates: [0, 1, 2].map(slot => ({ slot, skills: [{ id: 'stealth', points: [0, 4, 9][slot] }] })), seedOverrides: [{ slot: 2, skillPins: [{ id: 'athletics', points: 1 }] }, { slot: 1, skillsSeed: '7' }] };
  const seen = skillOdds({ status: 0, drawnPoints: 9, skills: [chance] }, preview);
  assert.equal(seen.generated, 3); assert.equal(seen.measured, 2); assert.equal(seen.rows[0].observedMean, 2); assert.equal(seen.rows[0].observedAtLeastOne, 1);
  assert.equal(seen.chosen, 1);
  const none = skillOdds({ status: 0, drawnPoints: 9, skills: [chance, { ...chance, id: 'insight' }] }, { candidates: [{ slot: 0, skills: [{ id: 'stealth', points: 0 }] }] });
  assert.equal(none.rows[0].observedAtLeastOne, 0); assert.equal(none.rows[1].observedAtLeastOne, null); assert.equal(none.rows[1].observedMean, null);
  assert.equal(skillOdds({ status: 0, drawnPoints: 9, skills: [chance] }).rows[0].observedMean, null);
});
test('quase zero não é 0% e quase certo não é 100%, por menor que seja a diferença', () => {
  for (const value of [5e-324, 1e-13, .00009]) assert.equal(chanceText(value), 'menos de 0,01%');
  for (const value of [1 - 2 ** -53, 1 - 1e-13, .99991]) assert.equal(chanceText(value), 'mais de 99,99%');
  assert.deepEqual([0, 1, .5, .0001].map(chanceText), ['0%', '100%', '50%', '0,01%']);
});
test('a resposta precisa trazer as perícias com chances válidas, ou dizer que não calculou', () => {
  const reply = skills => ({ campaignRevision: 9, potentials: [], ...(skills ? { skills } : {}) });
  assert.equal(matchesOdds(reply({ status: 0, drawnPoints: 9, skills: [chance] }), undefined, 9), true); assert.equal(matchesOdds(reply({ status: 2, drawnPoints: 0, skills: [] }), undefined, 9), true);
  for (const skills of [undefined, { status: 0, drawnPoints: 9, skills: [] }, { status: 2, drawnPoints: 0, skills: [chance] }, { status: 3, drawnPoints: 0, skills: [] }, { status: 0, drawnPoints: 9, skills: [{ ...chance, atLeastOne: 1.1 }] },
    { status: 0, drawnPoints: 9, skills: [{ ...chance, atMaximum: null }] }, { status: 0, drawnPoints: 9, skills: [{ ...chance, mean: 11 }] }]) assert.equal(matchesOdds(reply(skills), undefined, 9), false);
  // Sem ponto a sortear, não existe chance no primeiro ponto; com sorteio, quem está no máximo também não tem.
  const still = { ...chance, firstPoint: null };
  for (const drawnPoints of [0, 9]) assert.equal(matchesOdds(reply({ status: 0, drawnPoints, skills: [still] }), undefined, 9), true);
  assert.equal(matchesOdds(reply({ status: 0, drawnPoints: 0, skills: [chance] }), undefined, 9), false);
  assert.equal(matchesOdds(reply({ status: 0, skills: [chance] }), undefined, 9), false);
});
test('a resposta precisa trazer os mesmos Potenciais, pesos e revisão', () => {
  const genetics = { potentialChoices: [{ potential: 2, weight: 1 }, { potential: .5, weight: 7 }, { potential: 1, weight: 2 }] };
  assert.equal(matchesOdds(oddsOf(0, 1, 2), genetics, 9), true); assert.equal(matchesOdds(oddsOf(0, 1, 2), genetics, 8), false);
  assert.equal(matchesOdds(oddsOf(0, 1, 3), genetics, 9), false); assert.equal(matchesOdds(oddsOf(0, 0, 0), undefined, 9), false);
  assert.equal(matchesOdds(oddsOf(0, 0, 0), { potentialChoices: genetics.potentialChoices.slice(1) }, 9), false);
});

const names = ref => ref.skill ?? ['FOR', 'VEL'][ref.attribute];
test('conferência dos limites só aceita o que foi pedido, sem culpado inventado', () => {
  const limits = { attributes: [{ kind: 0, minimum: 9 }, { kind: 1, maximum: 3 }], skills: [{ id: 'stealth', excluded: true }, { id: 'insight', weight: 3 }] };
  const found = (group, ...singles) => ({ campaignRevision: 4, potentials: [{ potential: .5, status: 1, conflicts: [{ group, singles, fitsWithoutMinimums: true, fitsWithoutCeilings: false }] }, { potential: 2, status: 0, conflicts: [] }] });
  const ok = (check, revision = 4, potentials = [2, .5]) => matchesLimitCheck(check, limits, potentials, revision);
  assert.equal(ok(found(0, { side: 0, attribute: 0 }, { side: 1, attribute: 1 })), true); assert.equal(ok(found(1, { side: 2, skill: 'stealth' })), true); assert.equal(ok(found(0)), true);
  assert.equal(ok(found(0), 5), false); assert.equal(ok(found(0), 4, [2]), false);
  for (const wrong of [found(0, { side: 1, attribute: 0 }), found(0, { side: 0, attribute: 5 }), found(0, { side: 2, attribute: 0 }), found(1, { side: 0, attribute: 0 }), found(1, { side: 2, skill: 'insight' }), found(1, { side: 1, skill: 'medicine' })]) assert.equal(ok(wrong), false);
  const blank = found(0); blank.potentials[0].conflicts = []; assert.equal(ok(blank), false);
  const extra = found(0); extra.potentials[1].conflicts = extra.potentials[0].conflicts; assert.equal(ok(extra), false);
});
test('texto do conflito distingue um limite, qualquer um deles e nenhum sozinho', () => {
  const text = (group, singles, low, high) => conflictText({ group, singles, fitsWithoutMinimums: low, fitsWithoutCeilings: high }, names);
  assert.equal(text(0, [{ side: 0, attribute: 0 }], true, false), 'Atributos: não cabem. Retirar só este limite resolve o grupo: mínimo de FOR.');
  assert.equal(text(1, [{ side: 1, skill: 'a' }, { side: 2, skill: 'b' }], false, true), 'Perícias: não cabem. Retirar só um destes, qualquer um, resolve o grupo: máximo de a, exclusão de b.');
  assert.equal(text(0, [], true, false), 'Atributos: não cabem, e retirar um limite só não resolve. Caberiam sem nenhum mínimo.');
  assert.equal(text(1, [], false, true), 'Perícias: não cabem, e retirar um limite só não resolve. Caberiam sem nenhum máximo nem exclusão.');
  assert.equal(text(0, [], false, false), 'Atributos: não cabem, e retirar um limite só não resolve. Há conflito nos mínimos e também nos máximos.');
  assert.equal(text(0, [], true, true), 'Atributos: não cabem, e retirar um limite só não resolve. Caberiam sem nenhum mínimo, ou sem nenhum máximo.');
});

const pinLimits = { attributes: [{ kind: 0, minimum: 7 }, { kind: 1, maximum: 9 }], skills: [{ id: 'stealth', maximum: 1 }, { id: 'medicine', excluded: true }] };
test('conferência de valor fixado só aceita o candidato pedido e limites que foram pedidos', () => {
  const answer = (row, extra = {}) => ({ campaignRevision: 4, potentials: [], pinned: [row], ...extra });
  const row = { slot: 2, status: 1, conflicts: [{ group: 1, limits: [{ side: 1, skill: 'stealth' }, { side: 2, skill: 'medicine' }] }] };
  const read = check => pinCheckFor(check, pinLimits, 2, 4);
  assert.equal(read(answer(row)), row);
  assert.deepEqual(read(answer({ slot: 2, status: 2, conflicts: [] })), { slot: 2, status: 2, conflicts: [] });
  assert.ok(read(answer({ ...row, conflicts: [{ group: 0, limits: [] }] })));
  for (const wrong of [answer(row, { campaignRevision: 5 }), answer(row, { pinned: undefined }), answer(row, { pinned: [row, row] }), answer({ ...row, slot: 1 }),
    answer({ ...row, status: 0 }), answer({ ...row, conflicts: [] }), answer({ ...row, status: 3 }),
    answer({ ...row, conflicts: [{ group: 1, limits: [{ side: 0, skill: 'stealth' }] }] }), answer({ ...row, conflicts: [{ group: 0, limits: [{ side: 1, skill: 'stealth' }] }] })])
    assert.equal(read(wrong), null);
});
test('texto do valor fixado mostra os dois lados sem escolher um culpado', () => {
  const source = { candidates: [{ slot: 2, attributes: [{ kind: 0, natural: 1, invested: 9 }] }] };
  const seed = { slot: 2, attributePins: [{ kind: 0, invested: 4 }], skillPins: [{ id: 'stealth', points: 2 }, { id: 'medicine', points: 3 }] };
  const text = (group, limits) => pinConflictText({ group, limits }, pinLimits, source, seed, ref => ref.skill ?? ['FOR', 'VEL'][ref.attribute]);
  assert.deepEqual(text(1, [{ side: 1, skill: 'stealth' }, { side: 2, skill: 'medicine' }]), ['stealth: máximo 1, e o valor fixado é 2.', 'medicine: excluída, e o valor fixado é 3.']);
  assert.deepEqual(text(0, [{ side: 0, attribute: 0 }, { side: 1, attribute: 1 }]), ['FOR: mínimo 7, e o valor fixado é 5.', 'VEL: máximo 9. Não cabe com os outros valores fixados.']);
  assert.deepEqual(text(1, []), ['Perícias: cada limite cabe sozinho com os valores fixados, mas não todos juntos.']);
});

test('sorteio de nível: resposta confere pesos, e nível ausente não vira o da receita', () => {
  const levels = [{ level: 1, weight: 3 }, { level: 4, weight: 1 }];
  const reply = (rows, skills = { status: 2, drawnPoints: 0, skills: [] }) => ({ campaignRevision: 9, potentials: [], skills, ...(rows ? { levels: rows } : {}) });
  const rows = (...status) => levels.map((item, i) => ({ ...item, status: status[i] }));
  assert.equal(matchesOdds(reply(rows(0, 1)), undefined, 9, levels), true);
  assert.equal(matchesOdds(reply(), undefined, 9), true);
  for (const [answer, asked] of [[reply(rows(0, 0)), undefined], [reply(), levels], [reply(rows(0, 3)), levels], [reply(rows(0, 0).slice(1)), levels],
    [reply([{ level: 1, weight: 2, status: 0 }, { level: 4, weight: 1, status: 0 }]), levels]]) assert.equal(matchesOdds(answer, undefined, 9, asked), false);
  // Chance de perícia com nível sorteado ainda não existe: número vindo assim é recusado.
  const chance = { id: 'a', weight: 1, firstPoint: .5, maximum: 10, mean: 1, atLeastOne: .5, atMaximum: 0 };
  assert.equal(matchesOdds(reply(rows(0, 0), { status: 0, drawnPoints: 9, skills: [chance] }), undefined, 9, levels), false);

  const population = { level: 2, levelChoices: levels, candidates: [{ slot: 0, level: 4 }, { slot: 1, level: 1 }, { slot: 2, level: 1 }, { slot: 3 }] };
  const table = levelOdds(rows(0, 0), population);
  assert.deepEqual([table.requested, table.feasible, table.generated, table.measured], [4, 4, 4, 3]);
  assert.deepEqual(table.rows.map(item => [item.level, item.requestedShare, item.effectiveShare, item.observed]), [[1, .75, .75, 2], [4, .25, .25, 1]]);
  assert.deepEqual(levelOdds(rows(1, 0)).rows.map(item => [item.effectiveShare, item.observed]), [[null, null], [1, null]]);
  assert.equal(levelOdds(rows(2, 0)).feasible, null);
  // Nível que não paga o Vox sai com o motivo, e o que sobra fica com a chance inteira.
  const short = [{ ...levels[0], status: 1, cause: 'generation_vox_mastery_budget' }, { ...levels[1], status: 0 }];
  assert.equal(matchesOdds(reply(short), undefined, 9, levels), true); assert.deepEqual(levelOdds(short).rows.map(item => item.effectiveShare), [null, 1]);
  assert.match(exclusionText(short[0].cause), /^excluído: o posto de Vox/); assert.equal(exclusionText(), 'excluído pelos limites'); assert.match(refusalCause('generation_quick_limits_infeasible'), /limites/); assert.match(refusalCause('x'), /sorteio/);
});
test('conferência de limites com nível sorteado exige um resultado por par, na ordem', () => {
  const limits = { attributes: [{ kind: 0, minimum: 9 }] }, levels = [{ level: 1, weight: 3 }, { level: 4, weight: 1 }];
  const reply = pairs => ({ campaignRevision: 4, potentials: pairs.map(([level, potential]) => ({ potential, status: 0, conflicts: [], ...(level ? { level } : {}) })) });
  const all = [[1, .5], [1, 2], [4, .5], [4, 2]];
  assert.equal(matchesLimitCheck(reply(all), limits, [2, .5], 4, levels), true);
  assert.equal(matchesLimitCheck(reply([[0, .5], [0, 2]]), limits, [2, .5], 4), true);
  for (const wrong of [all.slice(1), [[0, .5], [0, 2]], [[2, .5], [1, 2], [4, .5], [4, 2]]]) assert.equal(matchesLimitCheck(reply(wrong), limits, [2, .5], 4, levels), false);
  assert.equal(matchesLimitCheck(reply(all), limits, [2, .5], 4), false);
  // Excluído sem limite culpado só com o motivo escrito; motivo e limite juntos, ou motivo em quem cabe, não.
  const one = change => matchesLimitCheck({ campaignRevision: 4, potentials: [{ potential: 1, conflicts: [], ...change }] }, limits, [1], 4), cause = 'generation_vox_mastery_budget';
  assert.ok(one({ status: 1, cause })); assert.ok(one({ status: 2, cause })); assert.equal(one({ status: 1 }), false); assert.equal(one({ status: 0, cause }), false);
  assert.equal(one({ status: 1, cause, conflicts: [{ group: 0, singles: [{ side: 0, attribute: 0 }], fitsWithoutMinimums: true, fitsWithoutCeilings: false }] }), false);
});
