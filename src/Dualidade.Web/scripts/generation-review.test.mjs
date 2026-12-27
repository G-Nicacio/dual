import test from 'node:test';
import assert from 'node:assert/strict';
import { racialText, injuryText, injuryToday, parseLevelsForm, normalizeLevels, respectsLevels, candidateLevel, levelLabel, naturalPlan, withoutNatural, matchesNaturalPlan, topByMetric, selectOnly, parseLimitsForm, normalizeQuickLimits, limitText, weighsAttributes, editInitial, parseInitial, toDraftRows, fromDraftRows, sameDraftRows, sameInitial, respectsLimits, initialReview, applyReview, filterReview, compareMetric, selectedExport, stageSeeds, respectsStageLocks, startReviewHistory, recordReview, undoReview, redoReview, restoreReviewCheckpoint, duplicateReview, reviewHistoryLimit, exportQuickTemplate, parseQuickTemplate, quickTemplateRequest, matchesQuickTemplate, assistedReleaseOptions, assistedStagePlan, assistedStageChanges, transferValues, manualTransferPlan, matchesManualTransfer, valueOrigin, conventionalMasteries, normalizeQuickGenetics, parseGeneticsForm, canConfirmOrigin, originLevelCap, supportsInitialVox, supportsInitialRelic, originPresets, validHighRelicChoices, highRelicSelection, validProfaneChoices, profaneSelection, validAvatarChoices, avatarSelection, matchesAvatarPreparation, supportsFirstEcho, validFirstEchoChoices, firstEchoSelection, matchesFirstEchoPreparation, validImmortalChoices, immortalSelection, matchesImmortalPreparation } from '../src/generationReview.ts';
const row = (slot, hp) => ({ slot, attributes: [{ kind: 0, base: hp }], skills: [], masteries: null,
  provisionalResources: { hpMaximum: hp, reserve: 0, limit: 0, passivePool: 0 } });
const preview = { campaignRevision: 3, recipeVersion: 'v2', algorithmVersion: 1, seed: '18446744073709551615',
  level: 1, potential: 1, energyStock: 0, variability: 0, specialization: 0, primary: [], secondary: [],
  budget: {}, pending: ['confirmation', 'power_index'], masteryStatus: 'policy_conflict', candidates: [row(0, 10), row(1, 30), row(2, 30)] };
test('review selection is explicit, immutable and not reset by a filter', () => {
  const initial = initialReview(preview);
  const selected = applyReview(initial, 'select', [0, 2]);
  assert.deepEqual(filterReview(selected, 'selected').map(r => r.slot), [0, 2]);
  assert.equal(filterReview(selected, 'favorites').length, 0);
  assert.equal(initial.some(r => r.selected), false);
});
test('discard clears selection and favorite; restoring does not revive them', () => {
  let rows = applyReview(initialReview(preview), 'favorite', [0]);
  rows = applyReview(rows, 'select', [0]);
  rows = applyReview(rows, 'discard', [0]);
  assert.deepEqual(filterReview(rows, 'discarded'), [{ slot: 0, favorite: false, selected: false, discarded: true }]);
  assert.equal(filterReview(rows, 'active').length, 2);
  rows = applyReview(rows, 'restore', [0]);
  assert.equal(filterReview(rows, 'selected').length, 0);
  assert.equal(filterReview(rows, 'favorites').length, 0);
});
test('unknown, duplicate and discarded selections cannot partially modify the review', () => {
  const rows = applyReview(initialReview(preview), 'discard', [1]);
  for (const ids of [[0, 1], [0, 99], [0, 0], []]) assert.equal(applyReview(rows, 'select', ids), rows);
  assert.throws(() => initialReview({ ...preview, candidates: [row(0, 1), row(0, 2)] }));
});
test('comparison is scoped to supplied rows, stable on ties and includes zero', () => {
  const rows = initialReview(preview);
  const hp = compareMetric(preview, rows, 'hp');
  assert.deepEqual(hp.measured.map(r => r.slot), [1, 2, 0]);
  assert.deepEqual(hp.summary, { min: 10, max: 30, mean: 70 / 3, median: 30 });
  assert.deepEqual(compareMetric(preview, rows.slice(0, 2), 'hp').summary, { min: 10, max: 30, mean: 20, median: 20 });
  assert.equal(compareMetric(preview, rows, 'energy').summary.mean, 0);
});
test('top N picks among active rows, reports cutoff ties and never ranks a missing value', () => {
  const source = { ...preview, candidates: [row(0, 10), row(1, 30), row(2, 30), row(3, NaN), row(4, 99), row(5, 0)] };
  const rows = applyReview(applyReview(initialReview(source), 'select', [0, 3]), 'discard', [4]);
  assert.deepEqual(topByMetric(source, rows, 'hp', 1, 'highest'), { slots: [1], missing: [3], tied: [2] });
  assert.deepEqual(topByMetric(source, rows, 'hp', 2, 'highest'), { slots: [1, 2], missing: [3], tied: [] });
  assert.deepEqual(topByMetric(source, rows, 'hp', 3, 'lowest'), { slots: [5, 0, 1], missing: [3], tied: [2] });
  assert.deepEqual(topByMetric(source, rows, 'hp', 99, 'highest').slots, [1, 2, 0, 5]);
  assert.equal(topByMetric(source, rows, 'von', 2, 'highest'), null);
  for (const count of [0, -1, 1.5, NaN]) assert.equal(topByMetric(source, rows, 'hp', count, 'highest'), null);
  const next = selectOnly(rows, [1, 2]);
  assert.deepEqual(filterReview(next, 'selected').map(r => r.slot), [1, 2]);
  assert.deepEqual(next.map(r => ({ ...r, selected: false })), rows.map(r => ({ ...r, selected: false })));
  for (const slots of [[], [1, 1], [1, 9], [1, 4]]) assert.equal(selectOnly(rows, slots), rows);
});
test('missing metrics are excluded rather than zero-filled; empty comparison has no summary', () => {
  const rows = initialReview(preview);
  assert.deepEqual(compareMetric(preview, rows, 'von').missing, [0, 1, 2]);
  assert.equal(compareMetric(preview, rows, 'von').summary, null);
  assert.equal(compareMetric(preview, [], 'hp').summary, null);
  assert.deepEqual(compareMetric({ ...preview, candidates: [row(0, 10), row(1, NaN)] }, rows, 'hp').missing, [1, 2]);
});
test('export includes only explicit selections, preserves seed text and labels partial data', () => {
  const initial = initialReview(preview);
  assert.equal(selectedExport(preview, initial), null);
  let rows = applyReview(initial, 'select', [0, 2]);
  rows = applyReview(rows, 'discard', [2]);
  const data = selectedExport(preview, rows);
  const json = JSON.parse(data.json);
  assert.equal(json.canonical, false);
  assert.equal(json.seed, preview.seed);
  assert.deepEqual(json.candidates.map(r => r.slot), [0]);
  assert.deepEqual(json.pending, preview.pending);
  assert.equal(data.csv.trim().split('\r\n').length, 2);
  assert.match(data.csv, /1,true,1,10,0,0,0,10,,,,,/);
  assert.equal(selectedExport({ ...preview, candidates: [] }, rows), null);
});

test('stage seeds affect explicit active selection only and preserve previous overrides', () => {
  const input = { ...preview, masteryStatus: 'conventional_only', seedOverrides: [{ slot: 2, skillsSeed: '7', masteriesSeed: '8' }] };
  const rows = applyReview(initialReview(input), 'select', [0]);
  assert.deepEqual(stageSeeds(input, rows, '0002', false), [{ slot: 0, skillsSeed: null, masteriesSeed: '2' }, input.seedOverrides[0]]);
  assert.equal(stageSeeds(input, rows, '18446744073709551616', true), null);
  assert.equal(stageSeeds(input, rows, '1e4', true), null);
  assert.equal(stageSeeds(input, initialReview(input), '2', true), null);
  assert.equal(stageSeeds(preview, rows, '2', true), null);
  assert.deepEqual(stageSeeds(input, rows, '3', true)[0], { slot: 0, skillsSeed: '3', masteriesSeed: '3' });
});
test('stage lock validation rejects changed unselected slots, attributes or locked skills and resources', () => {
  const input = { ...preview, masteryStatus: 'conventional_only' };
  const seeds = [{ slot: 0, skillsSeed: null, masteriesSeed: '2' }];
  const changed = { ...input, seedOverrides: seeds, candidates: [{ ...input.candidates[0], masteries: [{ id: 'test' }] }, ...input.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, changed, [0], false, seeds), true);
  assert.equal(respectsStageLocks(input, { ...changed, candidates: [changed.candidates[0], row(1, 99), row(2, 30)] }, [0], false, seeds), false);
  const skills = { ...changed, candidates: [{ ...changed.candidates[0], skills: [{ id: 's', points: 1 }] }, ...changed.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, skills, [0], false, seeds), false);
  assert.equal(respectsStageLocks(input, skills, [0], true, seeds), true);
  assert.equal(respectsStageLocks(input, { ...changed, candidates: [row(0, 90), ...changed.candidates.slice(1)] }, [0], true, seeds), false);
  assert.equal(respectsStageLocks(input, { ...changed, campaignRevision: 4 }, [0], false, seeds), false);
  const exported = JSON.parse(selectedExport(changed, applyReview(initialReview(changed), 'select', [0])).json);
  assert.deepEqual(exported.seedOverrides, seeds);
});

const savedSnapshot = () => ({ result: preview, rows: initialReview(preview), draftId: 'saved', draftRevision: 2 });
test('local history restores review metadata and never mutates previous snapshots', () => {
  const original = savedSnapshot();
  let history = startReviewHistory(original);
  history = recordReview(history, { ...original, rows: applyReview(original.rows, 'select', [0]) });
  history = recordReview(history, { ...history.current, rows: applyReview(history.current.rows, 'favorite', [0]) });
  const undone = undoReview(history);
  assert.equal(undone.current.rows[0].selected, true);
  assert.equal(undone.current.rows[0].favorite, false);
  assert.equal(original.rows[0].selected, false);
  assert.deepEqual(redoReview(undone).current, history.current);
  const branched = recordReview(undone, { ...undone.current, rows: applyReview(undone.current.rows, 'discard', [0]) });
  assert.equal(branched.future.length, 0);
  assert.equal(branched.current.rows[0].selected, false);
});
test('undo regeneration restores saved identity and redo restores independent local branch', () => {
  const original = savedSnapshot();
  const next = { ...original, result: { ...preview, seedOverrides: [{ slot: 0, masteriesSeed: '2' }] }, draftId: '', draftRevision: 0 };
  const history = recordReview(startReviewHistory(original), next);
  assert.deepEqual(undoReview(history).current, original);
  assert.deepEqual(redoReview(undoReview(history)).current, next);
  const copied = duplicateReview(startReviewHistory(original));
  assert.equal(copied.current.draftId, '');
  assert.equal(copied.current.draftRevision, 0);
  assert.equal(copied.current.result, original.result);
  assert.equal(undoReview(copied).current, original);
});
test('history is bounded, but the starting checkpoint remains restorable and undoable', () => {
  const original = savedSnapshot();
  let history = startReviewHistory(original);
  for (let i = 0; i < reviewHistoryLimit + 10; i++) {
    const rows = history.current.rows.map(row => row.slot === 0 ? { ...row, identity: { name: String(i), description: '' } } : row);
    history = recordReview(history, { ...history.current, rows });
  }
  assert.equal(history.past.length, reviewHistoryLimit);
  const restored = restoreReviewCheckpoint(history);
  assert.equal(restored.current, original);
  assert.equal(undoReview(restored).current, history.current);
});
test('no-op and mismatched campaign revision preserve redo and never add history', () => {
  const initial = startReviewHistory(savedSnapshot());
  assert.equal(undoReview(initial), initial);
  assert.equal(redoReview(initial), initial);
  const branch = undoReview(duplicateReview(initial));
  const copy = JSON.parse(JSON.stringify(branch.current));
  assert.notEqual(copy, branch.current);
  assert.deepEqual(copy, branch.current);
  assert.equal(recordReview(branch, copy), branch);
  assert.equal(recordReview(branch, { ...branch.current, result: { ...preview, campaignRevision: 99 } }), branch);
  assert.equal(branch.future.length, 1);
});
test('a save boundary clears old receipts and protects the latest revision from undo', () => {
  const old = duplicateReview(startReviewHistory(savedSnapshot()));
  const attempted = startReviewHistory({ ...old.current, draftId: 'new' });
  assert.equal(undoReview(attempted).current.draftId, 'new');
  const committed = startReviewHistory({ ...attempted.current, draftRevision: 1 });
  assert.equal(undoReview(committed), committed);
  assert.equal(redoReview(committed), committed);
  assert.equal(restoreReviewCheckpoint(committed), committed);
});


