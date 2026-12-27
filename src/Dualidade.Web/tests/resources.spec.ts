import { test, expect, type Browser } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
async function fixture(browser: Browser, hp = 23, constitution?: number, stock = 10000) {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  await login(gm.request); const actor = await login(a.request, 'a@dualidade.test'); await login(b.request, 'b@dualidade.test');
  const response = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Descanso teste ${crypto.randomUUID()}` });
  expect(response.status()).toBe(200); const id = ((await response.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  const invite = await command(9, { email: actor.email });
  expect((await post(a.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  const owned = (await command(0, { name: 'Participante A' })).createdId; await command(2, { targetId: owned, userId: actor.id });
  const secret = (await command(0, { name: 'REST_HIDDEN_PERSON' })).createdId;
  for (const targetId of [owned, secret]) {
    await command(14, { targetId, sheetChange: { action: 0 } });
    const sheet = (await view()).characters.find(c => c.id === targetId)!.sheet!;
    await command(14, { targetId, sheetChange: { action: 2, secrets: { ...sheet.private!.secrets, energyStock: stock, realRace: 'REST_HIDDEN_RACE' },
      attributes: constitution === undefined ? undefined : sheet.private!.naturalAllocations.map(a => ({ ...a, naturalValue: a.kind === 2 ? constitution : 10, naturalBudgetCost: 0 })), reason: 'Fixture reservada' } });
    await command(14, { targetId, sheetChange: { action: 12, currentHp: hp, currentEnergy: 0, reason: 'Fixture parcial' } });
    await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1, policies: [
      { id: 'known', name: 'Uso sintético', version: 'test-1', category: 0, referenceCost: 10, knownToController: true, surchargeApplies: false, source: 'REST_HIDDEN_SOURCE' },
      { id: 'REST_HIDDEN_POLICY', name: 'REST_HIDDEN_CAPABILITY', version: 'test-1', category: 0, referenceCost: 1, source: 'fixture' }],
      counters: [{ id: 'REST_HIDDEN_COUNTER', name: 'REST_HIDDEN_COUNTER', value: 0, maximum: 2, recharge: 2 }] }, reason: 'Fixture de recursos' } });
  }
  const resource = async (change: Record<string, unknown>, targetId: string | undefined = owned, request = gm.request, preview = false) => {
    const v = await view(request); const revision = request === gm.request ? v.revision : v.characters.find(c => c.id === targetId)?.revision;
    return post(request, `${path}/${preview ? 'resource-preview' : 'commands'}`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 18, targetId, resourceChange: change });
  };
  return { gm, a, b, id, path, owned, secret, actor, view, command, resource, close: async () => { await Promise.all([gm.close(), a.close(), b.close()]); } };
}

test('R16: controle por categoria mantém prévia, custo, HUD e sigilo após reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.owned}`);
    const panel = page.getByRole('region', { name: 'Energy e saúde', exact: true });
    await panel.getByText('Configuração energética do mestre', { exact: true }).click();
    await panel.getByLabel('Nível permanente de controle (0 especial; 1–4)').fill('3');
    const configuration = panel.locator('form').filter({ has: page.getByRole('button', { name: 'Prévia da configuração energética' }) });
    await configuration.getByLabel('Fonte / motivo', { exact: true }).fill('Categoria R16 sintética');
    await panel.getByRole('button', { name: 'Prévia da configuração energética' }).click();
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.resources!.controlLevel).toBe(4);
    await page.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(panel).toContainText('Nível 3 · 95%'); await expect(panel).toContainText('custo 11');
    await page.reload(); await expect(panel).toContainText('Nível 3 · 95%');
    const player = (await f.view(f.a.request)).characters.find(c => c.id === f.owned)!.sheet!.resources!;
    expect(player.controlLevel).toBe(3); expect(player.private).toBeNull(); expect(player.policies).toHaveLength(1);
    expect(JSON.stringify(await f.view(f.a.request))).not.toMatch(/REST_HIDDEN_POLICY|REST_HIDDEN_SOURCE|REST_HIDDEN_RACE/);
  } finally { await f.close(); }
});

