import { expect, type BrowserContext } from '@playwright/test';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

export const talent = (name: string, effects: [number, number | null][], uses: number | null = null) => ({ id: name, name, category: 'Fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture', version: 'test-1', verified: true, public: true, maxUses: uses, restRecharge: uses ? 1 : 0, effects: effects.map(([kind, value]) => ({ kind, value, description: 'Fixture' })) });
// Duas fichas, os talentos autorizados e um encontro começado, com a vez de quem joga.
export async function duel(gm: BrowserContext, player: BrowserContext, talentCatalog: ReturnType<typeof talent>[], maneuvers: number[] = []) {
  await login(gm.request); const user = await login(player.request, 'a@dualidade.test');
  const id = ((await (await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Talentos ${crypto.randomUUID()}` })).json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async () => (await (await gm.request.get(path)).json()) as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  const invite = await command(9, { email: user.email }); expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  const owned = (await command(0, { name: 'Duelista', campaignVisible: true })).createdId; const target = (await command(0, { name: 'Alvo', campaignVisible: true })).createdId; await command(2, { targetId: owned, userId: user.id });
  for (const targetId of [owned, target]) { await command(14, { targetId, sheetChange: { action: 0 } }); await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 1000 }, reason: 'Fixture' } }); await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 0, reason: 'Fixture' } }); await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } }); }
  await command(15, { talentCatalog, reason: 'Fixture' });
  for (const t of talentCatalog) { await command(23, { talentPin: { id: t.id, version: t.version }, reason: 'Autorização de fixture' }); await command(14, { targetId: owned, sheetChange: { action: 9, talentId: t.id } }); }
  await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [{ id: 'greatsword', version: '1', name: 'Montante sintético', kind: 0, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 30, weapon: { family: 'long-blades', dice: [{ count: 1, sides: 6 }], allowedAttributes: [0], reachMetres: 2, hands: 2 } }] } } });
  await command(19, { assetChange: { action: 9, id: 'blade', modelId: 'greatsword', modelVersion: '1', characterId: owned, quantity: 1, position: 'mãos', reason: 'Fixture' } });
  const profiles = [owned, target].map((characterId, i) => ({ characterId, position: { x: i }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', anatomy: [],
    attacks: [{ id: 'hit', name: 'Golpe de montante', source: 'Fixture', version: '1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 8 }], knownToController: true, ...(i === 0 ? { weaponId: 'blade' } : {}) }],
    ...(i === 0 ? { maneuverApprovals: maneuvers.map(kind => ({ kind, targetId: target, source: 'Fixture' })) } : {}) }));
  await command(20, { combatChange: { action: 0, name: 'Duelo sintético', reason: 'Fixture', profiles } });
  await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [owned, target].sort().map(key => ({ sides: 20, value: key === owned ? 20 : 1 })) } });
  return { id, view, command, owned, target };
}
