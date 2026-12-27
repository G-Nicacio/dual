import { test, expect } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test.describe.configure({ timeout: 90_000 });

// Catálogo sintético: nenhum nome ou número da campanha.
const catalog = {
  models: [
    { id: 'so', version: '1', name: 'Sistema sintético', kind: 0, source: 'fixture', rarities: [4], integration: 100, basePrice: 10, verified: true, architecture: 1, charge: 100, activation: { cost: 0, charge: 40, maintenance: 30, rounds: 2, cooldown: 2 }, properties: [{ kind: 17, value: 1, phase: 1 }] },
    { id: 'so-b', version: '1', name: 'Sistema simples sintético', kind: 0, source: 'fixture', rarities: [4], integration: 100, basePrice: 10, verified: true, architecture: 0, charge: 100, properties: [] },
    { id: 'arm', version: '1', name: 'Braço sintético', kind: 1, source: 'fixture', rarities: [2], integration: 20, basePrice: 10, verified: true, properties: [{ kind: 15, value: 0.5 }], occupies: ['braço'] },
    { id: 'arm-b', version: '1', name: 'Outro braço', kind: 1, source: 'fixture', rarities: [2], integration: 20, basePrice: 10, verified: true, properties: [], occupies: ['braço'] }
  ],
  defects: [{ id: 'leak', version: '1', name: 'Vazamento sintético', source: 'fixture', description: 'Gasta mais.', properties: [{ kind: 27, value: 0.25 }] }]
};

test('Cibernética: o mestre instala, o defeito fica oculto e o jogador ativa em combate', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    await login(gm.request); const actor = await login(player.request, 'a@dualidade.test'), name = `Cibernética teste ${crypto.randomUUID()}`;
    const id = ((await (await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name })).json()) as { id: string }).id, path = `/api/campaigns/${id}`;
    const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
    async function command(action: number, fields: Record<string, unknown> = {}) {
      const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
      expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
    }
    const invite = await command(9, { email: actor.email }); expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
    const hero = (await command(0, { name: 'Ciborgue' })).createdId, foe = (await command(0, { name: 'Alvo' })).createdId; await command(2, { targetId: hero, userId: actor.id });
    for (const targetId of [hero, foe]) {
      await command(14, { targetId, sheetChange: { action: 0 } }); await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100000 }, reason: 'Fixture' } });
      await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 1000, reason: 'Fixture' } }); await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } });
    }

    const page = await gm.newPage(); await page.goto('/'); await page.getByRole('button', { name }).click(); await page.getByRole('button', { name: 'Cibernética', exact: true }).click();
    const load = page.getByRole('form', { name: 'Importar catálogo cibernético' }); await load.getByLabel('Conteúdo').fill(JSON.stringify(catalog)); await load.getByLabel('Motivo').fill('Fixture'); await load.getByRole('button').click();
    await expect(page.getByText('4 modelos, 1 defeitos e 0 operações')).toBeAttached();
    const first = page.getByRole('form', { name: 'Instalar primeiro sistema' }); await first.getByRole('combobox', { name: 'Ficha' }).selectOption(hero); await first.getByLabel('Modelo').selectOption({ label: 'Sistema sintético, lendário (Aceleração)' }); await first.getByLabel('Motivo').fill('Cirurgia'); await first.getByRole('button').click();
    const body = page.getByRole('article', { name: 'Cibernética de Ciborgue' }); await expect(body.getByText('135 de 135')).toBeVisible(); await body.getByText('Cirurgia e ajustes de Ciborgue').click();
    const implant = body.getByRole('form', { name: 'Instalar implante em Ciborgue' }); await implant.getByLabel('Modelo').selectOption({ label: 'Braço sintético, raro (ocupa 20)' }); await implant.getByLabel('Motivo').fill('Cirurgia'); await implant.getByRole('button').click(); await expect(body.getByText('20 de 135')).toBeVisible();
    // O mesmo lugar do corpo não recebe duas peças, e a recusa chega em português.
    await implant.getByLabel('Modelo').selectOption({ label: 'Outro braço, raro (ocupa 20)' }); await implant.getByLabel('Motivo').fill('Cirurgia'); await implant.getByRole('button').click(); await expect(page.getByText('Já existe um implante nesse lugar do corpo.')).toBeVisible();
    const defect = body.getByRole('form', { name: 'Defeito em Sistema sintético' }); await defect.getByLabel('Motivo').fill('Peça usada'); await defect.getByRole('button').click(); await expect(body.getByText('Defeitos: Vazamento sintético (oculto)')).toBeVisible();

    const mine = await player.newPage(); await mine.goto('/'); await mine.getByRole('button', { name }).click(); await mine.getByRole('button', { name: 'Cibernética', exact: true }).click();
    const own = mine.getByRole('article', { name: 'Cibernética de Ciborgue' }); await expect(own.getByText('Braço sintético')).toBeVisible(); await expect(own.getByText(/Defeitos:/)).toHaveCount(0); await expect(own.getByText(/^Estado: intacto$/).first()).toBeVisible(); await expect(body.getByText(/Estado: intacto \(.* de .*\) · certificado/).first()).toBeVisible(); await expect(mine.getByRole('article', { name: 'Cibernética do mestre' })).toHaveCount(0);
    expect(JSON.stringify(await view(player.request))).not.toContain('Vazamento'); expect((await view(player.request)).cybernetics!.catalog ?? null).toBeNull();
    const attack = { id: 'hit', name: 'Golpe', source: 'fixture', version: '1', attribute: 0, dice: [{ count: 1, sides: 4 }] };
    await command(20, { combatChange: { action: 0, name: 'Luta', reason: 'Fixture', profiles: [hero, foe].map((characterId, x) => ({ characterId, position: { x, y: 0, z: 0 }, source: 'fixture', attacks: [attack], pendingAllocationApproval: 'P01 fixture', manualGeometryApproved: true, stanceNormalTurns: 1 })) } });
    await command(20, { combatChange: { action: 1, encounterId: (await view()).encounters![0].id, reason: 'Fixture', physicalRolls: [hero, foe].sort().map(c => ({ sides: 20, value: c === hero ? 20 : 1 })) } });
    await expect(own.getByText('Em combate, ative pelo painel de combate.')).toBeVisible(); await mine.getByRole('button', { name: 'Combate', exact: true }).click();
    const activate = mine.getByRole('form', { name: 'Ativar cibernética' }); await activate.getByRole('button', { name: 'Revisar ativação' }).click(); const sure = mine.getByRole('dialog'); await sure.getByRole('button', { name: /^Confirmar/ }).click();
    // 40 de custo, mais 25% do defeito que a tela não conta.
    await expect(mine.getByText('Carga 85 de 135')).toBeVisible(); await mine.getByRole('button', { name: 'Revisar encerramento de Sistema sintético' }).click(); await mine.getByRole('dialog').getByRole('button', { name: /^Confirmar/ }).click(); await expect(mine.getByText(/volta na rodada/)).toBeAttached();
    expect(await mine.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  } finally { await gm.close(); await player.close(); }
});
