import assert from 'node:assert/strict';
import test from 'node:test';
import { matchesRebalance, parseFocus, rebalanceChanges, rebalanceEdit, removalText } from '../src/rebalance.ts';

const outcome = { status: 0, operations: 10, attribute: 0, effects: [] };
const now = { investments: [{ kind: 0, investedPoints: 5 }, { kind: 1, investedPoints: 3 }], skills: [{ id: 'stealth', points: 4 }, { id: 'medicine', points: 1 }] };
const request = { expectedRevision: 3, focus: {}, coherence: 0, careful: false, keepAttributes: [], keepSkills: ['medicine'] };
const good = { campaignRevision: 3, characterId: 'a', version: 'character-rebalance-v1', outcome, beforeInvestments: now.investments, beforeSkills: now.skills,
  investments: [{ kind: 0, investedPoints: 8 }, { kind: 1, investedPoints: 0 }], skillPoints: now.skills };

test('sugestão só vale para a ficha da tela, com o mesmo gasto e as travas respeitadas', () => {
  const ok = change => matchesRebalance({ ...good, ...change }, 'a', request, now);
  assert.ok(ok({})); assert.ok(ok({ investments: [], skillPoints: [] }));
  for (const wrong of [{ characterId: 'b' }, { campaignRevision: 4 }, { version: 'x' }, { investments: [{ kind: 0, investedPoints: 9 }, { kind: 1, investedPoints: 0 }] }, { investments: [{ kind: 1, investedPoints: 8 }, { kind: 0, investedPoints: 0 }] },
    { investments: [] }, { skillPoints: [{ id: 'stealth', points: 3 }, { id: 'medicine', points: 2 }] }, { beforeSkills: [{ id: 'stealth', points: 5 }, { id: 'medicine', points: 0 }] }, { investments: [{ kind: 0, investedPoints: 9 }, { kind: 1, investedPoints: -1 }] }])
    assert.equal(ok(wrong), false, JSON.stringify(wrong));
  assert.deepEqual(rebalanceChanges(good, ['FOR', 'VEL'], id => id), [{ name: 'FOR', before: 5, after: 8 }, { name: 'VEL', before: 3, after: 0 }]);
});
test('foco em branco, acima de 10 ou todo zerado não vira pedido', () => {
  const read = (all, own = {}) => parseFocus(key => own[key] ?? all);
  assert.deepEqual(read('1'), { attack: 1, endurance: 1, energy: 1, mobility: 1, skills: 1 });
  for (const wrong of [read('0'), read(''), read('11'), read('1', { attack: '-1' }), read('1', { skills: '1,5' })]) assert.equal(wrong, null);
});

test('postos e talentos só entram quando pedidos, e o que é aprendido, travado ou protegido não se mexe', () => {
  const sheet = { ...now, masteries: [{ groupId: 'bows', rank: 3, purchasedPoints: 2 }, { groupId: 'blunt', rank: 1, purchasedPoints: 1 }, { groupId: 'shields', rank: 1, purchasedPoints: 4 }], talents: ['A', 'B', 'G'].map(definitionId => ({ definitionId, version: '1' })) };
  const pin = id => ({ id, version: '1' }), asked = { ...request, ranks: true, talents: true, keepMasteries: [], dropTalents: ['A'] };
  const rows = [{ id: 'blunt', learned: 0, before: 1, after: 0, protected: false }, { id: 'bows', learned: 1, before: 2, after: 3, protected: false }, { id: 'shields', learned: 1, before: 4, after: 4, protected: true }];
  const ranks = { rows, investments: [{ id: 'blunt', purchasedPoints: 0 }, { id: 'bows', purchasedPoints: 3 }] };
  const talents = { choice: { before: [pin('A'), pin('B')], after: [pin('C')], protected: ['G'], removed: [{ id: 'A', dependents: ['B'] }], spent: 2 }, investments: [pin('C')] };
  const ok = (change = {}, order = asked) => matchesRebalance({ ...good, investments: [], skillPoints: [], ranks, talents, ...change }, 'a', order, sheet);
  assert.ok(ok()); assert.ok(!ok({}, request)); assert.ok(!ok({ ranks: undefined })); assert.ok(!ok({}, { ...asked, keepMasteries: ['bows'] })); assert.ok(!ok({}, { ...asked, keepTalents: ['B'] })); assert.ok(!ok({}, { ...asked, dropTalents: ['C'] }));
  const changedRow = (index, change) => ({ ranks: { ...ranks, rows: rows.map((row, i) => i === index ? { ...row, ...change } : row) } });
  for (const wrong of [changedRow(1, { after: 4 }), changedRow(1, { learned: 0 }), changedRow(2, { after: 3 }), { talents: { ...talents, choice: { ...talents.choice, removed: [{ id: 'A', dependents: [] }] } } }, { talents: { ...talents, choice: { ...talents.choice, protected: [] } } }, { talents: { ...talents, investments: [pin('D')] } }])
    assert.ok(!ok(wrong), JSON.stringify(wrong));
  assert.deepEqual(rebalanceEdit({ ...good, investments: [], skillPoints: [], ranks, talents }), { masteryInvestments: ranks.investments, talentInvestments: [pin('C')] });
  assert.deepEqual(rebalanceChanges({ ...good, investments: [], skillPoints: [], ranks }, [], id => id).map(row => [row.name, row.before, row.after]), [['Maestria Contundentes', 1, 0], ['Maestria Arcos', 3, 4]]);
  assert.equal(removalText({ id: 'A', dependents: ['B'] }, id => id), 'Sai A, e com ele B, que depende dele.');
});

test('postos raciais e de Vox comprados entram na troca com o nome certo', () => {
  const sheet = { ...now, masteries: [{ groupId: 'racial-strahl', rank: 3, purchasedPoints: 2 }, { groupId: 'vox', rank: 1, purchasedPoints: 1 }] }, asked = { ...request, ranks: true, keepMasteries: [] };
  const rows = [{ id: 'racial-strahl', learned: 1, before: 2, after: 0, protected: false }, { id: 'racial-regeneration', learned: 0, before: 0, after: 3, protected: false }, { id: 'vox', learned: 0, before: 1, after: 0, protected: false }];
  const value = { ...good, investments: [], skillPoints: [], ranks: { rows, investments: rows.map(row => ({ id: row.id, purchasedPoints: row.after })) } };
  assert.ok(matchesRebalance(value, 'a', asked, sheet)); assert.ok(!matchesRebalance(value, 'a', { ...asked, keepMasteries: ['racial-strahl'] }, sheet));
  assert.deepEqual(rebalanceChanges(value, [], id => id).map(row => [row.name, row.before, row.after]), [['Maestria Strahl', 3, 1], ['Maestria Regeneração', 0, 3], ['Maestria Vox', 1, 0]]);
});
