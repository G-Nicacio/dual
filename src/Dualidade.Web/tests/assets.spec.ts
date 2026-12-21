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
    await command(19, { assetChange: { action: 9, id: copy, modelId, modelVersion: 'test-1', characterId: target, quantity: copy === 'consumable' ? 2 : 1, reason: 'Fixture de cópia' } });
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
test('regressão: só consumíveis e munição empilham no formulário e no servidor', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    await page.getByText('Criar cópia de modelo aprovado', { exact: true }).click();
    const form = page.locator('form').filter({ has: page.getByRole('button', { name: 'Prévia da nova cópia' }) });
    const units = form.getByRole('spinbutton', { name: 'Unidades', exact: true });
    await units.fill('2'); await form.getByRole('combobox', { name: 'Modelo e revisão', exact: true }).selectOption({ label: 'Arma de teste · test-1' });
    await expect(units).toHaveValue('1'); await expect(units).toHaveAttribute('readonly', ''); await expect(units).toHaveAttribute('max', '1');
    const before = JSON.stringify(await f.view());
    const bad = await post(f.gm.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 19,
      assetChange: { action: 9, modelId: 'Arma de teste', modelVersion: 'test-1', characterId: f.character, quantity: 2, reason: 'Tentativa sintética de pilha' } });
    expect(bad.status()).toBe(400); expect(await bad.json()).toEqual({ error: 'equipment_requires_individual_copy' }); expect(JSON.stringify(await f.view())).toBe(before);
    await form.getByRole('combobox', { name: 'Personagem', exact: true }).selectOption(f.character);
    await form.getByLabel('Nome desta cópia').fill('Peça individual criada pela tela'); await form.getByLabel('Fonte / justificativa').fill('Fixture individual');
    await form.getByRole('button', { name: 'Prévia da nova cópia' }).click(); await expect(page.getByRole('dialog')).toContainText('0 → 1 unidades');
    await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    const card = page.getByRole('article', { name: 'Item Peça individual criada pela tela', exact: true }); await expect(card).toContainText('1 unidades');
    await form.getByRole('combobox', { name: 'Modelo e revisão', exact: true }).selectOption({ label: 'Consumível de teste · test-1' });
    await expect(units).not.toHaveAttribute('readonly', ''); await units.fill('3');
    await form.getByLabel('Nome desta cópia').fill('Pilha de consumíveis criada pela tela'); await form.getByLabel('Fonte / justificativa').fill('Fixture de pilha permitida');
    await form.getByRole('button', { name: 'Prévia da nova cópia' }).click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    await expect(page.getByRole('article', { name: 'Item Pilha de consumíveis criada pela tela', exact: true })).toContainText('3 unidades');
  } finally { await f.close(); }
});
test('regressão: escrita30→80, desgaste40, movimento e carga concordam antes e depois da expiração', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.command(19, { assetChange: { action: 0, catalog: { properties: [{ key: 'integrity', version: 'test-1', name: 'Integridade de teste', type: 0, unit: 'pontos', appliesTo: [1], onErase: 0, source: 'fixture' }] }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 11, id: 'weapon-one', amount: 70, reason: 'Base sintética30' } });
    await f.command(19, { assetChange: { action: 15, property: { id: 'written-integrity', entityId: 'weapon-one', entityKind: 1, definitionKey: 'integrity', definitionVersion: 'test-1', binding: 8 }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 16, id: 'written-integrity', propertyAction: 1, value: { number: 80 }, expiresAt: 10, reason: 'Escrita sintética80' } });
    await f.command(19, { assetChange: { action: 11, id: 'weapon-one', amount: 40, reason: 'Desgaste sintético40' } });
    const gmPage = await f.gm.newPage(); await gmPage.goto(`/#campaign/${f.id}`); await gmPage.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    const gmCard = gmPage.getByRole('article', { name: 'Item Arma de teste', exact: true }).filter({ hasText: 'Integridade vigente: 40. Base: 0.' }); await expect(gmCard).toBeVisible();
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}`); await player.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    const card = player.getByRole('article', { name: 'Item Arma de teste', exact: true }).filter({ hasText: 'danificado' }); await expect(card).toBeVisible();
    await expect(card.getByRole('button', { name: 'Prévia da movimentação' })).toBeEnabled();
    const current = await f.view(); const weightBefore = current.assets!.loads.find(l => l.characterId === f.character)!.weightKg!;
    const ownItem = (await f.view(f.player.request)).assets!.items.find(i => i.id === 'weapon-one')!; expect(ownItem.exactIntegrity).toBeNull(); expect(ownItem.baseIntegrity).toBeNull(); expect(ownItem.destroyed).toBe(false);
    await card.getByLabel('Nova posição').fill('mão'); await card.getByLabel('Fonte / justificativa').fill('Mover durante escrita');
    await card.getByRole('button', { name: 'Prévia da movimentação' }).click(); await player.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    await expect(card).toContainText('Posição: mão');
    const preview = await post(f.gm.request, `${f.path}/asset-preview`, { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 19,
      assetChange: { action: 12, id: 'weapon-one', amount: 10, reason: 'Prévia de reparo com integridade vigente positiva' } });
    expect(preview.status()).toBe(200); const projected = (await preview.json()) as Mesa;
    expect(projected.assets!.items.find(i => i.id === 'weapon-one')!.exactIntegrity).toBe(50); expect((await f.view()).assets!.items.find(i => i.id === 'weapon-one')!.exactIntegrity).toBe(40);
    await f.command(18, { resourceChange: { action: 9, seconds: 10, reason: 'Expiração da escrita sintética' } });
    const destroyed = player.getByRole('article', { name: 'Item Arma de teste', exact: true }).filter({ hasText: 'destruído' }); await expect(destroyed).toBeVisible(); await expect(destroyed.getByRole('button', { name: 'Prévia da movimentação' })).toBeDisabled();
    const after = await f.view(); expect(after.assets!.loads.find(l => l.characterId === f.character)!.weightKg).toBe(weightBefore - 2); expect(after.assets!.items.find(i => i.id === 'weapon-one')!.destroyed).toBe(true);
    const repair = await post(f.gm.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: after.revision, action: 19, assetChange: { action: 12, id: 'weapon-one', amount: 10, reason: 'Reparo de destruída deve falhar' } }); expect(repair.status()).toBe(400);
  } finally { await f.close(); }
});

test('L01: arbitragem composta e agenda real preservam prévia, replay e sigilo no transporte', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const marker = 'L01_RESERVED_TRANSPORT';
    const scheduledId = `${marker}-scheduled`;
    const immediateId = `${marker}-immediate`;
    const policy = (id: string, manifestationId: string, referenceCost: number, maintenance = false) => ({
      id, name: id, version: 'test-1', category: 0, referenceCost, maintenance, manifestationId, surchargeApplies: false, source: marker,
    });
    await f.command(14, { targetId: f.character, sheetChange: { action: 2, secrets: { energyStock: 10000 }, reason: 'Fixture' } });
    await f.command(14, { targetId: f.character, sheetChange: { action: 12, currentHp: 23, currentEnergy: 100, reason: 'Fixture' } });
    await f.command(18, { targetId: f.character, resourceChange: { action: 0, configuration: { controlLevel: 4, policies: [
      policy(`${marker}-activate`, scheduledId, 20), policy(`${marker}-upkeep`, scheduledId, 10, true), policy(`${marker}-hit`, immediateId, 10),
    ] }, reason: 'Fixture' } });
    const base = { version: 'test-1', publicDescription: 'Fixture', mechanics: 'Fixture', category: 8,
      origin: { entityKind: 0 }, access: { requirements: [], eligible: true, known: true }, activation: { kind: 0 }, targeting: {},
      source: marker, verified: true, manualOnly: true, visibility: 0 };
    await f.command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [
      { ...base, id: scheduledId, name: scheduledId, duration: { seconds: 20, unit: 'seconds' }, effects: [], energyPolicyIds: [`${marker}-activate`], maintenancePolicyIds: [`${marker}-upkeep`] },
      { ...base, id: immediateId, name: immediateId, duration: {}, effects: [{ order: 0, operation: 1, onResult: 'manual', description: marker, amount: 3 }], energyPolicyIds: [`${marker}-hit`] },
    ] } } });
    await f.command(19, { assetChange: { action: 18, id: 'l01-transport-scope', reason: 'Fixture' } });
    const page = await f.player.newPage(); const frames: string[] = [];
    page.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const balance = page.getByRole('region', { name: 'Energy e saúde' }).locator('dd').first();
    await expect(balance).toHaveText(/^100 \/ /);
    const sheet = (v: Mesa) => v.characters.find(c => c.id === f.character)!.sheet!;
    const assertPrivate = async () => {
      const own = await f.view(f.player.request);
      expect(own.assets!.private).toBeNull(); expect(own.timeline!.private).toBeNull();
      expect(sheet(own).resources!.private).toBeNull(); expect(JSON.stringify(own)).not.toContain(marker);
      const exported = await f.player.request.get(`${f.path}/export`);
      expect(exported.status()).toBe(200); expect(await exported.text()).not.toContain(marker);
      expect(frames.join('')).not.toContain(marker);
    };
    const schedule = { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 19, targetId: f.character,
      assetChange: { action: 27, id: `${scheduledId}-instance`, characterId: f.character, definitionId: scheduledId, scopeId: 'l01-transport-scope', reason: 'Fixture', scheduleRequest: { firstMaintenanceAt: 5, intervalSeconds: 5 } } };
    const before = JSON.stringify(await f.view());
    for (const endpoint of ['asset-preview', 'commands']) {
      expect((await post(f.player.request, `${f.path}/${endpoint}`, schedule)).status()).toBe(403);
      expect((await post(f.outsider.request, `${f.path}/${endpoint}`, schedule)).status()).toBe(404);
      expect((await post(f.gm.request, `${f.path}/${endpoint}`, { ...schedule, assetChange: { ...schedule.assetChange, amount: 999 } })).status()).toBe(400);
    }
    const preview = await post(f.gm.request, `${f.path}/asset-preview`, schedule);
    expect(preview.status(), await preview.text()).toBe(200);
    const candidate = await preview.json() as Mesa;
    expect(sheet(candidate).currentEnergy).toBe(80);
    expect(candidate.timeline!.private!.effects.find(e => e.id === `manifestation:${scheduledId}-instance`)).toMatchObject({ expiresAt: 20, nextMaintenanceAt: 5 });
    expect(JSON.stringify(await f.view())).toBe(before);
    expect((await post(f.gm.request, `${f.path}/commands`, schedule)).status()).toBe(200);
    await expect(balance).toHaveText(/^80 \/ /);
    const active = JSON.stringify(await f.view());
    expect((await post(f.gm.request, `${f.path}/commands`, schedule)).status()).toBe(200);
    expect((await post(f.gm.request, `${f.path}/commands`, { ...schedule, assetChange: { ...schedule.assetChange, scheduleRequest: { firstMaintenanceAt: 6, intervalSeconds: 5 } } })).status()).toBe(409);
    expect(JSON.stringify(await f.view())).toBe(active);
    await assertPrivate();
    await f.command(18, { resourceChange: { action: 9, seconds: 20, reason: 'Fixture' } });
    await expect(balance).toHaveText(/^50 \/ /);
    const expired = await f.view();
    expect(expired.timeline!.seconds).toBe(20); expect(expired.timeline!.private!.effects).toHaveLength(0);
    expect(expired.assets!.instances.find(i => i.id === schedule.assetChange.id)).toMatchObject({ status: 1, end: 20 });
    const immediate = { commandId: crypto.randomUUID(), expectedRevision: expired.revision, action: 19, targetId: f.character,
      assetChange: { action: 26, id: `${immediateId}-instance`, characterId: f.character, definitionId: immediateId, scopeId: 'l01-transport-scope', reason: 'Fixture', targets: [f.character], immediateTargets: [{ order: 0, characterId: f.character }] } };
    for (const endpoint of ['asset-preview', 'commands']) {
      expect((await post(f.player.request, `${f.path}/${endpoint}`, immediate)).status()).toBe(403);
      expect((await post(f.gm.request, `${f.path}/${endpoint}`, { ...immediate, assetChange: { ...immediate.assetChange, resolvedImpact: { gross: 999 } } })).status()).toBe(400);
    }
    const impactPreview = await post(f.gm.request, `${f.path}/asset-preview`, immediate);
    expect(impactPreview.status(), await impactPreview.text()).toBe(200);
    expect(sheet(await impactPreview.json() as Mesa)).toMatchObject({ currentHp: 20, currentEnergy: 40 });
    expect(JSON.stringify(await f.view())).toBe(JSON.stringify(expired));
    expect((await post(f.gm.request, `${f.path}/commands`, immediate)).status()).toBe(200);
    await expect(balance).toHaveText(/^40 \/ /);
    const committed = await f.view();
    expect(sheet(committed)).toMatchObject({ currentHp: 20, currentEnergy: 40 });
    expect((await post(f.gm.request, `${f.path}/commands`, immediate)).status()).toBe(200);
    expect(JSON.stringify(await f.view())).toBe(JSON.stringify(committed));
    await assertPrivate();
    await page.reload(); await expect(balance).toHaveText(/^40 \/ /);
    expect(sheet(await f.view(f.player.request)).currentHp).toBe(20);
    await assertPrivate();
  } finally { await f.close(); }
});

test('Vox 0 passivo e automático não são conjuração, mesmo com adaptador', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const original = (id: string, kind: number) => ({ id, version: 'v1', name: id, publicDescription: 'Fixture', mechanics: 'Fixture',
      source: 'Fixture', category: 1, origin: { entityKind: 0 }, access: { requirements: [], masteryId: `${id}-mastery`, eligible: true },
      activation: { kind, actionCost: 'main' }, targeting: { resolution: 0 }, duration: { unit: 'manual' }, effects: [],
      energyPolicyIds: ['fixture-cost'], verified: true, manualOnly: true, visibility: 0, voxOriginalCreatorId: f.character });
    await f.command(19, { assetChange: { action: 0, catalog: { manifestations: [original('fixture-passive', 1), original('fixture-automatic', 2), { ...original('fixture-passive-supported', 1), activation: { kind: 1, actionCost: 'none' }, targeting: { resolution: 0, targets: 'self' }, energyPolicyIds: [] }, { ...original('fixture-automatic-supported', 2), activation: { kind: 2, actionCost: 'none', trigger: 'own-normal-turn-start' }, targeting: { resolution: 0, targets: 'self' }, duration: { unit: 'event', survivesAccessLoss: true }, energyPolicyIds: [], effects: [{ order: 0, operation: 6, onResult: 'always', description: 'Fixture', referenceId: 'fixture-property', propertyAction: 1, propertyValue: { number: 8 }, propertyDurationSeconds: 3 }] }] }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 18, id: 'fixture-scope', reason: 'Fixture' } });
    expect((await f.view()).assets!.executableOriginalDefinitions).toEqual([]);
    expect((await f.view()).assets!.passiveOriginalDefinitions).toEqual([{ id: 'fixture-passive-supported', version: 'v1' }]);
    expect((await f.view()).assets!.automaticOriginalDefinitions).toEqual([{ id: 'fixture-automatic-supported', version: 'v1' }]);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`);
    await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    await page.getByRole('button', { name: 'Manifestações', exact: true }).click();
    await expect(page.getByText('Vox 0 passivo: presença automática sem ação ou Energy', { exact: false })).toBeVisible();
    await expect(page.getByText('Conjurar Vox 0 — arbitragem reservada', { exact: true })).toHaveCount(0);
    await expect(page.locator('select[name="definition"] option')).toHaveCount(0);
    await page.getByRole('button', { name: 'Catálogos', exact: true }).click();
    await page.getByText('fixture-passive · v1', { exact: true }).click();
    await expect(page.getByText('Somente cadastro: adaptador de execução indisponível.', { exact: false }).filter({ visible: true })).toBeVisible();
    await page.getByText('fixture-passive-supported · v1', { exact: true }).click();
    await expect(page.getByText('Adaptador passivo sem custo:', { exact: false }).filter({ visible: true })).toBeVisible();
    await page.getByText('fixture-automatic-supported · v1', { exact: true }).click();
    await expect(page.getByText('Adaptador automático: início do turno normal próprio', { exact: false }).filter({ visible: true })).toBeVisible();
  } finally { await f.close(); }
});