test('attribute reroll preserves previous overrides and refuses zero variability', () => {
  const input = { ...preview, variability: .25, masteryStatus: 'conventional_only', seedOverrides: [{ slot: 0, skillsSeed: '7', masteriesSeed: '8', attributesSeed: '9' }] };
  const rows = applyReview(initialReview(input), 'select', [0]);
  assert.deepEqual(stageSeeds(input, rows, '00027', false, true), [{ slot: 0, skillsSeed: '7', masteriesSeed: '27', attributesSeed: '27' }]);
  assert.deepEqual(stageSeeds(input, rows, '28', true), [{ slot: 0, skillsSeed: '28', masteriesSeed: '28', attributesSeed: '9' }]);
  assert.equal(stageSeeds({ ...input, variability: 0 }, rows, '2', false, true), null);
});

test('attribute reroll allows new investments and resources but not natural genetics or locked skills', () => {
  const input = { ...preview, variability: .25, masteryStatus: 'conventional_only', candidates: [{ ...preview.candidates[0], attributes: [{ kind: 0, natural: 10, cost: 10, invested: 4, base: 14, modifier: 1 }] }, ...preview.candidates.slice(1)] };
  const seeds = [{ slot: 0, skillsSeed: null, masteriesSeed: '2', attributesSeed: '2' }];
  const changed = { ...input, seedOverrides: seeds, candidates: [{ ...input.candidates[0], attributes: [{ kind: 0, natural: 10, cost: 10, invested: 8, base: 18, modifier: 2 }], provisionalResources: { ...input.candidates[0].provisionalResources, hpMaximum: 20 } }, ...input.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, changed, [0], false, seeds, true), true);
  assert.equal(respectsStageLocks(input, changed, [0], false, seeds), false);
  const altered = { ...changed, candidates: [{ ...changed.candidates[0], attributes: [{ ...changed.candidates[0].attributes[0], natural: 11 }] }, ...changed.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, altered, [0], false, seeds, true), false);
  const skills = { ...changed, candidates: [{ ...changed.candidates[0], skills: [{ id: 's', points: 1 }] }, ...changed.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, skills, [0], false, seeds, true), false);
});


test('individual attribute pins capture each selected candidate’s own investments and keep other slots', () => {
  const input = { ...preview, variability: .25, masteryStatus: 'conventional_only', candidates: preview.candidates.map(c => ({ ...c, attributes: [{ kind: 0, invested: c.slot + 5 }] })), seedOverrides: [{ slot: 2, attributesSeed: '9', attributePins: [{ kind: 0, invested: 7 }] }] };
  const rows = applyReview(initialReview(input), 'select', [0, 1]);
  const seeds = stageSeeds(input, rows, '27', false, true, [0]);
  assert.deepEqual(seeds, [0, 1].map(slot => ({ slot, skillsSeed: null, masteriesSeed: '27', attributesSeed: '27', attributePins: [{ kind: 0, invested: slot + 5, origin: 1 }] })).concat(input.seedOverrides));
  assert.equal(stageSeeds(input, rows, '27', false, true, [0, 0]), null);
  assert.equal(stageSeeds(input, rows, '27', false, true, [1]), null);
  const replay = { ...input, seedOverrides: seeds };
  assert.deepEqual(stageSeeds(replay, rows, '28', false)[0].attributePins, seeds[0].attributePins);
  assert.equal(stageSeeds(replay, rows, '28', false, true)[0].attributePins, undefined);
});

test('response guard rejects a changed pinned investment even when attributes are unlocked', () => {
  const input = { ...preview, variability: .25, masteryStatus: 'conventional_only', candidates: [{ ...preview.candidates[0], attributes: [{ kind: 0, natural: 10, cost: 10, invested: 4, base: 14, modifier: 1 }, { kind: 1, natural: 10, cost: 10, invested: 6, base: 16, modifier: 2 }] }, ...preview.candidates.slice(1)] };
  const seeds = stageSeeds(input, applyReview(initialReview(input), 'select', [0]), '2', false, true, [0]);
  const allowed = { ...input, seedOverrides: seeds, candidates: [{ ...input.candidates[0], attributes: [input.candidates[0].attributes[0], { ...input.candidates[0].attributes[1], invested: 8, base: 18 }] }, ...input.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, allowed, [0], false, seeds, true), true);
  const changed = { ...allowed, candidates: [{ ...allowed.candidates[0], attributes: [{ ...allowed.candidates[0].attributes[0], invested: 3, base: 13 }, allowed.candidates[0].attributes[1]] }, ...allowed.candidates.slice(1)] };
  assert.equal(respectsStageLocks(input, changed, [0], false, seeds, true), false);
});


test('skill and mastery pins capture own values including absent rank zero and retain other slots', () => {
  const input = { ...preview, masteryStatus: 'conventional_only', candidates: preview.candidates.map(c => ({ ...c,
    skills: [{ id: 'athletics', points: c.slot }], masteries: c.slot === 0 ? [] : [{ id: 'shields', rank: 2, purchasedPoints: 2, experience: 0 }] })) };
  const rows = applyReview(initialReview(input), 'select', [0, 1]);
  const seeds = stageSeeds(input, rows, '27', true, false, [], ['athletics'], ['shields']);
  assert.deepEqual(seeds, [0, 1].map(slot => ({ slot, skillsSeed: '27', masteriesSeed: '27', skillPins: [{ id: 'athletics', points: slot, origin: 1 }], masteryPins: [{ id: 'shields', rank: slot === 0 ? 0 : 2, origin: 1 }] })));
  assert.equal(stageSeeds(input, rows, '27', true, false, [], ['unknown']), null);
  assert.equal(stageSeeds(input, rows, '27', true, false, [], ['athletics', 'athletics']), null);
  assert.equal(stageSeeds(input, rows, '27', false, false, [], [], ['vox']), null);
  const replay = { ...input, seedOverrides: seeds };
  assert.deepEqual(stageSeeds(replay, rows, '28', false)[0].skillPins, seeds[0].skillPins);
  assert.equal(stageSeeds(replay, rows, '28', false)[0].masteryPins, undefined);
  assert.deepEqual(stageSeeds(replay, applyReview(initialReview(replay), 'select', [0]), '28', false)[1], seeds[1]);
});

test('response guard rejects changed skill points or mastery rank including new rank on a zero pin', () => {
  const input = { ...preview, masteryStatus: 'conventional_only', candidates: [{ ...preview.candidates[0], skills: [{ id: 'athletics', points: 0 }], masteries: [] }, ...preview.candidates.slice(1)] };
  const seeds = stageSeeds(input, applyReview(initialReview(input), 'select', [0]), '2', true, false, [], ['athletics'], ['shields']);
  const allowed = { ...input, seedOverrides: seeds };
  assert.equal(respectsStageLocks(input, allowed, [0], true, seeds), true);
  const altered = patch => ({ ...allowed, candidates: [{ ...input.candidates[0], ...patch }, ...input.candidates.slice(1)] });
  assert.equal(respectsStageLocks(input, altered({ skills: [{ id: 'athletics', points: 1 }] }), [0], true, seeds), false);
  assert.equal(respectsStageLocks(input, altered({ masteries: [{ id: 'shields', rank: 1 }] }), [0], true, seeds), false);
  assert.equal(respectsStageLocks(input, altered({ masteries: null }), [0], true, seeds), false);
});

const templatePreview = { ...preview, recipeVersion: 'quick-human-martial-partial-v2', specialization: 75,
  primary: [0, 1], secondary: [2, 3], seedOverrides: [{ slot: 0, masteriesSeed: '7', masteryPins: [{ id: 'shields', rank: 0 }] }] };

test('portable template contains only base recipe, never candidate or review identity and stage pins', () => {
  const text = exportQuickTemplate({ ...templatePreview, draftId: 'private', review: [{ name: 'secret' }] });
  const template = parseQuickTemplate(text);
  assert.deepEqual(template, { format: 'dualidade.quick-template.v1', recipeVersion: templatePreview.recipeVersion, algorithmVersion: 1,
    level: 1, potential: 1, energyStock: 0, variability: 0, specialization: 75, primary: [0, 1], secondary: [2, 3] });
  assert.equal(exportQuickTemplate(preview), null);
  assert.doesNotMatch(text, /private|secret|seed|candidate|masteryPins|campaignRevision|quantity/i);
  template.primary[0] = 5;
  assert.equal(templatePreview.primary[0], 0);
});

test('template import rejects unknown fields, wrong versions, invalid bounds and priorities', () => {
  const good = parseQuickTemplate(exportQuickTemplate(templatePreview));
  for (const patch of [{ recipeVersion: 'v1' }, { algorithmVersion: 2 }, { format: 'v2' }, { level: 4.5 }, { level: 5 },
    { potential: '1' }, { energyStock: -1 }, { variability: 2 }, { primary: [0, 0] }, { secondary: [2, 6] },
    { specialization: 0 }, { specialization: 42 }, { seedOverrides: [] }, { campaignRevision: 3 }, { __proto__: null, extra: true }]) {
    assert.equal(parseQuickTemplate(JSON.stringify({ ...good, ...patch })), null);
  }
  for (const bad of ['null', '[]', '{', '{}', ' '.repeat(4097), JSON.stringify({ ...good, energyStock: null })]) assert.equal(parseQuickTemplate(bad), null);
  assert.ok(parseQuickTemplate(JSON.stringify({ ...good, specialization: 0, primary: [], secondary: [] })));
});

test('template application takes a new explicit seed and quantity and never forwards privileges', () => {
  const template = parseQuickTemplate(exportQuickTemplate(templatePreview));
  assert.deepEqual(quickTemplateRequest(template, '0007', 20, 9), { expectedRevision: 9, seed: '7', quantity: 20, level: 1,
    potential: 1, energyStock: 0, variability: 0, specialization: 75, primary: [0, 1], secondary: [2, 3] });
  for (const seed of ['', '-1', '1e4', '18446744073709551616']) assert.equal(quickTemplateRequest(template, seed, 1, 9), null);
  for (const quantity of [0, 21, 1.5, NaN]) assert.equal(quickTemplateRequest(template, '1', quantity, 9), null);
  assert.equal(quickTemplateRequest({ ...template, actor: 'gm' }, '1', 1, 9), null);
});

