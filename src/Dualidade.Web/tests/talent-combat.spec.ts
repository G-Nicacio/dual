import { test, expect, type Page } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

for (const arena of [false, true]) test(`talentos de combate: Golpe Pesado e nova tentativa chegam ao ataque, arena ${arena}`, async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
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
    const talent = (name: string, effects: [number, number | null][], uses: number | null = null) => ({ id: name, name, category: 'Fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture', version: 'test-1', verified: true, public: true, maxUses: uses, restRecharge: uses ? 1 : 0, effects: effects.map(([kind, value]) => ({ kind, value, description: 'Fixture' })) });
    const talentCatalog = [talent('pesado', [[55, 3], [56, .25]]), talent('tentativa', [[84, null]], 1)]; await command(15, { talentCatalog, reason: 'Fixture' });
    for (const t of talentCatalog) { await command(23, { talentPin: { id: t.id, version: t.version }, reason: 'Autorização de fixture' }); await command(14, { targetId: owned, sheetChange: { action: 9, talentId: t.id } }); }
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [{ id: 'greatsword', version: '1', name: 'Montante sintético', kind: 0, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 30, weapon: { family: 'long-blades', dice: [{ count: 1, sides: 6 }], allowedAttributes: [0], reachMetres: 2, hands: 2 } }] } } });
    await command(19, { assetChange: { action: 9, id: 'blade', modelId: 'greatsword', modelVersion: '1', characterId: owned, quantity: 1, position: 'mãos', reason: 'Fixture' } });
    const profiles = [owned, target].map((characterId, i) => ({ characterId, position: { x: i }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', anatomy: [],
      attacks: [{ id: 'hit', name: 'Golpe de montante', source: 'Fixture', version: '1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 8 }], knownToController: true, ...(i === 0 ? { weaponId: 'blade' } : {}) }] }));
    await command(20, { combatChange: { action: 0, name: 'Duelo sintético', reason: 'Fixture', profiles } });
    await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [owned, target].sort().map(key => ({ sides: 20, value: key === owned ? 20 : 1 })) } });
    if (arena) {
      await command(21, { arenaChange: { action: 0, reason: 'Fixture', definition: { id: 'talent-map', version: '1', name: 'Mapa sintético', source: 'Fixture', bounds: { minimum: { x: -5, y: -5, z: 0 }, maximum: { x: 20, y: 20, z: 8 } }, settings: { resolution: .5 }, entities: [] } } });
      await command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: 'talent-map', mapVersion: '1', encounterId: (await view()).encounters![0].id, profiles: [owned, target].map(characterId => ({ characterId, source: 'Fixture', body: { width: .5, depth: .5, height: 1.8 }, modes: [0], publicPosition: true })) } });
    }
    const page: Page = await player.newPage(); await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: arena ? 'Arena' : 'Combate', exact: true }).click();
    const heavy = page.getByLabel('Golpe Pesado (arma de duas mãos)'); const follow = page.getByLabel('Ataque adicional');
    const sent: Record<string, unknown>[] = []; page.on('request', r => { if (r.url().endsWith('/commands')) { const body = r.postDataJSON() as Record<string, Record<string, unknown>>; sent.push(body[arena ? 'arenaChange' : 'combatChange']); } });
    const strike = async (cost: string) => {
      if (arena) await page.getByRole('combobox', { name: 'Alvo localizado', exact: true }).selectOption(target);
      await page.getByRole('button', { name: arena ? 'Revisar movimento e ataque' : 'Revisar ataque', exact: true }).click(); await expect(page.getByRole('dialog')).toContainText(cost);
      await page.getByRole('button', { name: arena ? 'Confirmar arena' : 'Confirmar ação', exact: true }).click(); await expect.poll(async () => Boolean((await view()).encounters![0].private?.pending)).toBe(true);
    };
    const answer = async (natural: number) => command(20, { combatChange: { action: 3, actorId: target, defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: natural }, ...(natural > 10 ? [{ sides: 6, value: 3 }] : [])] } });
    await expect(follow).toHaveCount(0); await heavy.selectOption({ label: 'Golpe Pesado' }); await strike('principal'); expect(sent.at(-1)).toMatchObject({ heavy: 1 });
    await answer(2); expect((await view()).encounters![0].events.filter(e => e.kind === 'attack').map(e => e.hit)).toEqual([false]);

    await follow.selectOption({ label: 'Nova tentativa (ação bônus): Golpe de montante' }); await strike('bônus'); expect(sent.at(-1)).toMatchObject({ follow: 3 });
    await answer(19); const after = await view(); expect(after.encounters![0].events.filter(e => e.kind === 'attack').map(e => e.hit)).toEqual([false, true]);
    expect(after.encounters![0].turn).toMatchObject({ mainAvailable: false, bonusAvailable: false }); expect(after.characters.find(c => c.id === owned)!.sheet!.talents.find(t => t.definitionId === 'tentativa')!.remainingUses).toBe(0);
    await expect(follow).toHaveCount(0); await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});