test('bundle: inventário carrega sob demanda sem bloquear navegação da campanha', async ({ browser }) => {
  const f = await fixture(browser);
  let release: () => void = () => {};
  const gate = new Promise<void>(resolve => { release = resolve; });
  try {
    const page = await f.player.newPage();
    const modulePath = /\/src\/AssetPanel\.tsx(?:\?|$)/;
    let requests = 0;
    page.on('request', request => { if (modulePath.test(request.url())) requests++; });
    await page.goto(`/#campaign/${f.id}`);
    const inventory = page.getByRole('button', { name: 'Inventário e catálogos', exact: true });
    await expect(inventory).toBeVisible();
    await expect(page.getByRole('button', { name: /Inventário A/ })).toBeVisible();
    expect(requests).toBe(0);
    await page.route(modulePath, async route => { await gate; await route.continue(); });
    await inventory.click();
    await expect(page.getByRole('status').filter({ hasText: 'Carregando inventário e catálogos…' })).toBeVisible();
    await expect.poll(() => requests).toBeGreaterThan(0);
    await page.getByRole('button', { name: 'Fichas', exact: true }).click();
    await expect(page.getByRole('button', { name: /Inventário A/ })).toBeVisible();
    release();
    await inventory.click();
    await expect(page.getByRole('article', { name: 'Item Consumível de teste', exact: true })).toContainText('2 unidades');
    await expect(page.getByRole('alert')).toHaveCount(0);
  } finally { release(); await f.close(); }
});