test('template response guard rejects stale, mismatched and slot-specific previews', () => {
  const template = parseQuickTemplate(exportQuickTemplate(templatePreview));
  const result = { ...templatePreview, seed: '7', campaignRevision: 9, seedOverrides: null };
  assert.equal(matchesQuickTemplate(result, template, '0007', 3, 9), true);
  for (const patch of [{ campaignRevision: 8 }, { seed: '8' }, { level: 2 }, { primary: [1, 0] }, { algorithmVersion: 2 },
    { candidates: result.candidates.slice(1) }, { candidates: [result.candidates[1], result.candidates[0], result.candidates[2]] },
    { seedOverrides: templatePreview.seedOverrides }]) assert.equal(matchesQuickTemplate({ ...result, ...patch }, template, '7', 3, 9), false);
});

const assistedFixture = { ...preview, variability: .25, masteryStatus: 'conventional_only', candidates: preview.candidates.map(c => ({ ...c,
  attributes: [{ kind: 0, natural: 10, cost: 10, invested: 4, base: 14, modifier: 1 }, { kind: 1, natural: 10, cost: 10, invested: 6, base: 16, modifier: 2 }],
  skills: [{ id: 'athletics', points: c.slot }, { id: 'medicine', points: 3 }], masteries: [] })) };
const assistedRows = applyReview(initialReview(assistedFixture), 'select', [0, 1]);
test('assisted options expose only active explicit locks', () => {
  assert.deepEqual(assistedReleaseOptions(false, false, [0], ['medicine'], ['shields']), ['mastery:shields']);
  assert.deepEqual(assistedReleaseOptions(true, true, [0], ['medicine'], ['shields']), ['attribute:0', 'skill:medicine', 'mastery:shields']);
});
test('assisted plan removes one lock and preserves all other individual values and prior unselected overrides', () => {
  const source = { ...assistedFixture, seedOverrides: [{ slot: 2, masteriesSeed: '9' }] };
  const plan = assistedStagePlan(source, assistedRows, '23', true, true, [0, 1], ['athletics', 'medicine'], ['shields'], 'skill:medicine');
  assert.ok(plan);
  assert.deepEqual(plan.slots, [0, 1]);
  assert.deepEqual(plan.seeds[0].skillPins, [{ id: 'athletics', points: 0, origin: 1 }]);
  assert.deepEqual(plan.seeds[1].skillPins, [{ id: 'athletics', points: 1, origin: 1 }]);
  assert.deepEqual(plan.seeds[0].attributePins, [{ kind: 0, invested: 4, origin: 1 }, { kind: 1, invested: 6, origin: 1 }]);
  assert.deepEqual(plan.seeds[0].masteryPins, [{ id: 'shields', rank: 0, origin: 1 }]);
  assert.deepEqual(plan.seeds[2], source.seedOverrides[0]);
  assert.deepEqual(source.seedOverrides, [{ slot: 2, masteriesSeed: '9' }]);
});
test('assisted plan rejects inactive, unknown, duplicate and malformed locks before any relaxation', () => {
  assert.equal(assistedStagePlan(assistedFixture, assistedRows, '2', false, false, [0], [], [], 'attribute:0'), null);
  assert.equal(assistedStagePlan(assistedFixture, assistedRows, '2', true, false, [], ['unknown'], [], 'skill:unknown'), null);
  assert.equal(assistedStagePlan(assistedFixture, assistedRows, '2', true, false, [], ['medicine', 'medicine'], [], 'skill:medicine'), null);
  assert.equal(assistedStagePlan(assistedFixture, assistedRows, '-1', true, false, [], ['medicine'], [], 'skill:medicine'), null);
  assert.equal(assistedStagePlan(assistedFixture, initialReview(assistedFixture), '2', true, false, [], ['medicine'], [], 'skill:medicine'), null);
});
test('assisted diff reports released ranks and resources, rejects remaining lock and unselected slot changes', () => {
  const plan = assistedStagePlan(assistedFixture, assistedRows, '2', true, false, [], ['medicine'], ['shields'], 'mastery:shields');
  const next = { ...assistedFixture, seedOverrides: plan.seeds, candidates: [{ ...assistedFixture.candidates[0],
    masteries: [{ id: 'shields', rank: 1, purchasedPoints: 1, experience: 0 }], provisionalResources: { ...assistedFixture.candidates[0].provisionalResources, hpMaximum: 11 } }, ...assistedFixture.candidates.slice(1)] };
  assert.deepEqual(assistedStageChanges(assistedFixture, next, plan), [
    { slot: 0, property: 'mastery:shields', before: 0, after: 1 }, { slot: 0, property: 'resource:hpMaximum', before: 10, after: 11 }]);
  assert.deepEqual(assistedStageChanges(assistedFixture, { ...assistedFixture, seedOverrides: plan.seeds }, plan), []);
  assert.equal(assistedStageChanges(assistedFixture, { ...next, candidates: [{ ...next.candidates[0], skills: [{ id: 'athletics', points: 0 }, { id: 'medicine', points: 4 }] }, ...next.candidates.slice(1)] }, plan), null);
  assert.equal(assistedStageChanges(assistedFixture, { ...next, candidates: [...next.candidates.slice(0, 2), row(2, 99)] }, plan), null);
  assert.equal(assistedStageChanges(assistedFixture, { ...next, campaignRevision: 4 }, plan), null);
});

const manualRow = { ...row(0, 10), attributes: Array.from({ length: 6 }, (_, kind) => ({ kind, natural: 10, cost: 10, invested: 10, base: 20, modifier: 3 })),
  skills: Array.from({ length: 16 }, (_, i) => ({ id: `skill-${String(i).padStart(2,'0')}`, points: i === 0 ? 8 : i === 1 ? 10 : 0 })),
  masteries: [{ id: 'shields', name: 'Escudos', rank: 2, purchasedPoints: 2, experience: 0 }] };
const manualPreview = { ...preview, variability: .25, masteryStatus: 'conventional_only', budget: { attributes: 120, skills: 18, masteries: 2, talents: 4 }, candidates: [manualRow,row(1,30)] };
const manualRows = initialReview(manualPreview);
test('manual attribute transfer pins all six values and preserves other overrides and total', () => {
  const source = { ...manualPreview, seedOverrides: [{ slot: 0, skillsSeed: '7', masteriesSeed: null }, { slot: 1, skillsSeed: null, masteriesSeed: '8' }] };
  const plan = manualTransferPlan(source, manualRows, 0, 'attribute', '0', '1', '3');
  assert.ok(plan); assert.deepEqual(plan.values.map(v => v.points), [7,13,10,10,10,10]);
  assert.equal(plan.seeds[0].skillsSeed,'7'); assert.equal(plan.seeds[0].attributesSeed,source.seed);
  assert.equal(plan.seeds[0].attributePins.length,6); assert.deepEqual(plan.seeds[1],source.seedOverrides[1]);
  assert.equal(source.candidates[0].attributes[0].invested,10);
});
test('manual transfers reject cap overflow, negative, zero, same target, discarded and unsupported stages', () => {
  for (const [from,to,n] of [['skill-00','skill-01','1'],['skill-00','skill-02','9'],['skill-00','skill-02','0'],['skill-00','skill-02','-1'],['skill-00','skill-00','1']])
    assert.equal(manualTransferPlan(manualPreview,manualRows,0,'skill',from,to,n),null);
  assert.equal(manualTransferPlan(manualPreview,applyReview(manualRows,'discard',[0]),0,'attribute','0','1','1'),null);
  assert.equal(manualTransferPlan({...manualPreview,masteryStatus:'policy_conflict'},manualRows,0,'mastery','shields','bows','1'),null);
});
test('skill transfer pins all sixteen values and rejects unexpected mechanical or other-slot changes', () => {
  const plan = manualTransferPlan(manualPreview,manualRows,0,'skill','skill-00','skill-02','2');
  assert.ok(plan); assert.equal(plan.seeds[0].skillPins.length,16);
  const next = {...manualPreview,seedOverrides:plan.seeds,candidates:[{...manualRow,skills:plan.values.map(v=>({id:v.id,points:v.points}))},manualPreview.candidates[1]]};
  assert.equal(matchesManualTransfer(manualPreview,next,plan),true);
  assert.equal(matchesManualTransfer(manualPreview,{...next,candidates:[manualRow,next.candidates[1]]},plan),false);
  assert.equal(matchesManualTransfer(manualPreview,{...next,candidates:[next.candidates[0],row(1,99)]},plan),false);
  assert.equal(matchesManualTransfer(manualPreview,{...next,campaignRevision:4},plan),false);
});
test('mastery transfer includes zero rank pins and refuses acquired XP or resource changes', () => {
  const plan = manualTransferPlan(manualPreview,manualRows,0,'mastery','shields','bows','2');
  assert.ok(plan); assert.equal(plan.seeds[0].masteryPins.length,Object.keys(conventionalMasteries).length);
  const updated = {...manualRow,masteries:[{id:'bows',name:'Arcos',rank:2,purchasedPoints:2,experience:0},{id:'shields',name:'Escudos',rank:0,purchasedPoints:0,experience:0}]};
  const next={...manualPreview,seedOverrides:plan.seeds,candidates:[updated,manualPreview.candidates[1]]};
  assert.equal(transferValues(next,0,'mastery').find(v=>v.id==='bows').points,2);
  assert.equal(matchesManualTransfer(manualPreview,next,plan),true);
  assert.equal(matchesManualTransfer(manualPreview,{...next,candidates:[{...updated,masteries:[{...updated.masteries[0],experience:1},updated.masteries[1]]},next.candidates[1]]},plan),false);
  assert.equal(matchesManualTransfer(manualPreview,{...next,candidates:[{...updated,provisionalResources:{...updated.provisionalResources,hpMaximum:99}},next.candidates[1]]},plan),false);
});

