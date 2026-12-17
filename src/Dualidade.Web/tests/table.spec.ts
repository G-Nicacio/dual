import { test, expect, type Page } from '@playwright/test';
import process from 'node:process';
import { arenaFixture } from './arena-fixture';
import { post } from './helpers';
import type { ProjectionPacket } from '../src/projection-stream';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

async function intervention(page: Page, button: string, reason: string) {
  await page.getByRole('textbox', { name: 'Motivo da intervenção na mesa', exact: true }).fill(reason);
  await page.getByRole('button', { name: button, exact: true }).click();
  const dialog = page.getByRole('dialog', { name: 'Confirmar intervenção na mesa?' }); await expect(dialog).toBeVisible();
  await dialog.getByRole('button', { name: 'Confirmar intervenção', exact: true }).click(); await expect(dialog).toHaveCount(0);
}

test('M001/M002/M004/M006: mestre e dois jogadores iniciam, movem, reagem após reconexão, corrigem e descansam', async ({ browser }) => {
  test.setTimeout(60_000);
  const f = await arenaFixture(browser, false, false, false, undefined, false);
  try {
    await f.command(4, { targetId: f.owned, userId: f.userB.id }); await f.command(2, { targetId: f.other, userId: f.userB.id });
    const gm = await f.gm.newPage(); const a = await f.a.newPage(); let b = await f.b.newPage(); const packets: ProjectionPacket[] = [];
    function capture(page: Page) { page.on('websocket', ws => ws.on('framereceived', frame => {
      for (const text of String(frame.payload).split('\u001e').filter(Boolean)) { const message = JSON.parse(text) as { target?: string; arguments?: ProjectionPacket[] }; if (message.target === 'SessionProjection') packets.push(message.arguments![0]); }
    })); }
    capture(b);
    for (const p of [gm, a, b]) await p.goto(`/#campaign/${f.id}`);
    for (const p of [gm, a]) await p.getByRole('button', { name: 'Mesa', exact: true }).click();
    await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: iniciativa física aprovada');
    await gm.getByText('Dados físicos e primeiro Eco', { exact: true }).click();
    await gm.getByLabel('Rolagens físicas (JSON)', { exact: true }).fill(JSON.stringify([f.owned, f.other].sort().map(id => ({ sides: 20, value: id === f.owned ? 20 : 1 }))));
    await gm.getByRole('button', { name: 'Revisar iniciativa', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].activeCharacterId).toBe(f.owned);
    await expect(a.getByLabel('Recursos sob seu controle')).toContainText('Principal: disponível');
    const checkpoint = (await f.view()).revision!;
    await a.getByLabel('Destino X', { exact: true }).fill('2'); await a.getByLabel('Destino Y', { exact: true }).fill('5');
    const before = await f.view(); await a.getByRole('button', { name: 'Revisar trajeto', exact: true }).click(); await expect(a.getByRole('dialog', { name: 'Confirmar ação na arena?' })).toBeVisible(); await a.keyboard.press('Escape'); expect(await f.view()).toEqual(before);
    await a.getByRole('button', { name: 'Revisar trajeto', exact: true }).click(); await a.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.owned)!.position.x).toBe(2);
    await a.getByRole('combobox', { name: /^Ataque da arena/ }).selectOption('hit'); await a.getByRole('combobox', { name: /^Alvo localizado/ }).selectOption(f.other);
    await a.getByRole('button', { name: 'Revisar movimento e ataque', exact: true }).click(); await a.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect(b.getByRole('dialog', { name: 'Reação persistente' })).toBeVisible();
    const pending = (await f.view()).encounters![0].reaction!.id;
    await intervention(gm, 'Revisar pausa da mesa', 'Fixture: pausa durante a reação');
    await expect(b.getByRole('button', { name: 'Revisar reação', exact: true })).toBeDisabled();
    await b.close(); b = await f.b.newPage(); capture(b); await b.goto(`/#campaign/${f.id}`);
    await expect(b.getByRole('dialog', { name: 'Reação persistente' })).toBeVisible(); expect((await f.view()).encounters![0].reaction!.id).toBe(pending);
    await intervention(gm, 'Revisar retomada da mesa', 'Fixture: retomar a mesma janela');
    await b.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    const reaction = b.getByRole('dialog', { name: 'Confirmar ação de combate?' }); await expect(reaction).toBeVisible();
    const untouched = await f.view(); await b.keyboard.press('Escape'); expect(await f.view()).toEqual(untouched);
    await b.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await reaction.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].reaction).toBeNull();
    let view = await f.view(); const hit = view.encounters![0].events.filter(e => e.kind === 'attack'); expect(hit).toHaveLength(1);
    expect(view.characters.find(c => c.id === f.other)!.sheet!.currentHp).toBe(70 - (hit[0].effective ?? 0)); expect(view.encounters![0].turn!.mainAvailable).toBe(false);
    await a.getByRole('button', { name: 'Encerrar turno', exact: true }).click(); await a.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await b.getByRole('button', { name: 'Mesa', exact: true }).click(); await expect(b.getByRole('button', { name: 'Encerrar turno', exact: true })).toBeVisible();
    await b.getByRole('button', { name: 'Encerrar turno', exact: true }).click(); await b.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).timeline!.seconds).toBe(10);
    await intervention(gm, 'Revisar pausa da mesa', 'Fixture: corrigir trecho completo');
    await gm.getByText('Corrigir a partir de uma fronteira segura', { exact: true }).click(); await gm.getByRole('button', { name: 'Listar fronteiras de correção', exact: true }).click();
    await gm.getByRole('combobox', { name: /^Estado anterior à ação/ }).selectOption(String(checkpoint));
    await gm.getByRole('button', { name: 'Revisar correção da mesa', exact: true }).click();
    const correction = gm.getByRole('dialog', { name: 'Confirmar intervenção na mesa?' }); await expect(correction).toContainText('Ações dependentes incluídas');
    const preCorrection = await f.view(); await gm.keyboard.press('Escape'); expect(await f.view()).toEqual(preCorrection);
    await gm.getByRole('button', { name: 'Revisar correção da mesa', exact: true }).click(); await correction.getByRole('button', { name: 'Confirmar intervenção', exact: true }).click();
    await expect.poll(async () => (await f.view()).table!.corrections!.length).toBe(1);
    view = await f.view(); expect(view.timeline!.seconds).toBe(0); expect(view.characters.find(c => c.id === f.other)!.sheet!.currentHp).toBe(70);
    expect(view.arena!.tokens.find(t => t.characterId === f.owned)!.position).toEqual({ x: 1, y: 5, z: 0 }); expect(view.encounters![0].turn!.mainAvailable).toBe(true);
    expect((await f.view(f.a.request)).table!.corrections).toBeNull(); expect((await post(f.a.request, `${f.path}/table-preview`, { action: 22, commandId: crypto.randomUUID(), expectedRevision: 0, tableChange: { action: 2, reason: 'forjado', checkpointRevision: checkpoint } })).status()).toBe(403);
    await intervention(gm, 'Revisar retomada da mesa', 'Fixture: continuar após correção');
    await gm.getByText('Arbitragem e encerramento', { exact: true }).click(); await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: encerramento manual');
    await gm.getByRole('button', { name: 'Revisar encerramento', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].ended).toBe(true);
    await gm.getByRole('button', { name: 'Preparar descanso coletivo', exact: true }).click();
    const rest = gm.getByRole('region', { name: 'Tempo e descanso' }); await rest.getByLabel('Incluir Token A', { exact: true }).check(); await rest.getByLabel('Incluir Token B', { exact: true }).check();
    await rest.getByRole('button', { name: 'Copiar padrão aos selecionados', exact: true }).click(); await rest.getByLabel('Motivo / contexto do descanso').fill('Fixture: descanso da mesa');
    await rest.getByRole('button', { name: 'Prévia do descanso do grupo', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(a.getByRole('heading', { name: 'DESCANSO CONCLUÍDO!' })).toBeVisible(); await expect(b.getByRole('heading', { name: 'DESCANSO CONCLUÍDO!' })).toBeVisible();
    const ownA = await f.view(f.a.request); const ownB = await f.view(f.b.request); expect(ownA.timeline!.rests.at(-1)!.results).toHaveLength(1); expect(ownB.timeline!.rests.at(-1)!.results).toHaveLength(1);
    expect(JSON.stringify(ownA)).not.toMatch(/ARENA_PRIVATE|"seed"|"stock"|invalidatedCommands/);
    expect(packets.length).toBeGreaterThan(2); const streams = new Map<string, number>();
    for (const p of packets) { if (p.reset) { expect(p.sequence).toBe(0); streams.set(p.streamId, 0); } else { expect(p.sequence).toBe(streams.get(p.streamId)! + 1); streams.set(p.streamId, p.sequence); } }
    expect(streams.size).toBeGreaterThanOrEqual(2);
    await a.getByRole('button', { name: 'Fechar resultado', exact: true }).click(); await a.getByRole('button', { name: 'Mesa', exact: true }).click();
    await a.setViewportSize({ width: 390, height: 844 }); expect(await a.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await a.screenshot({ path: '../../.tools/phase07-table-mobile.png', fullPage: true });
  } finally { await f.close().catch(() => {}); }
});