test('L11: dry-run reservado mostra revisão e duplicata sem persistir', async ({ browser }, testInfo) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`);
    await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click();
    await page.getByRole('button', { name: 'Catálogos', exact: true }).click();
    await expect(page.getByLabel('Lote de catálogo em JSON')).toBeVisible();
    const model = { id: 'l11-fixture', version: 'v1', name: 'Fixture L11', kind: 0, source: 'Fixture sintética', verified: false, visibility: 0 };
    await page.getByLabel('Lote de catálogo em JSON').fill(JSON.stringify({ items: [model] }));
    await page.locator('form').filter({ has: page.getByRole('button', { name: 'Validar e visualizar importação' }) }).getByLabel('Fonte / justificativa').fill('Fixture L11');
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: 'Validar e visualizar importação' }).click();
    await expect(page.getByRole('region', { name: 'Diagnóstico da importação' })).toContainText('Novo registro');
    await expect(page.getByRole('dialog')).toBeVisible();
    expect(JSON.stringify(await f.view())).toBe(before);
    const observed = await post(f.gm.request, f.path + '/catalog-dry-run', { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 19, assetChange: { action: 0, reason: 'Fixture L11', catalog: { items: [model] } } });
    expect(observed.status()).toBe(200);
    await testInfo.attach('dry-run-sintetico-l11', { body: await observed.body(), contentType: 'application/json' });
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await page.getByLabel('Lote de catálogo em JSON').fill(JSON.stringify({ items: [model, model] }));
    await page.getByRole('button', { name: 'Validar e visualizar importação' }).click();
    await expect(page.getByRole('region', { name: 'Diagnóstico da importação' })).toContainText('Duplicado');
    await expect(page.getByRole('dialog')).toHaveCount(0);
    expect(JSON.stringify(await f.view())).toBe(before);
    const denied = await post(f.player.request, f.path + '/catalog-dry-run', { commandId: crypto.randomUUID(), expectedRevision: 0, action: 19, assetChange: { action: 0, catalog: { items: [model] } } });
    expect(denied.status()).toBe(403);
  } finally { await f.close(); }
});