test('zero variance permits exact full manual attribute pins but not an attribute reroll', () => {
  const source = { ...manualPreview, variability: 0 };
  const plan = manualTransferPlan(source, manualRows, 0, 'attribute', '0', '1', '3');
  assert.ok(plan); assert.equal(plan.seeds[0].attributePins.length, 6);
  assert.deepEqual(plan.values.map(v => v.points), [7,13,10,10,10,10]);
  const next = { ...source, seedOverrides: plan.seeds, candidates: [{ ...manualRow,
    attributes: manualRow.attributes.map((a,i) => ({ ...a, invested: plan.values[i].points, base: a.natural + plan.values[i].points })) }, source.candidates[1]] };
  assert.equal(matchesManualTransfer(source,next,plan),true);
  assert.equal(stageSeeds(source,applyReview(manualRows,'select',[0]),'2',false,true),null);
});
test('skill only reroll keeps previous mastery seed and pins and rejects any mastery changes', () => {
  const source = { ...assistedFixture, seedOverrides: [{ slot: 0, skillsSeed: '5', masteriesSeed: '8', masteryPins: [{ id: 'shields', rank: 0 }] }] };
  const rows = applyReview(initialReview(source),'select',[0,1]);
  const seeds = stageSeeds(source,rows,'27',true,false,[],[],[],false);
  assert.ok(seeds);
  assert.deepEqual(seeds,[{ slot:0,skillsSeed:'27',masteriesSeed:'8',masteryPins:[{id:'shields',rank:0}] },{slot:1,skillsSeed:'27',masteriesSeed:null}]);
  assert.equal(stageSeeds(source,rows,'27',false,false,[],[],[],false),null);
  const next = { ...source, seedOverrides:seeds };
  assert.equal(respectsStageLocks(source,next,[0,1],true,seeds,false,false),true);
  const changed = { ...next, candidates:[{ ...next.candidates[0], masteries:[{id:'bows',rank:1}] },...next.candidates.slice(1)] };
  assert.equal(respectsStageLocks(source,changed,[0,1],true,seeds,false,false),false);
});
test('attribute only and assisted skill plans never unlock an inactive mastery category', () => {
  const seeds = stageSeeds(assistedFixture,assistedRows,'2',false,true,[0],[],[],false);
  assert.ok(seeds); assert.equal(seeds[0].masteriesSeed,null); assert.equal(seeds[0].skillsSeed,null);
  assert.deepEqual(assistedReleaseOptions(true,false,[],['medicine'],['shields'],false),['skill:medicine']);
  assert.equal(assistedStagePlan(assistedFixture,assistedRows,'2',true,false,[],['medicine'],['shields'],'mastery:shields',false),null);
  const plan = assistedStagePlan(assistedFixture,assistedRows,'2',true,false,[],['medicine'],['shields'],'skill:medicine',false);
  assert.ok(plan); assert.equal(plan.includeMasteries,false);
  const next = { ...assistedFixture, seedOverrides:plan.seeds };
  assert.deepEqual(assistedStageChanges(assistedFixture,next,plan),[]);
  assert.equal(assistedStageChanges(assistedFixture,{ ...next,candidates:[{...next.candidates[0],masteries:[{id:'bows',rank:1}]},...next.candidates.slice(1)]},plan),null);
});

test('portable templates preserve soft priorities canonically and reject unknown or duplicate IDs', () => {
  const focused = { ...templatePreview, skillPriorities: ['stealth', 'athletics'], masteryPriorities: ['martial-arts'] };
  const template = parseQuickTemplate(exportQuickTemplate(focused));
  assert.deepEqual(template.skillPriorities, ['athletics', 'stealth']);
  assert.deepEqual(template.masteryPriorities, ['martial-arts']);
  const request = quickTemplateRequest(template, '7', 3, 9);
  assert.deepEqual(request.skillPriorities, template.skillPriorities);
  assert.deepEqual(request.masteryPriorities, template.masteryPriorities);
  const result = { ...focused, seed: '7', campaignRevision: 9, seedOverrides: null };
  assert.equal(matchesQuickTemplate(result, template, '7', 3, 9), true);
  assert.equal(matchesQuickTemplate({ ...result, skillPriorities: [] }, template, '7', 3, 9), false);
  for (const patch of [{ skillPriorities: ['stealth', 'stealth'] }, { masteryPriorities: ['unknown'] }, { skillPriorities: null }]) {
    assert.equal(parseQuickTemplate(JSON.stringify({ ...template, ...patch })), null);
  }
});


test('genetic configuration validates explicit weighted choices and inclusive integer stock', () => {
  const valid = { potentialChoices: [{ potential: .5, weight: 1 }, { potential: 2, weight: 3 }], stockRange: { minimum: 0, maximum: 100 } };
  assert.deepEqual(parseGeneticsForm('2;3\n0,5;1', '0', '100'), valid);
  assert.equal(parseGeneticsForm('', '', ''), undefined);
  for (const bad of ['1;0', '1;1\n1;2', '0;1', '1;1.5', '1;2;3']) assert.equal(parseGeneticsForm(bad, '', ''), null);
  for (const range of [['2','1'], ['','5'], ['0','1.5']]) assert.equal(parseGeneticsForm('', ...range), null);
  assert.equal(normalizeQuickGenetics({ ...valid, grants: true }), null);
});

test('portable templates carry distributions but never sampled individual genetics', () => {
  const genetics = { potentialChoices: [{ potential: 2, weight: 1 }, { potential: .5, weight: 2 }], stockRange: { minimum: 1, maximum: 10 } };
  const source = { ...templatePreview, genetics, candidates: [{ ...templatePreview.candidates[0], genetics: { potential: 2, energyStock: 7, attributeBudget: 240 } }] };
  const text = exportQuickTemplate(source);
  const template = parseQuickTemplate(text);
  assert.deepEqual(template.genetics, normalizeQuickGenetics(genetics));
  assert.equal(Object.hasOwn(template, 'candidates'), false);
  assert.deepEqual(quickTemplateRequest(template, '1', 3, 9).genetics, template.genetics);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, genetics: { ...genetics, candidate: 'secret' } })), null);
});

test('individual genetics drive transfer budgets and cannot change during stage regeneration', () => {
  const traits = { potential: 1.5, energyStock: 500, attributeBudget: 120 };
  const source = { ...manualPreview, budget: { ...manualPreview.budget, attributes: 240 }, genetics: { stockRange: { minimum: 500, maximum: 500 } }, candidates: [{ ...manualRow, genetics: traits }, manualPreview.candidates[1]] };
  const plan = manualTransferPlan(source, manualRows, 0, 'attribute', '0', '1', '3');
  assert.ok(plan);
  const next = { ...source, seedOverrides: plan.seeds, candidates: [{ ...source.candidates[0], attributes: manualRow.attributes.map(a => ({ ...a, invested: plan.values.find(v => v.id === String(a.kind)).points, base: a.natural + plan.values.find(v => v.id === String(a.kind)).points })) }, source.candidates[1]] };
  assert.equal(matchesManualTransfer(source,next,plan),true);
  const adulterated = { ...next, candidates: [{ ...next.candidates[0], genetics: { ...traits, energyStock: 501 } }, next.candidates[1]] };
  assert.equal(matchesManualTransfer(source,adulterated,plan),false);
  assert.equal(respectsStageLocks(source,adulterated,[0],false,plan.seeds,true,false),false);
});

test('genetic metrics use actual rows, missing values are explicit and exports retain selected values', () => {
  const source = { ...preview, genetics: { stockRange: { minimum: 1, maximum: 10 } }, candidates: [{ ...row(0,10), genetics: { potential: 2, energyStock: 7, attributeBudget: 240 } }, row(1,30)] };
  const rows = applyReview(initialReview(source), 'select', [0,1]);
  const stats = compareMetric(source, rows, 'stock');
  assert.deepEqual(stats.measured, [{ slot: 0, value: 7 }]);
  assert.deepEqual(stats.missing, [1]);
  assert.deepEqual(compareMetric(preview,initialReview(preview),'potential').measured.map(v => v.value),[1,1,1]);
  const exported = selectedExport(source, rows);
  assert.equal(JSON.parse(exported.json).candidates[0].genetics.energyStock,7);
  assert.match(exported.csv, /potential,trueEnergyStock/);
});

test('racial template preserves explicit origin and enforces caps without leaking to legacy shape', () => {
  const pure = { ...preview, recipeVersion: 'quick-human-martial-partial-v2', level: 6, originPreset: 'pure-demon' };
  const template = parseQuickTemplate(exportQuickTemplate(pure));
  assert.equal(template.originPreset, 'pure-demon');
  assert.equal(quickTemplateRequest(template, '1', 2, 3).originPreset, 'pure-demon');
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, originPreset: 'avatar' })), null);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, originPreset: 'hybrid-divine-conflict' })), null);
  assert.equal(canConfirmOrigin('pure-demon'), true);
  assert.equal(canConfirmOrigin('pure-goddess'), true);
  assert.equal(canConfirmOrigin('hybrid-demonic-unawareness'), true);
  assert.equal(canConfirmOrigin('hybrid-divine-unawareness'), true);
  assert.equal(canConfirmOrigin('hybrid-divine-coexistence'), true);
  assert.equal(canConfirmOrigin(undefined), true);
  assert.equal(originLevelCap('pure-goddess'), 6);
  assert.equal(originLevelCap(undefined), 4);
  const exported = selectedExport(pure, applyReview(initialReview(pure), 'select', [0]));
  assert.equal(JSON.parse(exported.json).originPreset, 'pure-demon');
  assert.match(exported.csv, /originPreset/);
  assert.match(exported.csv, /,pure-demon/);
});


test('advanced hybrid presets are explicit empty selections, confirmable and portable', () => {
  for (const nature of ['demonic', 'divine']) {
    for (const stage of ['acceptance', 'assimilation']) {
      const originPreset = `hybrid-${nature}-${stage}-empty`;
      const source = { ...preview, recipeVersion: 'quick-human-martial-partial-v2', level: 4, originPreset };
      const template = parseQuickTemplate(exportQuickTemplate(source));
      assert.equal(template.originPreset, originPreset);
      assert.equal(canConfirmOrigin(originPreset), true);
      assert.equal(originLevelCap(originPreset), 4);
      assert.equal(quickTemplateRequest(template, '1', 2, 3).originPreset, originPreset);
      assert.equal(parseQuickTemplate(JSON.stringify({ ...template, level: 5 })), null);
      assert.equal(parseQuickTemplate(JSON.stringify({ ...template, originPreset: `hybrid-${nature}-${stage}` })), null);
    }
  }
});


test('narrative unawareness confirms without inferring initial Vox access', () => {
  for (const nature of ['demonic', 'divine']) {
    const preset = `hybrid-${nature}-unawareness`;
    assert.equal(canConfirmOrigin(preset), true);
    assert.equal(originLevelCap(preset), 4);
    assert.equal(supportsInitialVox(preset), false);
  }
  assert.equal(supportsInitialVox('pure-demon'), false);
  assert.equal(supportsInitialVox('pure-goddess'), true);
  assert.equal(supportsInitialVox('hybrid-demonic-conflict'), true);
  assert.equal(supportsInitialVox(undefined), true);
});


test('initial Relic is available only to ordinary humans and supported hybrid stages', () => {
  assert.equal(supportsInitialRelic(undefined), true);
  for (const preset of Object.keys(originPresets)) {
    assert.equal(supportsInitialRelic(preset), preset.startsWith('hybrid-'));
  }
  assert.equal(supportsInitialRelic('hybrid-fictional'), false);
  assert.equal(supportsInitialVox('hybrid-demonic-unawareness'), false);
  assert.equal(supportsInitialVox('hybrid-divine-unawareness'), false);
});

