import assert from 'node:assert/strict';
import test from 'node:test';
import { matchesRebalance, parseFocus, rebalanceChanges } from '../src/rebalance.ts';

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