test('M003: duas abas confirmam a mesma poção sem duplicar estoque, ação ou efeito', async ({ browser }) => {
  const f = await arenaFixture(browser);
  try {
    await f.command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [{ id: 'potion', version: 'fixture-1', name: 'Poção sintética', kind: 3, source: 'fixture', verified: true, visibility: 1, weightKg: .1 }] } } });
    await f.command(19, { assetChange: { action: 9, id: 'stock', characterId: f.owned, modelId: 'potion', modelVersion: 'fixture-1', quantity: 2, position: 'cinto', reason: 'Fixture' } });
    const pages = [await f.a.newPage(), await f.a.newPage()]; const bodies: Record<string, unknown>[] = []; let release!: () => void; const gate = new Promise<void>(resolve => { release = resolve; });
    for (const p of pages) {
      await p.goto(`/#campaign/${f.id}`); await p.getByRole('button', { name: 'Mesa', exact: true }).click();
      await p.getByText('Interagir com inventário', { exact: true }).click(); await p.getByRole('combobox', { name: /^Cópia/ }).selectOption('stock');
      await p.getByLabel('Consumir uma unidade (sem efeito de cura presumido)').check(); await p.getByRole('button', { name: 'Revisar interação', exact: true }).click();
      await p.route(`**${f.path}/commands`, async route => { bodies.push(route.request().postDataJSON() as Record<string, unknown>); if (bodies.length === 2) release(); await gate; await route.continue(); });
    }
    const responses = pages.map(p => p.waitForResponse(r => r.url().endsWith('/commands') && r.request().method() === 'POST'));
    await Promise.all(pages.map(p => p.getByRole('button', { name: 'Confirmar ação', exact: true }).click()));
    const replies = await Promise.all(responses); expect(replies.map(r => r.status()).sort()).toEqual([200, 409]);
    const after = await f.view(); expect(after.assets!.items.find(i => i.id === 'stock')!.quantity).toBe(1); expect(after.encounters![0].turn!.mainAvailable).toBe(false);
    expect(after.characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(70);
    const winner = replies.find(r => r.status() === 200)!.request().postDataJSON() as Record<string, unknown>; expect((await post(f.a.request, `${f.path}/commands`, winner)).status()).toBe(200);
    expect((await f.view()).assets!.items.find(i => i.id === 'stock')!.quantity).toBe(1);
  } finally { await f.close(); }
});