const relicChoice = (slot, relicId = `relic-${slot}`) => ({ slot, relicId, personalizedForm: 'Forma', consent: true, source: 'Fonte' });
const relicPreview = { ...preview, level: 6, relicPlans: preview.candidates.map(({ slot }) => ({ choice: relicChoice(slot), name: `Relíquia ${slot}`, fingerprint: 'A'.repeat(64), class: 1, cap: 6 })) };
test('high relic plans require one complete explicit choice per slot', () => {
  assert.equal(validHighRelicChoices([relicChoice(0), relicChoice(1)], 2), true);
  assert.equal(validHighRelicChoices([relicChoice(0)], 2), false);
  assert.equal(validHighRelicChoices([], 0), false);
  assert.equal(validHighRelicChoices([relicChoice(1), relicChoice(0)], 2), false);
});
test('high relic plans reject reused assets, missing consent and empty fields', () => {
  assert.equal(validHighRelicChoices([relicChoice(0), relicChoice(1, 'relic-0')], 2), false);
  for (const invalid of [{ consent: false }, { source: ' ' }, { personalizedForm: '' }, { relicId: 'x'.repeat(101) }])
    assert.equal(validHighRelicChoices([{ ...relicChoice(0), ...invalid }], 1), false);
});
test('high relic confirmation requires an explicit reaffirmation for every selected slot', () => {
  const selected = applyReview(initialReview(relicPreview), 'select', [0, 2]);
  assert.equal(highRelicSelection(relicPreview, selected, [0]), null);
  assert.deepEqual(highRelicSelection(relicPreview, selected, [2, 0]), [relicChoice(0), relicChoice(2)]);
});
test('high relic confirmation never sends unselected or discarded plans', () => {
  const selected = applyReview(initialReview(relicPreview), 'select', [0, 1, 2]);
  const review = applyReview(applyReview(selected, 'discard', [0]), 'unselect', [1]);
  assert.deepEqual(highRelicSelection(relicPreview, review, [0, 1, 2]), [relicChoice(2)]);
  assert.equal(highRelicSelection(relicPreview, initialReview(relicPreview), [0, 1, 2]), null);
});
test('invalid historical relic slots block the selection but not a distinct remaining slot', () => {
  const failed = { ...relicPreview, relicFailures: [{ slot: 1, error: 'generation_relic_unavailable' }] };
  const selected = applyReview(initialReview(failed), 'select', [1, 2]);
  assert.equal(highRelicSelection(failed, selected, [1, 2]), null);
  assert.deepEqual(highRelicSelection(failed, applyReview(selected, 'unselect', [1]), [2]), [relicChoice(2)]);
});
test('portable templates never export campaign-specific relic plans', () => {
  assert.equal(exportQuickTemplate({ ...relicPreview, recipeVersion: 'quick-human-martial-partial-v2', originPreset: 'pure-goddess' }), null);
});

const profaneChoice = slot => ({ slot, transformationSource: 'Transformação QA', innate: { slot, name: `Inata ${slot}`, concept: 'Conceito', description: '', limitations: '' }, relic: relicChoice(slot) });
const profanePreview = { ...preview, level: 6, originPreset: 'profane-authored', profanePlans: preview.candidates.map(({ slot }) => ({ choice: profaneChoice(slot), relicPlan: relicPreview.relicPlans[slot] })) };
test('authored Profane has cap six and never enables ordinary relic or initial Vox adapters', () => {
  assert.equal(canConfirmOrigin('profane-authored'), true);
  assert.equal(originLevelCap('profane-authored'), 6);
  assert.equal(supportsInitialVox('profane-authored'), false);
  assert.equal(supportsInitialRelic('profane-authored'), false);
});
test('Profane choices require matching slots and both explicit access plans', () => {
  const a = profaneChoice(0), b = profaneChoice(1);
  assert.equal(validProfaneChoices([a, b], 2), true);
  for (const invalid of [{ ...a, transformationSource: '' }, { ...a, innate: { ...a.innate, slot: 1 } }, { ...a, innate: { ...a.innate, name: ' Inata' } }, { ...a, innate: { ...a.innate, concept: '' } }, { ...a, relic: { ...a.relic, consent: false } }])
    assert.equal(validProfaneChoices([invalid, b], 2), false);
  assert.equal(validProfaneChoices([a, { ...b, relic: { ...b.relic, relicId: a.relic.relicId } }], 2), false);
  assert.equal(validProfaneChoices([a], 2), false);
});
test('Profane confirmation sends the full plan only for reaffirmed active selected slots', () => {
  const selected = applyReview(initialReview(profanePreview), 'select', [0, 2]);
  assert.equal(profaneSelection(profanePreview, selected, [0]), null);
  assert.deepEqual(profaneSelection(profanePreview, selected, [2, 0]), [profaneChoice(0), profaneChoice(2)]);
  assert.deepEqual(profaneSelection(profanePreview, applyReview(selected, 'discard', [0]), [0, 2]), [profaneChoice(2)]);
});
test('invalid Profane relic history blocks mixed selection and preserves valid remaining plan', () => {
  const failed = { ...profanePreview, relicFailures: [{ slot: 1, error: 'generation_relic_unavailable' }] };
  const selected = applyReview(initialReview(failed), 'select', [1, 2]);
  assert.equal(profaneSelection(failed, selected, [1, 2]), null);
  assert.deepEqual(profaneSelection(failed, applyReview(selected, 'unselect', [1]), [2]), [profaneChoice(2)]);
});
test('Profane declarations are not portable templates or selected partial export payloads', () => {
  const source = { ...profanePreview, recipeVersion: 'quick-human-martial-partial-v2' };
  assert.equal(exportQuickTemplate(source), null);
  assert.equal(exportQuickTemplate({ ...source, profanePlans: undefined }), null);
  const ordinary = exportQuickTemplate({ ...source, originPreset: 'pure-goddess', profanePlans: undefined });
  assert.ok(ordinary);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...JSON.parse(ordinary), originPreset: 'profane-authored' })), null);
  const exported = JSON.parse(selectedExport(source, applyReview(initialReview(source), 'select', [0])).json);
  assert.equal(exported.profanePlans, undefined);
  assert.equal(exported.originPreset, 'profane-authored');
});

const avatarChoice = (slot, supernatural = true) => ({ acquisition: { slot, moment: `Momento ${slot}`, source: 'Fonte QA' }, relic: supernatural ? relicChoice(slot) : null });
const avatarPreview = (supernatural = true) => ({ ...preview, level: 6, originPreset: 'hybrid-divine-unawareness', avatarPlans: preview.candidates.map(({ slot }) => ({ choice: avatarChoice(slot, supernatural), relicPlan: supernatural ? relicPreview.relicPlans[slot] : null })) });
test('Avatar author plans require exact slots and explicit acquisition for both classes', () => {
  for (const supernatural of [false, true]) {
    const choices = [avatarChoice(0, supernatural), avatarChoice(1, supernatural)];
    assert.equal(validAvatarChoices(choices, 2), true);
    for (const invalid of [{ ...choices[0], acquisition: { ...choices[0].acquisition, moment: '' } }, { ...choices[0], acquisition: { ...choices[0].acquisition, slot: 1 } }, { ...choices[0], acquisition: { ...choices[0].acquisition, source: ' '.repeat(10) } }])
      assert.equal(validAvatarChoices([invalid, choices[1]], 2), false);
  }
  assert.equal(validAvatarChoices([avatarChoice(0), avatarChoice(1, false)], 2), false);
  assert.equal(validAvatarChoices([avatarChoice(0), { ...avatarChoice(1), relic: { ...relicChoice(1), relicId: relicChoice(0).relicId } }], 2), false);
});
test('Avatar selection needs reaffirmation and preserves class-specific exact choices', () => {
  for (const supernatural of [false, true]) {
    const source = avatarPreview(supernatural);
    const selected = applyReview(initialReview(source), 'select', [0, 2]);
    assert.equal(avatarSelection(source, selected, [0]), null);
    assert.deepEqual(avatarSelection(source, selected, [2, 0]), [avatarChoice(0, supernatural), avatarChoice(2, supernatural)]);
    assert.equal(avatarSelection({ ...source, level: 11 }, selected, [0, 2]), null);
  }
});
test('Avatar failed relic blocks mixed selection, not the valid remaining slot', () => {
  const source = { ...avatarPreview(), relicFailures: [{ slot: 1, error: 'generation_relic_unavailable' }] };
  const selected = applyReview(initialReview(source), 'select', [1, 2]);
  assert.equal(avatarSelection(source, selected, [1, 2]), null);
  assert.deepEqual(avatarSelection(source, applyReview(selected, 'unselect', [1]), [2]), [avatarChoice(2)]);
});
test('Avatar preparation requires exact command, acquisition and historical relic plan', () => {
  for (const supernatural of [false, true]) {
    const source = avatarPreview(supernatural), choice = avatarChoice(0, supernatural);
    const { moment, source: narrative } = choice.acquisition;
    const row = { slot: 0, avatarAcquisition: { commandId: 'real-id', moment, source: narrative }, ...(supernatural ? { initialRelic: source.avatarPlans[0].relicPlan } : {}) };
    assert.equal(matchesAvatarPreparation(source.avatarPlans, [choice], 'real-id', [row]), true);
    assert.equal(matchesAvatarPreparation(source.avatarPlans, [choice], 'other-id', [row]), false);
    assert.equal(matchesAvatarPreparation(source.avatarPlans, [choice], 'real-id', [{ ...row, avatarAcquisition: { ...row.avatarAcquisition, moment: 'Changed' } }]), false);
    assert.equal(matchesAvatarPreparation(source.avatarPlans, [choice], 'real-id', [{ ...row, initialRelic: supernatural ? undefined : relicPreview.relicPlans[0] }]), false);
  }
});
test('Avatar plans cannot become portable templates or leak in selected numeric export', () => {
  const source = { ...avatarPreview(false), level: 1, recipeVersion: 'quick-human-martial-partial-v2' };
  assert.equal(exportQuickTemplate(source), null);
  const exported = JSON.parse(selectedExport(source, applyReview(initialReview(source), 'select', [0])).json);
  assert.equal(exported.avatarPlans, undefined);
  assert.equal(JSON.stringify(exported).includes('Momento 0'), false);
});

