import { test, expect, type Browser } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL sintético.');
async function fixture(browser: Browser) {
  const gm = await browser.newContext(); const player = await browser.newContext(); const outsider = await browser.newContext();
  await login(gm.request); const actor = await login(player.request, 'a@dualidade.test'); await login(outsider.request, 'b@dualidade.test');
  const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Patrimônio teste ${crypto.randomUUID()}` });
  expect(created.status()).toBe(200); const id = ((await created.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  const invite = await command(9, { email: actor.email });
  expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  const character = (await command(0, { name: 'Inventário A' })).createdId; await command(2, { targetId: character, userId: actor.id });
  const secret = (await command(0, { name: 'ASSET_HIDDEN_CHARACTER' })).createdId;
  await command(14, { targetId: character, sheetChange: { action: 0 } });
  const model = (id: string, kind: number, visibility = 1) => ({ id, version: 'test-1', name: id, source: visibility === 0 ? 'ASSET_HIDDEN_SOURCE' : 'Fixture sintética', kind, visibility, verified: true, maximumIntegrity: 100, weightKg: 2 });
  await command(19, { assetChange: { action: 0, catalog: { items: [model('Consumível de teste', 3), model('Arma de teste', 0), model('ASSET_HIDDEN_MODEL', 0, 0)], properties: [
    { key: 'strength', version: 'test-1', name: 'Força de teste', type: 0, unit: 'pontos', appliesTo: [0], onErase: 0, source: 'fixture', visibility: 1 }] }, reason: 'Fixture de catálogo' } });
  for (const [copy, modelId, target] of [['consumable', 'Consumível de teste', character], ['weapon-one', 'Arma de teste', character], ['weapon-two', 'Arma de teste', character], ['ASSET_HIDDEN_COPY', 'ASSET_HIDDEN_MODEL', secret]]) {
    await command(19, { assetChange: { action: 9, id: copy, modelId, modelVersion: 'test-1', characterId: target, quantity: 2, reason: 'Fixture de cópia' } });
  }
  await command(19, { assetChange: { action: 15, property: { id: 'strength', entityId: character, entityKind: 0, definitionKey: 'strength', definitionVersion: 'test-1', binding: 1, visibility: 1 }, reason: 'Fixture de fonte única' } });
  return { gm, player, outsider, actor, id, path, character, secret, command, view, close: async () => { await Promise.allSettled([gm.close(), player.close(), outsider.close()]); } };
}
test('P001 e segurança: consumo confirmado, replay, cópias independentes e revogação durante prévia', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.player.newPage(); const frames: string[] = []; page.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    const card = page.getByRole('article', { name: 'Item Consumível de teste', exact: true }); await expect(card).toContainText('2 unidades');
    let sent: Record<string, unknown> | undefined; page.on('request', r => { if (r.url().endsWith('/commands') && r.method() === 'POST') sent = r.postDataJSON() as Record<string, unknown>; });
    const before = JSON.stringify(await f.view()); await card.getByRole('button', { name: 'Prévia: consumir uma unidade' }).click();
    await expect(page.getByRole('dialog')).toContainText('2 → 1 unidades'); expect(JSON.stringify(await f.view())).toBe(before);
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await card.getByRole('button', { name: 'Prévia: consumir uma unidade' }).click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    await expect(card).toContainText('1 unidades'); expect(sent).toBeDefined(); expect((await post(f.player.request, `${f.path}/commands`, sent)).status()).toBe(200);
    expect((await f.view()).assets!.items.find(i => i.id === 'consumable')!.quantity).toBe(1);
    await f.command(19, { assetChange: { action: 11, id: 'weapon-one', amount: 100, reason: 'Destruição sintética' } });
    const own = await f.view(f.player.request); expect(own.assets!.items.find(i => i.id === 'weapon-one')!.integrityBand).toBe('destruído'); expect(own.assets!.items.find(i => i.id === 'weapon-two')!.integrityBand).toBe('intacto');
    expect(JSON.stringify(own)).not.toMatch(/ASSET_HIDDEN|ASSET_HIDDEN_SOURCE|"exactIntegrity":100/); expect(frames.join('')).not.toContain('ASSET_HIDDEN');
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toContain('ASSET_HIDDEN');
    await card.getByRole('button', { name: 'Prévia: consumir uma unidade' }).click(); await expect(page.getByRole('dialog')).toBeVisible();
    await f.command(4, { targetId: f.character, userId: f.actor.id }); await expect(page.getByRole('dialog')).toHaveCount(0); await expect(card).toHaveCount(0);
    await page.reload(); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await expect(page.getByRole('article', { name: 'Item Consumível de teste' })).toHaveCount(0);
    expect((await post(f.player.request, `${f.path}/commands`, sent)).status()).toBe(404);
  } finally { await f.close(); }
});
test('P002/P005: propriedade por referência, confirmação por teclado, restauração e UI móvel', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    await page.getByRole('button', { name: 'Propriedades', exact: true }).click(); await page.getByText('Apagar ou escrever propriedade', { exact: true }).click();
    const form = page.locator('form').filter({ has: page.getByRole('button', { name: 'Prévia da alteração de propriedade', exact: true }) });
    await form.getByRole('combobox', { name: 'Propriedade', exact: true }).selectOption('strength'); await form.getByRole('combobox', { name: 'Operação de propriedade' }).selectOption('0'); await form.getByLabel('Fonte / justificativa').fill('Fixture de apagamento');
    const before = JSON.stringify(await f.view()); await form.getByRole('button', { name: 'Prévia da alteração de propriedade' }).click();
    await expect(page.getByRole('dialog')).toContainText('INDISPONÍVEL'); expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).focus(); await page.keyboard.press('Enter');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    const erased = (await f.view(f.player.request)).characters.find(c => c.id === f.character)!.sheet!; expect(erased.attributes[0].effective).toBe(0);
    await page.getByRole('button', { name: 'Prévia: restaurar strength', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.character)!.sheet!.attributes[0].effective).toBe(10);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.screenshot({ path: '../../.tools/phase04-properties-mobile.png', fullPage: true });
  } finally { await f.close(); }
});
test('catálogo: jogador não importa, não escreve propriedades nem consulta patrimônio externo', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const before = JSON.stringify(await f.view()); const revision = (await f.view(f.player.request)).characters.find(c => c.id === f.character)!.revision;
    for (const change of [{ action: 0, catalog: { items: [] } }, { action: 16, id: 'strength', value: { number: 999 } }, { action: 11, id: 'weapon-two', amount: 100 },
      { action: 13, id: 'consumable', characterId: f.secret }, { action: 10, id: 'weapon-two', position: 'mão', value: { number: 999 } }]) {
      const r = await post(f.player.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 19, targetId: f.character, assetChange: { ...change, reason: 'Forjado' } }); expect(r.status()).toBe(403);
    }
    const secret = await post(f.player.request, `${f.path}/asset-preview`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 19, targetId: f.secret, assetChange: { action: 13, id: 'ASSET_HIDDEN_COPY', reason: 'Forjado' } }); expect(secret.status()).toBe(404);
    const outsider = await f.outsider.request.get(f.path); expect(outsider.status()).toBe(404);
    const forged = await post(f.player.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 19, targetId: f.character, assetChange: { action: 13, id: 'consumable', result: 'forjado', reason: 'Forjado' } }); expect(forged.status()).toBe(400);
    expect(JSON.stringify(await f.view())).toBe(before);
  } finally { await f.close(); }
});
test('P006/P008: consequência confirmada usa valor fixado e Retomada retira o acesso pelo hub', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.command(14, { targetId: f.character, sheetChange: { action: 2, secrets: { energyStock: 10000 }, reason: 'Fixture energética' } });
    await f.command(14, { targetId: f.character, sheetChange: { action: 12, currentHp: 23, currentEnergy: 100, reason: 'Fixture parcial' } });
    await f.command(18, { targetId: f.character, resourceChange: { action: 0, reason: 'Fixture de recursos' } });
    await f.command(19, { assetChange: { action: 1, soul: { id: 'ordinary', name: 'Alma sintética', characterId: f.character }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 1, soul: { id: 'exception', name: 'ASSET_HIDDEN_SOUL', characterId: f.secret, frederickException: true }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 2, technique: { id: 'technique', name: 'Técnica sintética transferível', concept: 'Fixture', description: 'Fixture', limitations: 'Fixture', formerlyOwnedByFrederick: true, visibility: 1 }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 3, techniqueId: 'technique', soulId: 'ordinary', reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 0, catalog: { manifestations: [{ id: 'manual', version: 'test-1', name: 'Manifestação sintética manual', publicDescription: 'Fixture', mechanics: 'Dano fixado em cinco', category: 8,
      origin: { entityKind: 0, techniqueId: 'technique' }, access: { requirements: [], eligible: true, known: true }, activation: { kind: 0 }, targeting: {}, duration: {}, effects: [{ order: 0, operation: 1, onResult: 'manual', description: 'Dano de teste', amount: 5 }], source: 'fixture', verified: true, visibility: 1 }] }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 18, id: 'scope', reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 20, id: 'manual-instance', definitionId: 'manual', scopeId: 'scope', characterId: f.character, reason: 'Fixture' } });
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}`); await player.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await player.getByRole('button', { name: 'Técnicas e Relíquias', exact: true }).click();
    await expect(player.getByRole('heading', { name: 'Técnica sintética transferível', exact: true })).toBeVisible();
    const gm = await f.gm.newPage(); await gm.goto(`/#campaign/${f.id}`); await gm.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await gm.getByRole('button', { name: 'Manifestações', exact: true }).click();
    await gm.getByText('Aplicar próxima consequência de manual · etapa 0', { exact: true }).click();
    const form = gm.locator('form').filter({ has: gm.getByRole('button', { name: 'Prévia da consequência da etapa 0' }) });
    await form.getByLabel('Fonte / justificativa').fill('Confirmação sintética da consequência'); await form.getByRole('button', { name: 'Prévia da consequência da etapa 0' }).click();
    await expect(gm.getByRole('dialog')).toContainText('HP 23 → 18'); expect((await f.view()).characters.find(c => c.id === f.character)!.sheet!.currentHp).toBe(23);
    await gm.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.character)!.sheet!.currentHp).toBe(18);
    await f.command(19, { assetChange: { action: 8, techniqueId: 'technique', soulId: 'exception', reason: 'Retomada sintética autorizada' } });
    await expect(player.getByRole('heading', { name: 'Técnica sintética transferível', exact: true })).toHaveCount(0);
    const state = await f.view(); expect(state.assets!.private!.ownership!.find(o => o.techniqueId === 'technique')!.soulId).toBe('exception'); expect(state.assets!.instances.find(i => i.id === 'manual-instance')!.status).toBe(1);
    expect(JSON.stringify(await f.view(f.player.request))).not.toContain('ASSET_HIDDEN');
  } finally { await f.close(); }
});
