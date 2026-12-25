import { test, expect } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
test('proteção: jogador escolhe o membro fora da aba de combate; o atacante não vê a escolha', async ({ browser }) => {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  try {
    await login(gm.request); const users = [await login(a.request, 'a@dualidade.test'), await login(b.request, 'b@dualidade.test')];
    const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Proteção ${crypto.randomUUID()}` });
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
      const targetId = (await command(0, { name: i ? 'Defensora' : 'Atacante', campaignVisible: true })).createdId; ids.push(targetId);
      await command(2, { targetId, userId: users[i].id });
      await command(14, { targetId, sheetChange: { action: 0 } });
      await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100_000 }, reason: 'Fixture' } });
      await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 1000, reason: 'Fixture' } });
      await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } });
    }
    await command(20, { combatChange: { action: 0, name: 'Duelo', reason: 'Fixture', profiles: ids.map((characterId, i) => ({ characterId, position: { x: i, y: 0, z: 0 }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', stanceNormalTurns: 1,
      attacks: [{ id: 'golpe', name: 'Golpe', source: 'Fixture', version: '1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 60 }], anatomyCompatible: true, knownToController: true }],
      anatomy: i ? [{ id: 'head', name: 'Cabeça' }, { id: 'torso', name: 'Tronco' }, { id: 'left-arm', name: 'Braço esquerdo' }, { id: 'right-leg', name: 'Perna direita' }] : [] })) } });
    await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [...ids].sort().map(id => ({ sides: 20, value: id === ids[0] ? 20 : 1 })) } });
    await command(20, { combatChange: { action: 2, actorId: ids[0], targetId: ids[1], attackId: 'golpe', regionId: 'head', reason: 'Fixture' } });
    await command(20, { combatChange: { action: 3, actorId: ids[1], defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 19 }] } });
    expect((await view(a.request)).encounters![0].anatomyProtection ?? null).toBeNull();
    const page = await b.newPage(); await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Fichas', exact: true }).click();
    const popup = page.getByRole('dialog', { name: 'Escolha de proteção persistente' });
    await expect(popup.getByText('Cabeça', { exact: true })).toBeVisible();
    await expect(popup.getByRole('button', { name: /Tronco/ })).toHaveCount(0); // tronco nunca é escudo
    await expect(popup.getByRole('button', { name: 'Proteger com Braço esquerdo' })).toBeVisible();
    await popup.getByRole('button', { name: 'Proteger com Perna direita' }).click();
    await page.getByRole('dialog', { name: 'Confirmar ação de combate?' }).getByRole('button', { name: 'Confirmar ação' }).click();
    await expect(popup).toHaveCount(0);
    const regions = (await view()).encounters![0].participants.find(p => p.characterId === ids[1])!.anatomy!;
    const hurt = regions.filter(r => r.severity > 0).map(r => r.id);
    expect(hurt).toHaveLength(1); expect(['head', 'right-leg']).toContain(hurt[0]);
  } finally { await gm.close(); await a.close(); await b.close(); }
});