const echoChoice = avatarChoice;
const echoPreview = (relic = true, origin = 'hybrid-divine-unawareness') => ({ ...preview, level: 6, originPreset: origin, firstEchoPlans: preview.candidates.map(({ slot }) => ({ choice: echoChoice(slot, relic), relicPlan: relic ? relicPreview.relicPlans[slot] : null })) });
test('historical First Echo plans respect origin, complete distinct slots and homogeneous access', () => {
  for (const origin of [undefined, 'hybrid-divine-unawareness', 'pure-demon', 'pure-goddess']) {
    assert.equal(supportsFirstEcho(origin), true);
    assert.equal(validFirstEchoChoices([echoChoice(0, false), echoChoice(1, false)], 2, origin), true);
  }
  assert.equal(supportsFirstEcho('profane-authored'), false);
  assert.equal(validFirstEchoChoices([echoChoice(0)], 1, 'pure-demon'), false);
  assert.equal(validFirstEchoChoices([echoChoice(0, false)], 1, 'profane-authored'), false);
  assert.equal(validFirstEchoChoices([echoChoice(0), echoChoice(1, false)], 2), false);
  assert.equal(validFirstEchoChoices([echoChoice(0), { ...echoChoice(1), relic: { ...relicChoice(1), relicId: relicChoice(0).relicId } }], 2), false);
  assert.equal(validFirstEchoChoices([{ ...echoChoice(0, false), acquisition: { slot: 0, moment: '', source: 'QA' } }], 1), false);
});
test('First Echo selection reaffirms individual history for martial, relic and pure candidates', () => {
  for (const [relic, origin] of [[true, 'hybrid-divine-unawareness'], [false, undefined], [false, 'pure-goddess']]) {
    const source = echoPreview(relic, origin);
    const review = applyReview(initialReview(source), 'select', [2, 0]);
    assert.equal(firstEchoSelection(source, review, [0]), null);
    assert.deepEqual(firstEchoSelection(source, review, [2, 0]), [echoChoice(0, relic), echoChoice(2, relic)]);
    assert.equal(firstEchoSelection({ ...source, level: 11 }, review, [0, 2]), null);
  }
});
test('First Echo invalid relic isolates historical slot without authorizing mixed selection', () => {
  const source = { ...echoPreview(), relicFailures: [{ slot: 1, error: 'generation_relic_unavailable' }] };
  const review = applyReview(initialReview(source), 'select', [1, 2]);
  assert.equal(firstEchoSelection(source, review, [1, 2]), null);
  assert.deepEqual(firstEchoSelection(source, applyReview(review, 'unselect', [1]), [2]), [echoChoice(2)]);
});
test('First Echo prepared rows bind each historical declaration, relic and private innate to its selected slot', () => {
  const source = echoPreview();
  const choices = [echoChoice(0), echoChoice(2)];
  const rows = choices.map(choice => ({ slot: choice.acquisition.slot, initialFirstEcho: { choice: choice.acquisition, relicPlan: source.firstEchoPlans[choice.acquisition.slot].relicPlan }, initialRelic: source.firstEchoPlans[choice.acquisition.slot].relicPlan }));
  assert.equal(matchesFirstEchoPreparation(source.firstEchoPlans, choices, rows), true);
  assert.equal(matchesFirstEchoPreparation(source.firstEchoPlans, choices, [...rows].reverse()), false);
  assert.equal(matchesFirstEchoPreparation(source.firstEchoPlans, choices, [{ ...rows[0], initialFirstEcho: rows[1].initialFirstEcho }, rows[1]]), false);
  assert.equal(matchesFirstEchoPreparation(source.firstEchoPlans, choices, [{ ...rows[0], initialRelic: undefined }, rows[1]]), false);
  const pure = echoPreview(false, 'pure-goddess');
  const choice = echoChoice(0, false);
  const innate = { slot: 0, name: 'Inata QA', concept: 'Conceito', description: '', limitations: '' };
  const row = { slot: 0, initialFirstEcho: { choice: choice.acquisition, relicPlan: null }, initialInnate: innate };
  assert.equal(matchesFirstEchoPreparation(pure.firstEchoPlans, [choice], [row], [innate]), true);
  assert.equal(matchesFirstEchoPreparation(pure.firstEchoPlans, [choice], [{ ...row, initialInnate: { ...innate, name: 'Outra' } }], [innate]), false);
});
test('First Echo declarations are not exported to portable templates or numeric selection export', () => {
  const source = { ...echoPreview(false, 'pure-demon'), recipeVersion: 'quick-human-martial-partial-v2' };
  assert.equal(exportQuickTemplate(source), null);
  const output = JSON.parse(selectedExport(source, applyReview(initialReview(source), 'select', [0])).json);
  assert.equal(output.firstEchoPlans, undefined);
  assert.equal(JSON.stringify(output).includes('Momento 0'), false);
});

const immortalChoice = slot => ({ slot, moment: `Momento ${slot}`, source: `Fonte ${slot}`, ageAtAcquisition: [5, 15, 40][slot], memoriesSacrificed: true });
const immortalPreview = () => ({ ...preview, level: 6, immortalPlans: preview.candidates.map(({ slot }) => ({ choice: immortalChoice(slot), evidence: `historical-${slot}` })) });
test('Immortal declarations require complete slots, valid age and explicit memorial cost, only human and hybrid', () => {
  const choices = [immortalChoice(0), immortalChoice(1)];
  for (const origin of [undefined, ...Object.keys(originPresets).filter(origin => origin.startsWith('hybrid-'))]) assert.equal(validImmortalChoices(choices, 2, origin), true);
  for (const origin of ['pure-demon', 'pure-goddess', 'profane-authored']) assert.equal(validImmortalChoices(choices, 2, origin), false);
  for (const change of [{ ageAtAcquisition: -1 }, { ageAtAcquisition: NaN }, { ageAtAcquisition: Infinity }, { ageAtAcquisition: null }, { memoriesSacrificed: false }, { moment: ' ' }, { source: '' }, { slot: 1 }])
    assert.equal(validImmortalChoices([{ ...choices[0], ...change }, choices[1]], 2), false);
  assert.equal(validImmortalChoices([{ ...choices[0], ageAtAcquisition: 0 }], 1), true);
  assert.equal(validImmortalChoices(choices, 3), false);
});
test('Immortal selection requires reaffirmation of individual nonconsecutive slots', () => {
  const source = immortalPreview();
  const review = applyReview(initialReview(source), 'select', [2, 0]);
  assert.equal(immortalSelection(source, review, [0]), null);
  assert.deepEqual(immortalSelection(source, review, [2, 0]), [immortalChoice(0), immortalChoice(2)]);
  assert.equal(immortalSelection({ ...source, level: 7 }, review, [2, 0]), null);
  assert.deepEqual(immortalSelection(source, applyReview(review, 'unselect', [0]), [2]), [immortalChoice(2)]);
});
test('Immortal prepared rows bind exact command, historic acquisition, conventional components and Inata per slot', () => {
  const choices = [immortalChoice(0), immortalChoice(2)];
  const command = '6c9c5360-8d08-4c2b-aecd-7d9076915e20';
  const innates = choices.map(({ slot }) => ({ slot, name: `Inata ${slot}`, concept: `Conceito ${slot}`, description: '', limitations: '' }));
  const rows = choices.map(({ slot, ...acquisition }, i) => ({ slot, immortality: { acquisition: { commandId: command, ...acquisition }, heart: 0, survival: 1, regeneration: 1, ageFrozen: true }, initialInnate: innates[i] }));
  assert.equal(matchesImmortalPreparation(choices, command, rows, innates), true);
  assert.equal(matchesImmortalPreparation(choices, 'other', rows, innates), false);
  assert.equal(matchesImmortalPreparation(choices, command, rows.slice().reverse(), innates), false);
  assert.equal(matchesImmortalPreparation(choices, command, [{ ...rows[0], initialInnate: innates[1] }, rows[1]], innates), false);
  assert.equal(matchesImmortalPreparation(choices, command, rows), false);
  for (const change of [{ heart: 1 }, { survival: 2 }, { regeneration: 0 }, { ageFrozen: false }, { acquisition: { ...rows[0].immortality.acquisition, ageAtAcquisition: 6 } }, { acquisition: { ...rows[0].immortality.acquisition, memoriesSacrificed: false } }])
    assert.equal(matchesImmortalPreparation(choices, command, [{ ...rows[0], immortality: { ...rows[0].immortality, ...change } }, rows[1]], innates), false);
});
test('Immortal historical declarations are excluded from portable templates and numeric exports', () => {
  const source = { ...immortalPreview(), level: 1, recipeVersion: 'quick-human-martial-partial-v2' };
  assert.equal(exportQuickTemplate(source), null);
  const output = JSON.parse(selectedExport(source, applyReview(initialReview(source), 'select', [0])).json);
  assert.equal(output.immortalPlans, undefined);
  assert.equal(JSON.stringify(output).includes('Momento 0'), false);
});
test('cada valor diz se foi automático, manual ou preservado, e pino antigo não ganha origem inventada', () => {
  assert.equal(valueOrigin(manualPreview, 0, 'skill', 'skill-00'), 'automática');
  const moved = manualTransferPlan(manualPreview, manualRows, 0, 'skill', 'skill-00', 'skill-02', '2');
  const after = { ...manualPreview, seedOverrides: moved.seeds, candidates: [{ ...manualRow, skills: moved.values.map(v => ({ id: v.id, points: v.points })) }, manualPreview.candidates[1]] };
  assert.deepEqual(['skill-00', 'skill-02', 'skill-01'].map(id => valueOrigin(after, 0, 'skill', id)), ['manual', 'manual', 'preservada']);
  // Outra categoria e outro candidato não mudam.
  assert.equal(valueOrigin(after, 0, 'attribute', '0'), 'automática'); assert.equal(valueOrigin(after, 1, 'skill', 'skill-00'), 'automática');
  // Travar depois conserva "manual"; soltar volta a ser automático.
  const locked = { ...after, seedOverrides: stageSeeds(after, applyReview(manualRows, 'select', [0]), '9', true, false, [], ['skill-00', 'skill-01'], [], false) };
  assert.deepEqual(['skill-00', 'skill-01', 'skill-02'].map(id => valueOrigin(locked, 0, 'skill', id)), ['manual', 'preservada', 'automática']);
  // Segunda transferência não apaga a primeira.
  const again = manualTransferPlan(after, manualRows, 0, 'skill', 'skill-02', 'skill-03', '1');
  assert.equal(valueOrigin({ ...after, seedOverrides: again.seeds }, 0, 'skill', 'skill-00'), 'manual');
  const legacy = { ...manualPreview, seedOverrides: [{ slot: 0, skillsSeed: '1', skillPins: manualRow.skills.map(s => ({ id: s.id, points: s.points })) }] };
  assert.equal(valueOrigin(legacy, 0, 'skill', 'skill-00'), 'fixada, origem não registrada');
  const relocked = { ...legacy, seedOverrides: stageSeeds(legacy, applyReview(manualRows, 'select', [0]), '9', true, false, [], ['skill-00'], [], false) };
  assert.equal(valueOrigin(relocked, 0, 'skill', 'skill-00'), 'fixada, origem não registrada');
});

test('limites: campo vazio é sem limite, e o que não tem leitura única é recusado', () => {
  const form = (values, priorities) => parseLimitsForm(name => values[name] ?? '', priorities);
  assert.equal(form({}), undefined);
  assert.deepEqual(form({ 'limit-attribute-1-max': '4', 'limit-attribute-0-min': ' 9 ', 'limit-skill-stealth-min': '0', 'limit-skill-stealth-max': '3', 'limit-skill-medicine-excluded': 'on' }),
    { attributes: [{ kind: 0, minimum: 9 }, { kind: 1, maximum: 4 }], skills: [{ id: 'medicine', excluded: true }, { id: 'stealth', minimum: 0, maximum: 3 }] });
  for (const bad of [{ 'limit-attribute-0-min': '0' }, { 'limit-attribute-0-min': '5', 'limit-attribute-0-max': '4' }, { 'limit-attribute-0-min': '1,5' }, { 'limit-attribute-0-min': '-1' },
    { 'limit-attribute-0-min': '1e3' }, { 'limit-skill-stealth-max': '11' }, { 'limit-skill-stealth-min': '1', 'limit-skill-stealth-excluded': 'on' }]) assert.equal(form(bad), null);
  assert.equal(form({ 'limit-skill-stealth-excluded': 'on' }, ['stealth']), null);
  for (const bad of [null, [], { other: [] }, { attributes: [{ kind: 6, minimum: 1 }] }, { attributes: [{ kind: 0 }] }, { attributes: [{ kind: 0, minimum: 1 }, { kind: 0, maximum: 9 }] },
    { skills: [{ id: 'unknown', minimum: 1 }] }, { skills: [{ id: 'stealth', excluded: false }] }]) assert.equal(normalizeQuickLimits(bad), null);
  assert.deepEqual([{ minimum: 2 }, { maximum: 3 }, { minimum: 2, maximum: 2 }, { minimum: 0, maximum: 3 }, { excluded: true }].map(limitText),
    ['pelo menos 2', 'até 3', 'exatamente 2', 'de 0 a 3', 'excluída']);
});