test('L07: exposição autoritativa, Trwanie solar e corrosão privada por rodada global', async ({ browser }) => {
  const f = await fixture(browser, 1000, 320, 100000);
  try {
    await f.command(14, { targetId: f.owned, sheetChange: { action: 14, reason: 'Fixture', racialIdentity: { origin: 2, nature: 1, source: 'L07_PRIVATE_IDENTITY' } } });
    await f.command(14, { targetId: f.secret, sheetChange: { action: 14, reason: 'Fixture', racialIdentity: { origin: 3, nature: 2, source: 'L07_PRIVATE_IDENTITY' } } });
    expect((await f.resource({ action: 15, balance: 300, reason: 'Saldo sintético' })).status()).toBe(200);
    const gm = await f.gm.newPage(); const owner = await f.a.newPage(); const frames: string[] = [];
    owner.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await gm.goto(`/#campaign/${f.id}/character/${f.owned}`); await owner.goto(`/#campaign/${f.id}/character/${f.owned}`);
    const panel = gm.getByRole('region', { name: 'Energy e saúde', exact: true });
    await panel.getByText('Exposição solar e corrosão — mestre', { exact: true }).click();
    await panel.getByLabel('Incidência solar').selectOption('1'); await panel.getByLabel('Fonte da exposição').fill('L07_PRIVATE_SOL');
    const before = JSON.stringify(await f.view());
    await panel.getByRole('button', { name: 'Prévia da exposição solar' }).click(); await expect(gm.getByRole('dialog')).toBeVisible(); await gm.keyboard.press('Escape');
    expect(JSON.stringify(await f.view())).toBe(before);
    await panel.getByRole('button', { name: 'Prévia da exposição solar' }).click(); await gm.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(panel).toContainText('Incidência registrada: direta');
    await gm.reload(); await panel.getByText('Exposição solar e corrosão — mestre', { exact: true }).click(); await expect(panel).toContainText('L07_PRIVATE_SOL');
    expect((await f.resource({ action: 17, exposure: { incidence: 1, source: 'forjado' }, reason: 'forjado' }, f.owned, f.a.request)).status()).toBe(403);
    await expect(owner.getByText('Exposição solar e corrosão — mestre', { exact: true })).toHaveCount(0);
    expect((await f.resource({ action: 6, health: { action: 7, origin: 'Trwanie arbitrado compatível' }, reason: 'Fixture' })).status()).toBe(200);
    const advance = () => f.resource({ action: 9, seconds: 10, reason: 'Fronteira sintética' }, undefined);
    expect((await advance()).status()).toBe(200);
    let own = (await f.view()).characters.find(c => c.id === f.owned)!.sheet!; expect(own.currentEnergy).toBe(0); expect(own.currentHp).toBe(1000);
    expect((await advance()).status()).toBe(200);
    own = (await f.view()).characters.find(c => c.id === f.owned)!.sheet!; expect(own.currentHp).toBe(1000);
    expect(own.resources!.private!.health.trwanie!.impacts).toHaveLength(1);
    await owner.reload(); expect((await f.view(f.a.request)).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(1000);
    expect((await f.resource({ action: 6, health: { action: 8, origin: 'Fim arbitrado' }, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(800);
    const profiles = [f.owned, f.secret].map((characterId, i) => ({ characterId, position: { x: i }, source: 'L07_PRIVATE_PROFILE', manualGeometryApproved: true,
      pendingAllocationApproval: 'Fixture P01', attacks: [{ id: 'curse', name: 'Golpe sintético', source: 'L07_PRIVATE_ATTACK', version: 'test-1', attribute: 0, dice: [],
        fixedDamage: [{ type: 2, amount: 100 }], knownToController: true }] }));
    await f.command(20, { combatChange: { action: 0, name: 'Corrosão sintética', profiles, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [f.owned, f.secret].sort().map(id => ({ sides: 20, value: id === f.owned ? 20 : 1 })) } });
    await f.command(20, { combatChange: { action: 2, actorId: f.owned, targetId: f.secret, attackId: 'curse', reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 3, actorId: f.secret, physicalRolls: [{ sides: 20, value: 15 }], reason: 'Fixture' } });
    for (let round = 0; round < 3; round++) for (const actorId of [f.owned, f.secret])
      await f.command(20, { combatChange: { action: 4, actorId, reason: 'Fronteira de corrosão' } });
    const target = (await f.view()).characters.find(c => c.id === f.secret)!.sheet!;
    expect(target.currentHp).toBe(855); expect(target.resources!.private!.racialEffects!.corrosions![0].remaining).toBe(0);
    expect(target.resources!.private!.racialEffects!.corrosions![0].tickDamage).toBe(15);
    await gm.goto(`/#campaign/${f.id}/character/${f.secret}`);
    await gm.reload(); await expect(gm.getByRole('heading', { name: 'REST_HIDDEN_PERSON', exact: true })).toBeVisible();
    await gm.getByText('Exposição solar e corrosão — mestre', { exact: true }).click(); await expect(gm.getByRole('region', { name: 'Energy e saúde', exact: true })).toContainText('0 restantes');
    expect(JSON.stringify(await f.view(f.a.request))).not.toContain('L07_PRIVATE');
    expect(await (await f.a.request.get(`${f.path}/export`)).text()).not.toContain('L07_PRIVATE');
    expect(frames.some(frame => frame.includes('L07_PRIVATE'))).toBe(false);
  } finally { await f.close(); }
});

test('L06/P07: Trwanie confirma uma liquidação, persiste máximo e remove só a neutralização da maldição', async ({ browser }) => {
  const f = await fixture(browser, 600, 320);
  try {
    const gm = await f.gm.newPage(); const owner = await f.a.newPage(); const frames: string[] = [];
    owner.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await gm.goto(`/#campaign/${f.id}/character/${f.owned}`); await owner.goto(`/#campaign/${f.id}/character/${f.owned}`);
    const panel = gm.getByRole('region', { name: 'Energy e saúde', exact: true });
    const ownPanel = owner.getByRole('region', { name: 'Energy e saúde', exact: true });
    await panel.getByText('Trwanie — registro arbitrado do mestre', { exact: true }).click();
    await panel.getByLabel('Fonte e decisão de Trwanie').fill('TRWANIE_PRIVATE_SOURCE');
    const before = JSON.stringify(await f.view());
    await panel.getByRole('button', { name: 'Prévia do congelamento de Trwanie', exact: true }).click();
    await expect(gm.getByRole('dialog')).toBeVisible(); await gm.keyboard.press('Escape');
    expect(JSON.stringify(await f.view())).toBe(before);
    await expect(panel.getByRole('button', { name: 'Prévia do congelamento de Trwanie', exact: true })).toBeFocused();
    await panel.getByRole('button', { name: 'Prévia do congelamento de Trwanie', exact: true }).click();
    await gm.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(ownPanel).toContainText('HP congelado em 600/1000');
    await f.command(14, { targetId: f.owned, sheetChange: { action: 4, modifier: {
      id: 'TRWANIE_PRIVATE_CURSE', attribute: 2, layer: 0, operation: 0, value: -200, priority: 0, active: true }, reason: 'Maldição sintética' } });
    expect((await f.resource({ action: 6, health: { action: 1, amount: 200, origin: 'TRWANIE_PRIVATE_IMPACT' }, reason: 'Impacto sintético' })).status()).toBe(200);
    expect((await f.resource({ action: 6, health: { action: 2, amount: 500 }, reason: 'Cura descartada' })).status()).toBe(200);
    await expect(ownPanel).toContainText('HP congelado em 600/400');
    await expect(panel).toContainText('Impactos diferidos: 1; total: 200');
    await owner.reload(); await expect(ownPanel).toContainText('HP congelado em 600/400');
    await expect(ownPanel.getByText('Trwanie — registro arbitrado do mestre', { exact: true })).toHaveCount(0);
    expect((await f.resource({ action: 6, health: { action: 8, origin: 'forjado' }, reason: 'forjado' }, f.owned, f.a.request)).status()).toBe(403);
    await panel.getByLabel('Fonte e decisão de Trwanie').fill('Fim arbitrado');
    await panel.getByRole('button', { name: 'Prévia do encerramento de Trwanie', exact: true }).click();
    await expect(gm.getByRole('dialog')).toContainText('600 → 400');
    await expect(gm.getByRole('dialog')).toContainText('400 → 600');
    await gm.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(panel).toContainText('Última liquidação: 200 de dano agregado; perda efetiva 200');
    await gm.reload();
    const settled = (await f.view()).characters.find(c => c.id === f.owned)!.sheet!;
    expect(settled.currentHp).toBe(400); expect(settled.hpMaximum).toBe(600);
    const parcel = settled.resources!.private!.health.parcels!.find(p => p.origin === 'TRWANIE_PRIVATE_IMPACT')!.id;
    expect((await f.resource({ action: 6, health: { action: 2, amount: 500, parcelIds: [parcel] }, reason: 'Cura posterior' })).status()).toBe(200);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(600);
    await f.command(14, { targetId: f.owned, sheetChange: { action: 5, modifierId: 'TRWANIE_PRIVATE_CURSE', reason: 'Remoção completa' } });
    await owner.reload(); const final = (await f.view(f.a.request)).characters.find(c => c.id === f.owned)!.sheet!;
    expect(final.hpMaximum).toBe(1000); expect(final.currentHp).toBe(600);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.resources!.private!.health.unattributedDeficit).toBe(400);
    expect(JSON.stringify(await f.view(f.a.request))).not.toContain('TRWANIE_PRIVATE');
    expect(await (await f.a.request.get(`${f.path}/export`)).text()).not.toContain('TRWANIE_PRIVATE');
    expect(frames.join('')).not.toContain('TRWANIE_PRIVATE');
  } finally { await f.close(); }
});
test('E009/E010: descanso individual, prévia pura, replay, popup e revogação sem revelar participantes', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const player = await f.a.newPage(); const frames: string[] = [];
    player.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await player.goto(`/#campaign/${f.id}/character/${f.owned}`);
    await expect(player.getByRole('region', { name: 'Energy e saúde' })).toBeVisible();
    const gm = await f.gm.newPage(); await gm.goto(`/#campaign/${f.id}`);
    await gm.getByRole('button', { name: 'Tempo e descanso', exact: true }).click();
    const panel = gm.getByRole('region', { name: 'Tempo e descanso' });
    await panel.getByLabel('Incluir Participante A', { exact: true }).check(); await panel.getByLabel('Incluir REST_HIDDEN_PERSON', { exact: true }).check();
    await panel.getByRole('button', { name: 'Copiar padrão aos selecionados' }).click();
    const secret = panel.getByRole('group', { name: 'REST_HIDDEN_PERSON', exact: true });
    await secret.getByLabel('Sono (horas)', { exact: true }).fill('4'); await secret.getByLabel('Vigília (horas)', { exact: true }).fill('4');
    await secret.getByLabel('Classificação explícita da vigília').selectOption('1');
    await panel.getByLabel('Motivo / contexto do descanso').fill('Fixture de grupo');
    const frozen = JSON.stringify(await f.view()); await panel.getByRole('button', { name: 'Prévia do descanso do grupo' }).click();
    const dialog = gm.getByRole('dialog'); await expect(dialog).toContainText('1000'); await expect(dialog).toContainText('580');
    expect(JSON.stringify(await f.view())).toBe(frozen);
    let sent: Record<string, unknown> | undefined;
    gm.on('request', r => { if (r.url().endsWith('/commands') && r.method() === 'POST') sent = r.postDataJSON() as Record<string, unknown>; });
    await dialog.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(gm.getByRole('heading', { name: 'DESCANSO CONCLUÍDO!' })).toBeVisible();
    await expect(player.getByRole('heading', { name: 'DESCANSO CONCLUÍDO!' })).toBeVisible();
    await expect(player.getByRole('dialog')).toContainText('Energy: 0 → 1000. HP: 23 → 23.');
    expect(await player.getByRole('dialog').innerText()).not.toContain('REST_HIDDEN');
    expect(sent).toBeDefined(); expect((await post(f.gm.request, `${f.path}/commands`, sent)).status()).toBe(200);
    let view = await f.view(); expect(view.timeline!.seconds).toBe(28800); expect(view.timeline!.rests).toHaveLength(1);
    expect(view.characters.find(c => c.id === f.secret)!.sheet!.currentEnergy).toBe(580);
    const own = await f.view(f.a.request); expect(own.timeline!.rests[0].results).toHaveLength(1); expect(own.timeline!.private).toBeNull();
    expect(JSON.stringify(own)).not.toMatch(/REST_HIDDEN|"stock"|"protected"/); expect(JSON.stringify(own)).not.toContain(f.secret);
    const exportData = await (await f.a.request.get(`${f.path}/export`)).text(); expect(exportData).not.toMatch(/REST_HIDDEN|"stock"|"protected"/);
    expect(frames.join('')).not.toMatch(/REST_HIDDEN|"stock"|"protected"/);
    await player.getByRole('button', { name: 'Fechar resultado', exact: true }).click();
    await player.getByText('Seus resultados de descanso', { exact: true }).click();
    await player.getByRole('button', { name: 'Reabrir resultado de 28800s' }).click();
    await expect(player.getByRole('dialog')).toBeVisible(); await player.keyboard.press('Escape');
    expect((await f.view()).revision).toBe(view.revision);
    await player.setViewportSize({ width: 390, height: 844 }); expect(await player.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await player.screenshot({ path: '../../.tools/phase03-rest-mobile.png', fullPage: true });
    await player.getByRole('button', { name: 'Reabrir resultado de 28800s' }).click();
    await expect(player.getByRole('dialog')).toBeVisible();
    await f.command(4, { targetId: f.owned, userId: f.actor.id });
    await expect(player.getByRole('region', { name: 'Energy e saúde' })).toHaveCount(0);
    await expect(player.getByRole('dialog')).toHaveCount(0);
    view = await f.view(f.a.request); expect(view.timeline!.rests).toHaveLength(0);
    await player.reload(); await expect(player.getByRole('status')).toHaveText('Não encontramos este recurso.');
  } finally { await f.close(); }
});
test('recursos: proprietário não forja custos, saúde, relógio, saldo ou políticas ocultas', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const before = JSON.stringify(await f.view());
    for (const change of [{ action: 15, balance: 999, reason: 'forjado' }, { action: 6, health: { action: 0, initialHp: 999 } }, { action: 9, seconds: 28800 },
      { action: 2, policyIds: ['known'], configuration: { controlOverride: 1 } }, { action: 2, policyIds: ['known'], balance: 999 }]) {
      expect((await f.resource(change, f.owned, f.a.request)).status()).toBe(403);
    }
    expect((await f.resource({ action: 2, policyIds: ['known'], cost: 0 }, f.owned, f.a.request)).status()).toBe(400);
    for (const id of ['REST_HIDDEN_POLICY', 'missing-policy']) {
      const r = await f.resource({ action: 2, policyIds: [id] }, f.owned, f.a.request, true); expect(r.status()).toBe(400); expect(await r.json()).toEqual({ error: 'energy_policy_unavailable' });
    }
    expect((await f.resource({ action: 2, policyIds: ['known'] }, f.secret, f.a.request)).status()).toBe(404);
    expect((await f.resource({ action: 2, policyIds: ['known'] }, f.owned, f.a.request)).status()).toBe(400);
    expect(JSON.stringify(await f.view())).toBe(before);
    expect((await f.resource({ action: 15, balance: 100, reason: 'Fixture' })).status()).toBe(200);
    const stable = JSON.stringify(await f.view());
    expect((await f.resource({ action: 2, policyIds: ['known'] }, f.owned, f.a.request, true)).status()).toBe(200);
    expect(JSON.stringify(await f.view())).toBe(stable);
    expect((await f.resource({ action: 2, policyIds: ['known'] }, f.owned, f.a.request)).status()).toBe(200);
    const sheet = (await f.view(f.a.request)).characters.find(c => c.id === f.owned)!.sheet!; expect(sheet.currentEnergy).toBe(90); expect(sheet.currentHp).toBe(23);
  } finally { await f.close(); }
});
test('reconciliação: sobrecarga por manifestação conserva prévia, cancelamento e recarga da página', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.resource({ action: 1, configuration: { controlOverride: 1, policies: ['a', 'b'].map(id => ({
      id, name: `Uso ${id.toUpperCase()}`, version: 'fixture-1', category: 0, referenceCost: 100,
      knownToController: true, surchargeApplies: true, source: 'fixture' })) }, reason: 'Fixture de identidades independentes' })).status()).toBe(200);
    expect((await f.resource({ action: 15, balance: 500, reason: 'Saldo de fixture' })).status()).toBe(200);
    const page = await f.a.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.owned}`);
    const panel = page.getByRole('region', { name: 'Energy e saúde' });
    await expect(panel.getByLabel(/Uso A/)).toBeVisible(); await panel.getByLabel(/Uso A/).check();
    const before = JSON.stringify(await f.view());
    await panel.getByRole('button', { name: 'Prévia do pagamento', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('500 → 400');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await panel.getByRole('button', { name: 'Prévia do pagamento', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(panel).toContainText('Uso A · referência 100 · acúmulos 1 · custo 125');
    await panel.getByLabel(/Uso A/).uncheck(); await panel.getByLabel(/Uso B/).check();
    await panel.getByRole('button', { name: 'Prévia do pagamento', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('400 → 300');
    await page.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(panel).toContainText('Uso B · referência 100 · acúmulos 1 · custo 125');
    await page.reload(); await expect(panel).toContainText('Uso A · referência 100 · acúmulos 1 · custo 125');
    await expect(panel).toContainText('Uso B · referência 100 · acúmulos 1 · custo 125');
    const state = await f.view(f.a.request); expect(state.characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(300);
    expect(JSON.stringify(state)).not.toContain('REST_HIDDEN_POLICY');
  } finally { await f.close(); }
});
test('talentos de Energy: preparar é livre, o uso só sai na sobretaxa, e a meditação rende em dobro', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const talent = (id: string, name: string, kind: number, value: number | null) => ({ id, name, category: 'Fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture', version: 'test-1', verified: true, public: true, maxUses: 1, restRecharge: 1, effects: [{ kind, description: 'Fixture', value }] });
    const talentCatalog = [talent('waive', 'Dispensa de fixture', 71, null), talent('renew', 'Renovação de fixture', 76, 30)];
    await f.command(15, { talentCatalog, reason: 'Fixture' });
    for (const { id } of talentCatalog) { await f.command(23, { talentPin: { id, version: 'test-1' }, reason: 'Autorização de fixture' }); await f.command(14, { targetId: f.owned, sheetChange: { action: 9, talentId: id } }); }
    expect((await f.resource({ action: 1, configuration: { controlOverride: 1, policies: [{ id: 'a', name: 'Uso A', version: 'fixture-1', category: 0, referenceCost: 100, knownToController: true, surchargeApplies: true, source: 'fixture' }] }, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.resource({ action: 15, balance: 500, reason: 'Saldo de fixture' })).status()).toBe(200);
    const page = await f.a.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.owned}`);
    const panel = page.getByRole('region', { name: 'Energy e saúde' }); const confirm = page.getByRole('button', { name: 'Confirmar recursos', exact: true });
    const step = async (name: string) => { await panel.getByRole('button', { name, exact: true }).click(); await confirm.click(); await expect(page.getByRole('dialog')).toHaveCount(0); };
    await expect(panel).toContainText('Dispensa de fixture: ignorar a sobretaxa do próximo uso · 1 uso(s)');
    await step('Prévia: preparar'); await expect(panel).toContainText('Preparado.');
    await panel.getByLabel(/Uso A/).check(); await step('Prévia do pagamento');
    // Sem sobretaxa ainda, o preparo continua valendo e a prévia já mostra o próximo uso sem ela.
    await expect(panel).toContainText('acúmulos 1 · custo 100'); await expect(panel).toContainText('· 1 uso(s)');
    await step('Prévia: desistir do preparo'); await expect(panel).toContainText('acúmulos 1 · custo 125');
    await step('Prévia: preparar'); await step('Prévia do pagamento');
    await expect(panel).toContainText('acúmulos 2 · custo 150'); await expect(panel).toContainText('· 0 uso(s)'); await expect(panel.getByRole('button', { name: 'Prévia: preparar', exact: true })).toBeDisabled();
    expect((await f.view(f.a.request)).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(300);
    expect((await f.resource({ action: 15, balance: 0, reason: 'Saldo de fixture' })).status()).toBe(200);
    const master = await f.gm.newPage(); await master.goto(`/#campaign/${f.id}`);
    await master.getByRole('button', { name: 'Tempo e descanso', exact: true }).click();
    const rest = master.getByRole('region', { name: 'Tempo e descanso' }); await rest.getByLabel('Incluir Participante A', { exact: true }).check();
    await rest.getByLabel('Duração comum em horas').fill('1'); await rest.getByLabel('Atividade padrão').selectOption('meditation'); await rest.getByRole('button', { name: 'Copiar padrão aos selecionados' }).click();
    await rest.getByLabel('Usar o talento que dobra os primeiros minutos de meditação').check(); await rest.getByLabel('Motivo / contexto do descanso').fill('Fixture');
    const reserve = (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.resources!.reserve;
    await rest.getByRole('button', { name: 'Prévia do descanso do grupo' }).click(); await master.getByRole('button', { name: 'Confirmar recursos', exact: true }).click();
    await expect(master.getByRole('heading', { name: 'DESCANSO CONCLUÍDO!' })).toBeVisible();
    // 8% por hora, com meia hora em dobro. Os 10 minutos de entrada rendem como repouso, 5% por hora.
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(Math.floor(reserve * .115));
  } finally { await f.close(); }
});