test('M005: mestre migra perfis com prévia concreta, preserva recursos e altera alianças e controle', async ({ browser }) => {
  const f = await arenaFixture(browser);
  try {
    const gm = await f.gm.newPage(); await gm.goto(`/#campaign/${f.id}`); await gm.getByRole('button', { name: 'Mesa', exact: true }).click();
    await intervention(gm, 'Revisar pausa da mesa', 'Fixture: migração excepcional');
    await gm.getByText('Migração excepcional de revisões', { exact: true }).click(); await gm.getByRole('button', { name: 'Carregar perfis e revisões vigentes', exact: true }).click();
    const editor = gm.getByRole('textbox', { name: 'Perfis da migração (JSON)', exact: true });
    const profiles = JSON.parse(await editor.inputValue()) as { attacks: { version: string }[] }[];
    profiles.forEach(p => { p.attacks[0].version = 'fixture-migration-2'; }); await editor.fill(JSON.stringify(profiles));
    const before = await f.view(); await gm.getByRole('button', { name: 'Revisar migração de revisões', exact: true }).click();
    const modal = gm.getByRole('dialog', { name: 'Confirmar intervenção na mesa?' }); await expect(modal).toContainText('fixture-migration-2'); expect(await f.view()).toEqual(before);
    await gm.keyboard.press('Escape'); expect(await f.view()).toEqual(before);
    await gm.getByRole('button', { name: 'Revisar migração de revisões', exact: true }).click(); await modal.getByRole('button', { name: 'Confirmar intervenção', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].profiles[0].attacks[0].version).toBe('fixture-migration-2');
    const after = await f.view(); expect(after.characters).toEqual(before.characters); expect(after.arena!.tokens).toEqual(before.arena!.tokens); expect(after.encounters![0].turn).toEqual(before.encounters![0].turn);
    await gm.getByText('Alianças e controladores do encontro', { exact: true }).click();
    await gm.getByRole('textbox', { name: 'Aliança de Token A', exact: true }).fill('grupo'); await gm.getByRole('textbox', { name: 'Aliança de Token B', exact: true }).fill('grupo');
    await gm.getByRole('button', { name: 'Revisar alianças', exact: true }).click(); await modal.getByRole('button', { name: 'Confirmar intervenção', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].profiles.every(p => p.team === 'grupo')).toBe(true);
    await gm.getByRole('combobox', { name: /^Ficha do encontro/ }).selectOption(f.owned); await gm.getByRole('combobox', { name: /^Controlador da mesa/ }).selectOption(f.userB.id);
    await gm.getByRole('combobox', { name: /^Alteração de controle/ }).selectOption('remove'); await gm.getByRole('button', { name: 'Revisar controlador', exact: true }).click();
    await modal.getByRole('button', { name: 'Confirmar intervenção', exact: true }).click();
    await expect.poll(async () => (await f.view(f.b.request)).characters.find(c => c.id === f.owned)!.canControl).toBe(false);
  } finally { await f.close(); }
});