test('peso por perícia: inteiro de 1 a 1.000.000, sozinho ou com limite, nunca junto da prioridade ou da exclusão', () => {
  const form = (values, priorities) => parseLimitsForm(name => values[name] ?? '', priorities);
  assert.deepEqual(form({ 'limit-skill-stealth-weight': '3', 'limit-skill-insight-weight': '2', 'limit-skill-insight-max': '4' }), { skills: [{ id: 'insight', maximum: 4, weight: 2 }, { id: 'stealth', weight: 3 }] });
  for (const bad of [{ 'limit-skill-stealth-weight': '0' }, { 'limit-skill-stealth-weight': '1000001' }, { 'limit-skill-stealth-weight': '1,5' }, { 'limit-skill-stealth-weight': '2', 'limit-skill-stealth-excluded': 'on' }]) assert.equal(form(bad), null);
  assert.equal(form({ 'limit-skill-stealth-weight': '2' }, ['stealth']), null);
  assert.deepEqual([{ weight: 3 }, { maximum: 4, weight: 2 }].map(limitText), ['peso 3', 'até 4, peso 2']);
});

test('peso por atributo: inteiro de 1 a 1.000.000, sozinho ou com limite, nunca num template com especialização', () => {
  const form = values => parseLimitsForm(name => values[name] ?? '');
  const limits = form({ 'limit-attribute-5-weight': '3', 'limit-attribute-0-weight': '2', 'limit-attribute-0-min': '4' });
  assert.deepEqual(limits, { attributes: [{ kind: 0, minimum: 4, weight: 2 }, { kind: 5, weight: 3 }] });
  for (const bad of ['0', '1000001', '1,5', '-1']) assert.equal(form({ 'limit-attribute-0-weight': bad }), null);
  assert.equal(weighsAttributes(limits), true); assert.equal(weighsAttributes({ attributes: [{ kind: 0, minimum: 1 }], skills: [{ id: 'stealth', weight: 2 }] }), false); assert.equal(weighsAttributes(undefined), false);
  const template = parseQuickTemplate(exportQuickTemplate({ ...templatePreview, specialization: 0, primary: [], secondary: [], limits }));
  assert.deepEqual(template.limits, limits);
  const special = { ...template, specialization: 75, primary: [0, 1], secondary: [2, 3] };
  assert.equal(parseQuickTemplate(JSON.stringify(special)), null);
  assert.notEqual(parseQuickTemplate(JSON.stringify({ ...special, limits: { attributes: [{ kind: 0, minimum: 4 }] } })), null);
});

test('limites: a resposta precisa repetir e cumprir o pedido, e o template os carrega', () => {
  const limits = { attributes: [{ kind: 0, minimum: 3, maximum: 6 }], skills: [{ id: 'medicine', excluded: true }, { id: 'stealth', maximum: 2 }] };
  const preview = (base, skills, sent = limits) => ({ limits: sent, candidates: [{ slot: 0, attributes: [{ kind: 0, base }], skills }] });
  assert.equal(respectsLimits(preview(6, [{ id: 'stealth', points: 2 }]), limits), true);
  assert.equal(respectsLimits(preview(7, []), limits), false);
  assert.equal(respectsLimits(preview(2, []), limits), false);
  assert.equal(respectsLimits(preview(5, [{ id: 'medicine', points: 1 }]), limits), false);
  assert.equal(respectsLimits(preview(5, [{ id: 'stealth', points: 3 }]), limits), false);
  assert.equal(respectsLimits({ ...preview(5, []), limits: undefined }, limits), false);
  assert.equal(respectsLimits(preview(5, []), undefined), false);
  const template = parseQuickTemplate(exportQuickTemplate({ ...templatePreview, limits }));
  assert.deepEqual(template.limits, limits);
  assert.deepEqual(quickTemplateRequest(template, '7', 3, 9).limits, limits);
  assert.equal('limits' in parseQuickTemplate(exportQuickTemplate(templatePreview)), false);
  const answer = { ...templatePreview, limits, seed: '7', campaignRevision: 9, seedOverrides: null };
  assert.equal(matchesQuickTemplate(answer, template, '7', 3, 9), true);
  assert.equal(matchesQuickTemplate({ ...answer, limits: undefined }, template, '7', 3, 9), false);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, limits: { attributes: [{ kind: 0 }] } })), null);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, skillPriorities: ['medicine'] })), null);
});

test('estado inicial: número e fonte juntos, texto cru enquanto digita e ida e volta sem perda', () => {
  const form = (hp, hpSource = '', energy = '', energySource = '') => ({ hp, hpSource, energy, energySource });
  assert.equal(parseInitial(undefined), undefined); assert.equal(parseInitial(form(' ')), undefined);
  assert.deepEqual(parseInitial(form('2,5', ' Emboscada ', '10', 'Marcha')), { hp: { amount: 2.5, source: 'Emboscada' }, energy: { amount: 10, source: 'Marcha' } });
  assert.deepEqual(parseInitial(form('', '', '10', 'Marcha')), { energy: { amount: 10, source: 'Marcha' } });
  for (const bad of [form('1'), form('', 'Fonte'), form('0', 'F'), form('0,0', 'F'), form('-1', 'F'), form('1e3', 'F'), form('1.000,5', 'F'), form('1,00001', 'F'), form('1000000001', 'F'), form('x', 'F'), form('1', 'a'.repeat(301)), form('1', 'F', '2')]) assert.equal(parseInitial(bad), null);
  const rows = [{ slot: 0, favorite: false, selected: true, discarded: false }, { slot: 1, favorite: false, selected: false, discarded: true }];
  const typed = editInitial(editInitial(rows, 0, { hp: '2,5' }), 0, { hpSource: 'Emboscada' });
  assert.throws(() => toDraftRows(editInitial(rows, 0, { hp: '2,5' })), /Candidato 1/);
  assert.equal(editInitial(rows, 1, { hp: '1' })[1], rows[1]);
  assert.deepEqual(editInitial(editInitial(typed, 0, { hp: '' }), 0, { hpSource: '' })[0], rows[0]);
  const sent = toDraftRows(typed);
  assert.deepEqual(sent[0].initialState, { hp: { amount: 2.5, source: 'Emboscada' } }); assert.equal('initialState' in sent[1], false);
  assert.deepEqual(toDraftRows(fromDraftRows(sent))[0].initialState, sent[0].initialState);
  const stored = sent.map(row => ({ ...row, name: null, description: '' }));
  assert.equal(sameDraftRows(stored, sent), true);
  assert.equal(sameDraftRows([{ ...sent[0], initialState: { hp: { amount: 3, source: 'Emboscada' } } }, sent[1]], sent), false);
  assert.equal(sameDraftRows([{ ...sent[0], initialState: undefined }, sent[1]], sent), false);
});

test('atributo extraordinário: só com atributo, valor, custo e fonte digitados, sem padrão, e com resposta conferida', () => {
  const attributes = [0, 1, 2, 3, 4, 5].map(kind => ({ kind, natural: 10, cost: 10, invested: 0, base: 10, modifier: 0 }));
  const base = { ...preview, candidates: [0, 1].map(slot => ({ ...row(slot, 10), attributes })) };
  for (const [kind, value, cost, source] of [['', '777', '0', 'F'], ['5', '', '0', 'F'], ['5', '777', '', 'F'], ['5', '777', '0', ' '], ['5', '10', '0', 'F'],
    ['5', '77.5', '0', 'F'], ['5', '777', '-1', 'F'], ['5', '1000001', '0', 'F'], ['6', '777', '0', 'F'], ['5', '777', '0', 'a'.repeat(301)]])
    assert.equal(naturalPlan(base, 1, kind, value, cost, source, () => 'g'), null);
  assert.equal(naturalPlan(base, 2, '5', '777', '0', 'F', () => 'g'), null);
  const plan = naturalPlan(base, 1, '5', ' 777 ', '0', ' Fonte ', () => 'g1');
  const grant = { id: 'g1', slot: 1, kind: 5, value: 777, budgetCost: 0, source: 'Fonte' };
  assert.deepEqual(plan, { slot: 1, grants: [grant] });

  const changed = attributes.map(item => item.kind === 5 ? { ...item, natural: 777, cost: 0, base: 777 } : item);
  const after = { ...base, initialNaturals: plan.grants, candidates: [base.candidates[0], { ...base.candidates[1], attributes: changed }] };
  assert.equal(matchesNaturalPlan(base, after, plan), true);
  assert.equal(matchesNaturalPlan(base, { ...after, initialNaturals: undefined }, plan), false);
  assert.equal(matchesNaturalPlan(base, { ...after, initialNaturals: [{ ...grant, id: 'outro' }] }, plan), false);
  assert.equal(matchesNaturalPlan(base, { ...after, seed: '2' }, plan), false);
  assert.equal(matchesNaturalPlan(base, { ...after, candidates: [after.candidates[1], after.candidates[1]] }, plan), false);
  assert.equal(matchesNaturalPlan(base, { ...after, candidates: [{ ...after.candidates[0], skills: [{ id: 'stealth', points: 1 }] }, after.candidates[1]] }, plan), false);
  assert.equal(matchesNaturalPlan(base, { ...after, candidates: base.candidates }, plan), false);
  const leaked = changed.map(item => item.kind === 0 ? { ...item, natural: 40 } : item);
  assert.equal(matchesNaturalPlan(base, { ...after, candidates: [base.candidates[0], { ...base.candidates[1], attributes: leaked }] }, plan), false);

  // Trocar é por atributo; tirar volta ao que era. Os outros candidatos ficam com os seus.
  const second = naturalPlan(after, 0, '2', '30', '4', 'Outra', () => 'g2');
  assert.deepEqual(second.grants.map(item => [item.slot, item.kind]), [[0, 2], [1, 5]]);
  assert.deepEqual(naturalPlan(after, 1, '5', '12', '1', 'Nova', () => 'g3').grants, [{ ...grant, id: 'g3', value: 12, budgetCost: 1, source: 'Nova' }]);
  assert.equal(matchesNaturalPlan(after, base, withoutNatural(after, 1, 5)), true);

  // Template não leva; a exportação leva só a dos selecionados.
  const reviewed = initialReview(after);
  assert.equal(JSON.parse(selectedExport(after, applyReview(reviewed, 'select', [0])).json).initialNaturals, undefined);
  assert.deepEqual(JSON.parse(selectedExport(after, applyReview(reviewed, 'select', [1])).json).initialNaturals, [grant]);
  const recipe = { ...after, recipeVersion: 'quick-human-martial-partial-v2' };
  assert.notEqual(exportQuickTemplate(recipe), null);
  assert.equal(exportQuickTemplate(recipe), exportQuickTemplate({ ...recipe, initialNaturals: undefined }));
});

