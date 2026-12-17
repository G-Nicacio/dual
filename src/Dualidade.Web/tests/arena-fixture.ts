import { expect, type Browser, type APIRequestContext } from '@playwright/test';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

export async function arenaFixture(browser: Browser, reaction = false, hiddenWall = false, differentReaches = false, movement?: 'partial' | 'dragging', start = true) {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  await login(gm.request); const userA = await login(a.request, 'a@dualidade.test'); const userB = await login(b.request, 'b@dualidade.test');
  const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Arena ${crypto.randomUUID()}` });
  expect(create.status()).toBe(200); const id = ((await create.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  for (const [request, user] of [[a.request, userA], [b.request, userB]] as const) {
    const invite = await command(9, { email: user.email });
    expect((await post(request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  }
  const owned = (await command(0, { name: 'Token A', campaignVisible: true })).createdId;
  const other = (await command(0, { name: 'Token B', campaignVisible: true })).createdId;
  for (const targetId of [owned, other]) {
    await command(14, { targetId, sheetChange: { action: 0 } });
    await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100000 }, reason: 'Fixture' } });
    await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 1000, reason: 'Fixture' } });
    await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } });
  }
  await command(2, { targetId: owned, userId: userA.id }); await command(2, { targetId: owned, userId: userB.id });
  await command(20, { combatChange: { action: 0, name: 'Arena sintética', reason: 'Fixture', profiles: [owned, other].map((characterId, i) => ({ characterId, position: { x: i === 0 || movement === 'dragging' ? 1 : reaction ? 4 : 10, y: i === 1 && movement === 'dragging' ? 6 : 5, z: 0 }, ...(movement === 'partial' ? { team: 'allies' } : {}), source: 'ARENA_PRIVATE_PROFILE', pendingAllocationApproval: 'P01 fixture', manualGeometryApproved: true,
    attacks: (differentReaches && i === 1 ? [{ id: 'hit', name: 'Adaga sintética', reachMetres: 2 }, { id: 'spear', name: 'Lança sintética', reachMetres: 4 }] : [{ id: 'hit', name: 'Golpe sintético', reachMetres: 2 }])
      .map(attack => ({ ...attack, source: 'fixture', version: 'test-1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 1 }], knownToController: true })) })) } });
  const encounter = (await view()).encounters![0];
  const definition = { id: 'test-map', version: 'test-1', name: 'Mapa de teste', source: 'ARENA_PRIVATE_SOURCE', bounds: { minimum: { x: 0, y: 0, z: 0 }, maximum: { x: 12, y: 12, z: 8 } }, settings: { resolution: .5, tolerance: .00001, maximumNodes: 100000 }, entities: hiddenWall ? [
    { id: 'ARENA_HIDDEN_WALL', name: 'ARENA_HIDDEN_NAME', source: 'ARENA_PRIVATE_SOURCE', position: { x: 4, y: 5, z: 0 }, body: { width: 1, depth: 6, height: 3 }, public: false }
  ] : [] };
  await command(21, { arenaChange: { action: 0, reason: 'Fixture', definition } });
  await command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: definition.id, mapVersion: definition.version, encounterId: encounter.id,
    profiles: [owned, other].map(characterId => ({ characterId, body: { width: movement === 'dragging' && characterId === other ? 1.5 : .5, depth: movement === 'dragging' && characterId === other ? 1.5 : .5, height: 1 }, modes: [0, 1], source: 'ARENA_PRIVATE_PROFILE', publicPosition: true, publicThreatRange: 2 })) } });
  if (start) await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [owned, other].sort().map(characterId => ({ sides: 20, value: characterId === owned ? 20 : 1 })) } });
  async function preview(change: Record<string, unknown>, request: APIRequestContext = a.request) {
    const v = await view(request); const payload = { commandId: crypto.randomUUID(), expectedRevision: request === gm.request ? v.revision : v.arena!.revision, action: 21, targetId: owned, arenaChange: { actorId: owned, ...change } };
    return { response: await post(request, `${path}/arena-preview`, payload), payload };
  }
  return { gm, a, b, id, path, owned, other, userA, userB, view, command, preview,
    close: async () => { await Promise.all([gm.close(), a.close(), b.close()]); } };
}
