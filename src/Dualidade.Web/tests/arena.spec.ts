import { test, expect } from '@playwright/test';
import process from 'node:process';
import { post } from './helpers';
import { arenaFixture } from './arena-fixture';
import type { ArenaPreview } from '../src/arena';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test('arena: prévia, régua, região alcançável, confirmação por teclado, replay e revogação', async ({ browser }) => {
  const f = await arenaFixture(browser);
  try {
    const page = await f.a.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    await expect(page.getByRole('img', { name: 'Mapa tático autorizado' })).toBeVisible();
    await page.getByLabel('Destino X', { exact: true }).fill('3'); await page.getByLabel('Destino Y', { exact: true }).fill('5');
    await page.getByRole('button', { name: 'Mostrar região alcançável' }).click(); await expect(page.getByRole('status')).toHaveCount(0);
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: 'Revisar trajeto', exact: true }).click(); await expect(page.getByRole('dialog')).toContainText('Custo: 2.00 m');
    expect(JSON.stringify(await f.view())).toBe(before); await page.keyboard.press('Escape'); await expect(page.getByRole('dialog')).toHaveCount(0);
    await page.getByRole('button', { name: 'Revisar trajeto', exact: true }).click();
    let sent: Record<string, unknown> | undefined; page.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as Record<string, unknown>; });
    await page.getByRole('button', { name: 'Confirmar arena', exact: true }).focus(); await page.keyboard.press('Enter');
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBe(3);
    expect(sent).toBeDefined(); expect((await post(f.a.request, `${f.path}/commands`, sent)).status()).toBe(200);
    expect((await f.view()).encounters![0].turn!.movementRemaining).toBe(7);
    await page.getByRole('button', { name: 'Aproximar mapa' }).click(); await page.getByRole('button', { name: 'Centralizar mapa' }).click();
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.screenshot({ path: '../../.tools/phase06-arena-mobile.png', fullPage: true });
    await page.getByLabel('Destino X', { exact: true }).fill('4'); await page.getByRole('button', { name: 'Revisar trajeto', exact: true }).click();
    await expect(page.getByRole('dialog')).toBeVisible(); await f.command(4, { targetId: f.owned, userId: f.userA.id });
    await expect(page.getByRole('dialog')).toHaveCount(0); await expect(page.getByRole('group', { name: 'Planejar deslocamento' })).toHaveCount(0);
    expect((await post(f.a.request, `${f.path}/commands`, sent)).status()).toBe(403);
  } finally { await f.close(); }
});
test('arena: oportunidade na fronteira persiste na reconexão e retomada requer nova confirmação', async ({ browser }) => {
  const f = await arenaFixture(browser, true);
  try {
    const player = await f.a.newPage(); const gm = await f.gm.newPage();
    for (const p of [player, gm]) { await p.goto(`/#campaign/${f.id}`); await p.getByRole('button', { name: 'Arena', exact: true }).click(); }
    await player.getByLabel('Destino X', { exact: true }).fill('8'); await player.getByLabel('Destino Y', { exact: true }).fill('5');
    await player.getByRole('button', { name: 'Revisar trajeto', exact: true }).click(); await player.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect(gm.getByRole('group', { name: 'Reação pendente de Token B' })).toBeVisible();
    const paused = (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position;
    expect(paused.x).toBeLessThan(8); expect(paused.x).toBeGreaterThan(1);
    await player.reload(); await player.getByRole('button', { name: 'Arena', exact: true }).click();
    expect((await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position).toEqual(paused);
    await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: resposta sem reação');
    await gm.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await player.getByRole('button', { name: 'Revisar continuação', exact: true }).click();
    await expect(player.getByRole('dialog')).toBeVisible(); expect((await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position).toEqual(paused);
    await player.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBe(8);
    expect((await f.view()).arena!.trajectory).toBeNull(); expect((await f.view()).encounters![0].turn!.mainAvailable).toBe(true);
  } finally { await f.close(); }
});
test('arena: janela restaurada oferece somente a arma que cruzou o próprio alcance', async ({ browser }) => {
  const f = await arenaFixture(browser, true, false, true);
  try {
    await f.command(21, { arenaChange: { action: 4, actorId: f.owned, destination: { x: 2, y: 5, z: 0 }, reason: 'Fixture' } });
    const preview = await f.preview({ action: 5, destination: { x: 1, y: 5, z: 0 } });
    expect(preview.response.status()).toBe(200); const plan = await preview.response.json() as ArenaPreview;
    expect((await post(f.a.request, `${f.path}/commands`, { ...preview.payload, arenaChange: { ...preview.payload.arenaChange, planFingerprint: plan.plan!.fingerprint } })).status()).toBe(200);
    const before = await f.view(); expect(before.encounters![0].reaction, JSON.stringify({ tokens: before.arena!.tokens, trajectory: before.arena!.trajectory, events: before.encounters![0].events })).not.toBeNull();
    expect(before.encounters![0].reaction!.eligibleAttackIds).toEqual(['hit']);
    const gm = await f.gm.newPage(); await gm.goto(`/#campaign/${f.id}`); await gm.getByRole('button', { name: 'Arena', exact: true }).click();
    await gm.reload(); await gm.getByRole('button', { name: 'Arena', exact: true }).click();
    await expect(gm.getByRole('group', { name: 'Reação pendente de Token B' })).toBeVisible();
    const choices = gm.getByRole('combobox', { name: /^Ataque de oportunidade/ });
    await expect(choices.locator('option')).toHaveText(['Adaga sintética']);
    const invalid = await post(f.gm.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: before.revision, action: 20,
      targetId: f.other, combatChange: { action: 3, actorId: f.other, defense: 8, attackId: 'spear', reason: 'Fixture' } });
    expect(invalid.status()).toBe(400); expect(await f.view()).toEqual(before);
    await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: oportunidade com adaga');
    await gm.getByRole('combobox', { name: /^Defesa/ }).selectOption('8');
    await gm.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].reaction).toBeNull();
    expect((await f.view()).encounters![0].participants.find(p => p.characterId === f.other)!.reactionsRemaining).toBe(0);
    expect((await f.view()).arena!.trajectory!.needsConfirmation).toBe(true);
  } finally { await f.close(); }
});
test('arena: dois controladores recebem o mesmo plano e parede oculta não aparece em prévia, hub ou exportação', async ({ browser }) => {
  const f = await arenaFixture(browser, false, true);
  try {
    const page = await f.a.newPage(); const frames: string[] = []; page.on('websocket', ws => ws.on('framereceived', event => frames.push(String(event.payload))));
    await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    const change = { action: 5, destination: { x: 7, y: 5, z: 0 } };
    const a = await f.preview(change); const b = await f.preview(change, f.b.request); expect(a.response.status()).toBe(200); expect(b.response.status()).toBe(200);
    const first = await a.response.json() as ArenaPreview; const second = await b.response.json() as ArenaPreview; expect(first.plan).toEqual(second.plan);
    for (const content of [JSON.stringify(first), JSON.stringify(await f.view(f.a.request)), await (await f.a.request.get(`${f.path}/export`)).text(), frames.join('')]) expect(content).not.toMatch(/ARENA_HIDDEN|ARENA_PRIVATE|geometryRevision/);
    const saved = { ...a.payload, arenaChange: { ...a.payload.arenaChange, planFingerprint: first.plan!.fingerprint } };
    expect((await post(f.a.request, `${f.path}/commands`, saved)).status()).toBe(200);
    const after = await f.view(); expect(after.arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBeLessThan(3.5);
    expect(after.encounters![0].turn!.mainAvailable).toBe(true);
    expect((await f.preview({ action: 2, entity: {} })).response.status()).toBe(403);
    const view = await f.view(f.a.request);
    expect((await post(f.a.request, `${f.path}/commands`, { action: 20, commandId: crypto.randomUUID(), targetId: f.owned, expectedRevision: view.encounters![0].revision, combatChange: { action: 5, actorId: f.owned, destination: { x: 8, y: 5 } } })).status()).toBe(400);
    expect(JSON.stringify(await f.view(f.a.request))).not.toMatch(/ARENA_HIDDEN|ARENA_PRIVATE|geometryRevision/);
  } finally { await f.close(); }
});

test('arena: mestre cria e retira muralha pela interface e a navegação acompanha a instância', async ({ browser }) => {
  const f = await arenaFixture(browser);
  try {
    const initial = await f.preview({ action: 5, destination: { x: 7, y: 5, z: 0 } });
    const original = await initial.response.json() as ArenaPreview;
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    await page.getByLabel('Motivo da alteração na arena').fill('Fixture: criação e retirada de muralha');
    await page.getByText('Preparar ou editar arena (mestre)', { exact: true }).click();
    await page.getByLabel('Nome do elemento', { exact: true }).fill('Muralha teste');
    for (const [label, val] of [['Centro X', '5'], ['Centro Y', '5'], ['Base Z', '0'], ['Largura', '1'], ['Profundidade', '4'], ['Altura', '3']]) await page.getByLabel(label, { exact: true }).fill(val);
    await page.getByLabel('Conhecido por todos', { exact: true }).check();
    await page.getByRole('button', { name: 'Revisar elemento dinâmico', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Retirar Muralha teste', exact: true })).toBeEnabled();
    const changed = await f.preview({ action: 5, destination: { x: 7, y: 5, z: 0 } }); const rerouted = await changed.response.json() as ArenaPreview;
    expect(rerouted.plan!.cost).toBeGreaterThan(original.plan!.cost); expect(rerouted.plan!.fingerprint).not.toBe(original.plan!.fingerprint);
    await page.getByRole('button', { name: 'Retirar Muralha teste', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.entities.find(e => e.name === 'Muralha teste')?.active).toBe(false);
    await expect(page.getByRole('button', { name: 'Retirar Muralha teste', exact: true })).toBeDisabled();
    const removed = await f.preview({ action: 5, destination: { x: 7, y: 5, z: 0 } }); expect(removed.response.status()).toBe(200); const restored = await removed.response.json() as ArenaPreview;
    expect(restored.plan!.path).toEqual(original.plan!.path); expect(restored.plan!.cost).toBe(original.plan!.cost);
  } finally { await f.close(); }
});