test('sorteio de nível: formulário, template e exportação não inventam nem ajustam peso', () => {
  assert.equal(parseLevelsForm('  '), undefined);
  assert.deepEqual(parseLevelsForm(' 4;1 \r\n1 ; 20'), [{ level: 1, weight: 20 }, { level: 4, weight: 1 }]);
  for (const wrong of ['5;1', '0;1', '1;0', '1;1000001', '1;1\n1;2', '1', '1;2;3', '1,5;1', '1;1,5', '1;1\n\n2;1', '-1;1', 'a;1']) assert.equal(parseLevelsForm(wrong), null, wrong);
  for (const wrong of [null, [], {}, [{ level: 1 }], [{ level: 1, weight: 1, extra: 1 }], [{ level: '1', weight: 1 }]]) assert.equal(normalizeLevels(wrong), null);

  const levelChoices = [{ level: 1, weight: 1 }, { level: 4, weight: 2 }];
  const template = parseQuickTemplate(exportQuickTemplate({ ...templatePreview, levelChoices }));
  assert.deepEqual(template.levelChoices, levelChoices);
  assert.deepEqual(quickTemplateRequest(template, '7', 3, 9).levelChoices, levelChoices);
  assert.equal('levelChoices' in parseQuickTemplate(exportQuickTemplate(templatePreview)), false);
  assert.equal(parseQuickTemplate(JSON.stringify({ ...template, levelChoices: [{ level: 5, weight: 1 }] })), null);

  const budget = { attributes: 1, skills: 2, masteries: 3, talents: 4 };
  const drawn = { ...preview, level: 2, levelChoices, candidates: [{ ...row(0, 10), level: 4, budget }, { ...row(1, 30), level: 1, budget }] };
  assert.equal(levelLabel(drawn), 'sorteado'); assert.equal(levelLabel(preview), '1');
  assert.deepEqual([candidateLevel(drawn, drawn.candidates[0]), candidateLevel(drawn, row(2, 1)), candidateLevel(preview, preview.candidates[0])], [4, null, 1]);
  assert.equal(respectsLevels(drawn, levelChoices), true); assert.equal(respectsLevels(preview, undefined), true);
  assert.equal(respectsLevels(drawn, undefined), false); assert.equal(respectsLevels(preview, levelChoices), false);
  for (const patch of [{ level: 3 }, { level: undefined }, { budget: undefined }])
    assert.equal(respectsLevels({ ...drawn, candidates: [{ ...drawn.candidates[0], ...patch }] }, levelChoices), false);
  assert.equal(respectsLevels({ ...preview, candidates: [{ ...row(0, 1), level: 1 }] }, undefined), false);
  const file = selectedExport(drawn, applyReview(initialReview(drawn), 'select', [0, 1]));
  assert.deepEqual(file.csv.split('\r\n').slice(1, 3).map(line => line.split(',')[2]), ['4', '1']);
  assert.deepEqual(JSON.parse(file.json).levelChoices, levelChoices);
  assert.equal('levelChoices' in JSON.parse(selectedExport(preview, applyReview(initialReview(preview), 'select', [0])).json), false);
});
test('sorteio de nível: edição usa o orçamento do candidato e recusa resposta que troque o nível', () => {
  const levelChoices = [{ level: 1, weight: 1 }, { level: 4, weight: 2 }];
  const total = kind => manualPreview.candidates[0][kind].reduce((sum, item) => sum + (kind === 'skills' ? item.points : item.cost + item.invested), 0);
  const own = { attributes: total('attributes'), skills: total('skills'), masteries: 0, talents: 0 };
  // O orçamento da receita está errado de propósito: só o do candidato fecha a conta.
  const source = { ...manualPreview, levelChoices, seedOverrides: [], budget: { attributes: 1, skills: 1, masteries: 1, talents: 1 },
    candidates: manualPreview.candidates.map((item, i) => i ? item : { ...item, genetics: undefined, level: 4, budget: own }) };
  const lost = { ...source, candidates: source.candidates.map(item => ({ ...item, budget: undefined })) };
  for (const [category, from, to] of [['attribute', '0', '1'], ['skill', 'skill-00', 'skill-02']]) {
    assert.ok(manualTransferPlan(source, manualRows, 0, category, from, to, '1'), category);
    assert.equal(manualTransferPlan(lost, manualRows, 0, category, from, to, '1'), null);
  }
  assert.equal(respectsStageLocks(source, source, [0], true, [], true), true);
  for (const patch of [{ level: 1 }, { budget: { ...own, skills: 0 } }])
    assert.equal(respectsStageLocks(source, { ...source, candidates: source.candidates.map((item, i) => i ? item : { ...item, ...patch }) }, [0], true, [], true), false);
});

test('lesão inicial precisa de região, condição e fonte, e linha ruim segura o rascunho em vez de sumir', () => {
  const injury = (changes = {}) => ({ region: ' braço ', condition: 'fratura antiga', source: 'Queda', ...changes });
  const form = injuries => ({ hp: '', hpSource: '', energy: '', energySource: '', injuries });
  assert.deepEqual(parseInitial(form([injury(), injury({ region: 'olho', neurological: true })])), { injuries: [{ region: 'braço', condition: 'fratura antiga', source: 'Queda' }, { region: 'olho', condition: 'fratura antiga', source: 'Queda', neurological: true }] });
  assert.equal(parseInitial(form([])), undefined);
  for (const wrong of [{ region: ' ' }, { condition: '' }, { source: '' }, { region: 'a'.repeat(101) }, { condition: 'a'.repeat(301) }, { source: 'a'.repeat(301) }])
    assert.equal(parseInitial(form([injury({ region: 'perna' }), injury(wrong)])), null, JSON.stringify(wrong));
  assert.equal(parseInitial(form([injury(), injury({ region: 'braço', source: 'Outra' })])), null);
  assert.equal(parseInitial(form(Array.from({ length: 11 }, (_, i) => injury({ region: `r${i}` })))), null); assert.equal(parseInitial(form(Array.from({ length: 10 }, (_, i) => injury({ region: `r${i}` })))).injuries.length, 10);
  // Lesão boa não esconde déficit errado.
  assert.equal(parseInitial({ ...form([injury()]), hp: '3' }), null);
  let rows = editInitial(initialReview(preview), 0, { injuries: [injury({ region: '' })] });
  assert.throws(() => toDraftRows(rows), /Cada lesão precisa de região, condição e fonte/);
  rows = editInitial(rows, 0, { injuries: [injury({ neurological: false })] });
  const saved = toDraftRows(rows); assert.deepEqual(saved[0].initialState, { injuries: [{ region: 'braço', condition: 'fratura antiga', source: 'Queda' }] });
  assert.ok(sameDraftRows(saved, toDraftRows(fromDraftRows(saved)))); assert.ok(!sameDraftRows(saved, toDraftRows(editInitial(rows, 0, { injuries: [injury({ source: 'Outra' })] }))));
  assert.equal(editInitial(rows, 0, { injuries: [] })[0].initial, undefined);
  assert.deepEqual(editInitial(editInitial(rows, 0, { hp: '1' }), 0, { injuries: [] })[0].initial, { hp: '1', hpSource: '', energy: '', energySource: '' });
});
test('a ficha preparada precisa trazer o mesmo estado inicial, com a mesma fonte e na mesma ordem', () => {
  const one = { region: 'braço', condition: 'x', source: 'y' }, two = { ...one, region: 'olho', neurological: true };
  assert.ok(sameInitial(undefined, undefined)); assert.ok(sameInitial({ injuries: [one, two] }, { injuries: [{ ...one, neurological: false }, two] })); assert.ok(sameInitial({ hp: { amount: 1, source: 'z' } }, { hp: { source: 'z', amount: 1 } }));
  for (const other of [undefined, { injuries: [one] }, { injuries: [two, one] }, { injuries: [one, { ...two, neurological: false }] }, { injuries: [one, { ...two, source: 'w' }] }, { injuries: [one, { ...two, condition: 'w' }] }, { hp: { amount: 1, source: 'z' }, injuries: [one, two] }])
    assert.ok(!sameInitial(other, { injuries: [one, two] }), JSON.stringify(other));
  assert.ok(!sameInitial({ hp: { amount: 1, source: 'z' } }, { energy: { amount: 1, source: 'z' } })); assert.ok(!sameInitial({ hp: { amount: 1, source: 'z' } }, { hp: { amount: 1, source: 'w' } }));
});
test('classificação neurológica faz parte da lesão, no registro e na ficha de hoje', () => {
  const plain = { region: 'nuca', condition: 'trauma' }, nerve = { ...plain, neurological: true };
  assert.equal(injuryText(plain), 'nuca: trauma'); assert.equal(injuryText(nerve), 'nuca: trauma (neurológica)');
  assert.equal(injuryToday(plain, { ...plain, neurological: false }), ''); assert.equal(injuryToday(nerve, nerve), '');
  assert.equal(injuryToday(plain, nerve), ' (hoje, a ficha diz nuca: trauma (neurológica))');
  assert.equal(injuryToday(nerve, { ...plain, neurological: false }), ' (hoje, a ficha diz nuca: trauma, sem a marca de neurológica)');
  assert.equal(injuryToday(plain, { ...plain, condition: 'curado' }), ' (hoje, a ficha diz nuca: curado)'); assert.equal(injuryToday(plain, { ...plain, region: 'testa' }), ' (hoje, a ficha diz testa: trauma)');
  assert.equal(injuryToday(plain, undefined), ' (hoje, não está mais no registro da ficha)');
});

test('D09-061: posto de Vox é pedido inteiro, sobrevive ao template e é conferido em cada candidato', () => {
  const form = text => parseLimitsForm(name => name === 'vox-rank' ? text : '');
  assert.deepEqual(form('2'), { voxRank: 2 }); assert.equal(form(''), undefined);
  for (const text of ['0', '6', '1,5', 'x']) assert.equal(form(text), null, text);
  const preview = (limits, vox) => ({ limits, candidates: [{ attributes: [], skills: [], masteries: vox === undefined ? [] : [{ id: 'vox', rank: vox, purchasedPoints: vox }] }] });
  assert.ok(respectsLimits(preview({ voxRank: 2 }, 2), { voxRank: 2 })); assert.ok(respectsLimits(preview(undefined), undefined));
  assert.equal(respectsLimits(preview({ voxRank: 2 }, 1), { voxRank: 2 }), false); assert.equal(respectsLimits(preview({ voxRank: 2 }), { voxRank: 2 }), false);
  assert.equal(respectsLimits(preview(undefined, 1), undefined), false);
});

test('capacidade central diz se dá para pagar, se não dá ou se ainda não se sabe', () => {
  const text = payments => racialText({ role: 0, availability: 1, abilities: [], payments }).join(' ');
  const pay = (status, change = {}) => [{ ability: 0, name: 'Strahl', status, ...change }];
  assert.match(text(pay(0, { energyCost: 5000 })), /Strahl: dá para ativar, por 5000 de Energy\./);
  assert.match(text(pay(0, { energyCost: 5000, hpCost: 30 })), /só com sacrifício vital.*tira 30 de HP\./);
  assert.match(text(pay(0, { energyCost: 5000, hpCost: 90, lethal: true })), /derrubar ou matar quem usa/);
  assert.match(text(pay(0, { energyCost: 0 })), /sem custo/);
  assert.match(text(pay(1, { energyCost: 3000, reason: 'energy_limit_exceeded' })), /não dá para ativar.*acima da vazão/);
  assert.match(text(pay(1, { energyCost: 3000, reason: 'insufficient_energy' })), /não dá para ativar.*falta Energy/);
  assert.match(text(pay(2)), /ainda não verificável/); assert.doesNotMatch(text(pay(2)), /dá para ativar/);
  assert.doesNotMatch(text(undefined), /ativar/);
});