test('L07-REG: janela vital, cancelamento, reconexão, Expert e sigilo sem pagamento repetido', async ({ browser }) => {
  const f = await fixture(browser, 1000, 320, 100000);
  try {
    const spectator = await login(f.b.request, 'b@dualidade.test');
    const invitation = await f.command(9, { email: spectator.email });
    expect((await post(f.b.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invitation.inviteCode })).status()).toBe(200);
    await f.command(2, { targetId: f.secret, userId: spectator.id });
    await f.command(17, { masteryCatalog: [{ id: 'test-regen-mastery', name: 'Regeneração sintética', conventional: false, public: true, source: 'Fixture' }], reason: 'Fixture' });
    await f.command(14, { targetId: f.owned, sheetChange: { action: 8, masteryId: 'test-regen-mastery', rank: 5, reason: 'Fixture' } });
    await f.command(14, { targetId: f.owned, sheetChange: { action: 14, racialIdentity: { origin: 2, nature: 1, source: 'REGEN_PRIVATE_IDENTITY' }, reason: 'Fixture' } });
    await f.command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{
      id: 'test-regen', version: 'test-1', name: 'Regeneração sintética', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-regen-mastery', eligible: true, known: true },
      activation: { kind: 0, actionCost: 'bonus' }, targeting: { targets: 'self', resolution: 4, regeneration: true }, duration: { unit: 'event' },
      effects: [], source: 'REGEN_PRIVATE_DEFINITION', verified: true, visibility: 1, energyPolicyIds: [], maintenancePolicyIds: []
    }] } } });
    expect((await f.resource({ action: 15, balance: 5000, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.resource({ action: 6, health: { action: 1, amount: 1000, origin: 'REGEN_PRIVATE_DAMAGE', recovery: 1 }, reason: 'Fixture' })).status()).toBe(200);
    const profiles = [f.owned, f.secret].map((characterId, i) => ({ characterId, position: { x: i }, source: 'Fixture', manualGeometryApproved: true,
      pendingAllocationApproval: 'Fixture', ...(i === 0 ? { regeneration: { id: 'test-regen', version: 'test-1' } } : {}),
      attacks: [{ id: 'hit', name: 'Golpe sintético', source: 'REGEN_PRIVATE_ATTACK', version: 'test-1', attribute: 0, dice: [],
        fixedDamage: [{ type: 0, amount: 350 }], accuracyBonus: 50, knownToController: true, recovery: 1 }] }));
    await f.command(20, { combatChange: { action: 0, name: 'Fixture', profiles, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [f.owned, f.secret].sort().map(id => ({ sides: 20, value: id === f.owned ? 20 : 1 })) } });
    const page = await f.a.newPage(); const other = await f.b.newPage(); const frames: string[] = [];
    other.on('websocket', socket => socket.on('framereceived', frame => frames.push(String(frame.payload))));
    for (const p of [page, other]) { await p.goto(`/#campaign/${f.id}`); await p.getByRole('button', { name: 'Combate', exact: true }).click(); }
    await page.getByRole('button', { name: 'Encerrar turno', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    const vital = page.getByRole('group', { name: 'Recuperação vital pendente', exact: true }); await expect(vital).toBeVisible();
    await expect(page.getByRole('button', { name: 'Revisar ataque', exact: true })).toHaveCount(0);
    await expect(other.getByText('Recuperação vital pendente', { exact: true })).toHaveCount(0);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); await expect(vital).toBeVisible();
    await vital.getByLabel('HP solicitado', { exact: true }).fill('100'); const initial = JSON.stringify(await f.view());
    await vital.getByRole('button', { name: 'Revisar aceitação da recuperação', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 350'); await expect(page.getByRole('dialog')).toContainText('HP efetivamente regenerado: 100');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(initial);
    await vital.getByRole('button', { name: 'Revisar aceitação da recuperação', exact: true }).click();
    let sent: unknown; page.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as unknown; });
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click(); await expect(vital).toHaveCount(0);
    expect((await post(f.a.request, `${f.path}/commands`, sent)).status()).toBe(200);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(100);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(4650);
    await f.command(20, { combatChange: { action: 4, actorId: f.secret, reason: 'Fixture' } });
    const deliberate = page.getByRole('form', { name: 'Regeneração deliberada', exact: true }); await expect(deliberate).toBeVisible();
    await deliberate.getByLabel('HP solicitado', { exact: true }).fill('100'); await deliberate.getByRole('button', { name: 'Revisar regeneração deliberada', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 188'); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(200);
    await page.getByRole('button', { name: 'Encerrar turno', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].activeCharacterId).toBe(f.secret);
    await f.command(20, { combatChange: { action: 2, actorId: f.secret, targetId: f.owned, attackId: 'hit', reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 3, actorId: f.owned, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 15 }] } });
    const expert = page.getByRole('group', { name: 'Instinto de Sobrevivência pendente', exact: true }); await expect(expert).toBeVisible();
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); await expect(expert).toBeVisible();
    const cursor = (await f.view()).encounters![0].private!.randomCursor;
    await expert.getByRole('button', { name: 'Revisar aceitação da recuperação', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 450'); await expect(page.getByRole('dialog')).toContainText('Consome uma reação.');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click(); await expect(expert).toHaveCount(0);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(150);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(3862);
    expect((await f.view()).encounters![0].private!.randomCursor).toBe(cursor);
    for (const content of [JSON.stringify(await f.view(f.a.request)), await (await f.a.request.get(`${f.path}/export`)).text(), frames.join('')]) expect(content).not.toMatch(/REGEN_PRIVATE|randomCursor|"seed"/);
    await f.command(4, { targetId: f.owned, userId: f.actor.id }); await expect(deliberate).toHaveCount(0);
  } finally { await f.close(); }
});
