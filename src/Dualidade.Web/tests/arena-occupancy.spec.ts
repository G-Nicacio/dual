import { test, expect } from '@playwright/test';
import process from 'node:process';
import { arenaFixture } from './arena-fixture';
import type { ArenaPreview } from '../src/arena';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test('arena: parcial mostra a última parada legal antes do aliado e confirma posição e custo iguais', async ({ browser }) => {
  const f = await arenaFixture(browser, false, false, false, 'partial');
  try {
    const page = await f.a.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    await page.getByLabel('Destino X', { exact: true }).fill('11'); await page.getByLabel('Destino Y', { exact: true }).fill('5');
    const before = await f.view();
    await page.getByRole('button', { name: 'Revisar aproximação parcial', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Custo: 8.50 m');
    await expect(page.getByRole('dialog').getByRole('listitem').last()).toHaveText('(9.50, 5.00, 0.00)');
    expect(await f.view()).toEqual(before);
    await page.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBe(9.5);
    const after = await f.view(); expect(after.encounters![0].turn!.movementRemaining).toBe(.5);
    expect(after.encounters![0].turn!.mainAvailable).toBe(true); expect(after.arena!.trajectory).toBeNull();
    expect(after.arena!.tokens.find(t => t.characterId === f.other)!.position).toEqual({ x: 10, y: 5, z: 0 });
  } finally { await f.close(); }
});

test('arena: arrasto usa o desvio do corpo maior e confirma os dois destinos e o custo previsto', async ({ browser }) => {
  const f = await arenaFixture(browser, false, false, false, 'dragging');
  try {
    await f.command(21, { arenaChange: { action: 2, reason: 'Fixture', entity: { id: 'body-wall', name: 'Parede sintética', source: 'fixture', public: true,
      position: { x: 3, y: 6, z: 0 }, body: { width: 1, depth: 1, height: 3 } } } });
    await f.command(20, { combatChange: { action: 12, targetId: f.other, reason: 'Fixture', condition: { id: 'hold', definitionId: 'grappled', source: 'fixture', sourceCharacter: f.owned, remaining: 10, knownToController: true } } });
    await f.command(20, { combatChange: { action: 7, actorId: f.owned, reason: 'Fixture' } });
    const before = await f.view(); const preview = await f.preview({ action: 5, destination: { x: 5, y: 5, z: 0 } });
    expect(preview.response.status()).toBe(200); const planned = await preview.response.json() as ArenaPreview;
    expect(planned.plan!.canComplete).toBe(true); expect(planned.plan!.path.some(p => p.y < 4)).toBe(true); expect(await f.view()).toEqual(before);
    const page = await f.a.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    await page.getByLabel('Destino X', { exact: true }).fill('5'); await page.getByLabel('Destino Y', { exact: true }).fill('5');
    await page.getByRole('button', { name: 'Revisar trajeto', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText(`Custo: ${planned.plan!.cost.toFixed(2)} m`);
    await page.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBe(5);
    const after = await f.view(); expect(after.arena!.tokens.find(t => t.characterId === f.owned)!.position).toEqual(planned.plan!.path.at(-1));
    expect(after.arena!.tokens.find(t => t.characterId === f.other)!.position).toEqual({ x: 5, y: 6, z: 0 });
    expect(after.encounters![0].turn!.movementRemaining).toBeCloseTo(18 - planned.plan!.cost, 8);
    expect(after.arena!.trajectory).toBeNull(); expect(after.encounters![0].reaction).toBeNull();
  } finally { await f.close(); }
});
