import { test, expect } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
test('lâminas longas: o atacante vê o dano e só então decide rerrolar; o alvo não vê a escolha e o mestre pode desfazer', async ({ browser }) => {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  try {
    await login(gm.request); const users = [await login(a.request, 'a@dualidade.test'), await login(b.request, 'b@dualidade.test')];
    const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Lâmina ${crypto.randomUUID()}` });
    const id = ((await created.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
    const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
    async function command(action: number, fields: Record<string, unknown> = {}) {
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
      expect(result.status(), await result.text()).toBe(200); return result.json() as Promise<{ createdId: string; inviteCode: string }>;
    }
    const ids: string[] = [];
    for (const [i, context] of [a, b].entries()) {
      const invite = await command(9, { email: users[i].email });
      expect((await post(context.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
      const targetId = (await command(0, { name: i ? 'Alvo' : 'Espadachim', campaignVisible: true })).createdId; ids.push(targetId);
      await command(2, { targetId, userId: users[i].id });
      await command(14, { targetId, sheetChange: { action: 0 } });
      await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100_000 }, reason: 'Fixture' } });
      await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 1000, reason: 'Fixture' } });
      await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } });
    }
    await command(14, { targetId: ids[0], sheetChange: { action: 8, masteryId: 'long-blades', rank: 4, reason: 'Fixture' } });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [{ id: 'sword', version: '1', name: 'Espada sintética', kind: 0, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 100, weapon: { family: 'long-blades', dice: [{ count: 1, sides: 6 }], allowedAttributes: [0], reachMetres: 2, hands: 1 } }] } } });
    await command(19, { assetChange: { action: 9, id: 'blade', modelId: 'sword', modelVersion: '1', characterId: ids[0], quantity: 1, position: 'mão', reason: 'Fixture' } });
    await command(20, { combatChange: { action: 0, name: 'Duelo', reason: 'Fixture', profiles: ids.map((characterId, i) => ({ characterId, position: { x: i, y: 0, z: 0 }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', anatomy: [],
      attacks: [{ id: 'golpe', name: 'Golpe', source: 'Fixture', version: '1', attribute: 0, dice: [], ...(i ? { fixedDamage: [{ type: 0, amount: 1 }] } : { weaponId: 'blade' }), knownToController: true }] })) } });
    await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [...ids].sort().map(key => ({ sides: 20, value: key === ids[0] ? 20 : 1 })) } });
    await command(20, { combatChange: { action: 2, actorId: ids[0], targetId: ids[1], attackId: 'golpe', reason: 'Fixture' } });
    const answer = async () => {
      await command(20, { combatChange: { action: 3, actorId: ids[1], defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 19 }, ...[2, 1, 2, 1].map(value => ({ sides: 6, value }))] } });
    };
    const health = async () => (await view()).characters.find(c => c.id === ids[1])!.sheet!.currentHp;
    await answer();
    expect((await view(a.request)).encounters![0].damageReroll).toMatchObject({ actorId: ids[0], total: 6, remaining: 2 });
    expect((await view(b.request)).encounters![0].damageReroll ?? null).toBeNull(); expect(await health()).toBe(70);

    const master = await gm.newPage(); await master.goto(`/#campaign/${id}`); await master.getByRole('button', { name: 'Combate', exact: true }).click();
    await master.getByLabel('Motivo da ação').fill('Alvo errado'); await master.getByRole('button', { name: 'Voltar ao passo anterior' }).click();
    await master.getByRole('dialog', { name: 'Confirmar ação de combate?' }).getByRole('button', { name: 'Confirmar ação' }).click();
    await expect.poll(async () => (await view(a.request)).encounters![0].damageReroll ?? null).toBeNull(); expect(await health()).toBe(70);

    // Voltar só desfaz a espera: o golpe declarado continua, e o alvo responde de novo.
    await answer();
    const page = await a.newPage(); await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: 'Fichas', exact: true }).click();
    const popup = page.getByRole('dialog', { name: 'Escolha do dano persistente' });
    await expect(popup.getByText('2 + 1 + 2 + 1 = 6')).toBeVisible(); await expect(popup.getByRole('button', { name: 'Ficar com 6' })).toBeVisible();
    await expect(popup.getByRole('button', { name: 'Voltar ao passo anterior' })).toHaveCount(0);
    await popup.getByRole('button', { name: 'Rerrolar o dano' }).click();
    await page.getByRole('dialog', { name: 'Confirmar ação de combate?' }).getByRole('button', { name: 'Confirmar ação' }).click();
    await expect(popup).toHaveCount(0); expect((await view(a.request)).encounters![0].damageReroll ?? null).toBeNull();
    // A rerrolagem é sorteada, então a conta usa os dados que saíram. Com FOR 10, total abaixo de 10 dá menos de 1 de dano e não tira PV.
    const last = (await view()).encounters![0].private!.events.at(-1) as { rolls: { value: number }[]; damage: { gross: number; final: number } };
    const sum = (from: number) => last.rolls.slice(from, from + 4).reduce((total, roll) => total + roll.value, 0);
    expect(last.rolls).toHaveLength(9); expect(sum(1)).toBe(6); const best = Math.max(sum(1), sum(5));
    expect(last.damage.gross).toBeCloseTo(best / 10, 6); expect(last.damage.final).toBe(Math.floor(best / 10)); expect(await health()).toBe(70 - last.damage.final);
  } finally { await gm.close(); await a.close(); await b.close(); }
});
