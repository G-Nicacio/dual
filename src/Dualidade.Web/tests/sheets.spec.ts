import { test, expect, type Browser, type APIRequestContext } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Sheet } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
type View = { revision: number; characters: { id: string; revision: number; sheet: Sheet | null }[] };
async function fixture(browser: Browser) {
  const gm = await browser.newContext(); const player = await browser.newContext(); const other = await browser.newContext();
  await login(gm.request); const actor = await login(player.request, 'a@dualidade.test'); await login(other.request, 'b@dualidade.test');
  const response = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Ficha teste ${crypto.randomUUID()}` });
  expect(response.status()).toBe(200); const id = ((await response.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => (await (await request.get(path)).json()) as View;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(response.status(), await response.text()).toBe(200); return response.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  const invite = await command(9, { email: actor.email });
  expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  const character = (await command(0, { name: 'Ficha mecânica anônima', campaignVisible: true })).createdId;
  await command(2, { targetId: character, userId: actor.id });
  const sheet = async (request = gm.request) => (await view(request)).characters.find(c => c.id === character)!;
  async function change(change: Record<string, unknown>, request?: APIRequestContext, preview = false, override?: Record<string, unknown>) {
    const r = request ?? gm.request; const expectedRevision = request ? (await sheet(request)).revision : (await view()).revision;
    return post(r, `${path}/${preview ? 'sheet-preview' : 'commands'}`, { commandId: crypto.randomUUID(), expectedRevision, action: 14, targetId: character, sheetChange: change, ...override });
  }
  return { gm, player, other, actor, id, path, character, view, command, sheet, change,
    close: async () => { await Promise.all([gm.close(), player.close(), other.close()]); } };
}

test('R16: marco do mestre com prévia, confirmação, reconexão e três visões', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Saldo parcial sintético' })).status()).toBe(200);
    expect((await f.change({ action: 13, reason: 'Forjado' }, f.player.request)).status()).toBe(403);
    expect((await post(f.other.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 14, targetId: f.character, sheetChange: { action: 13, reason: 'Forjado' } })).status()).toBe(404);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    await panel.getByText('Progressão por marco', { exact: true }).click();
    await panel.getByLabel('Motivo do marco').fill('Marco sintético R16');
    await panel.getByRole('button', { name: 'Prévia de subir um nível' }).click();
    await expect(page.getByRole('dialog')).toContainText('1 → 2'); expect((await f.sheet()).sheet!.level).toBe(1);
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect.poll(async () => (await f.sheet(f.player.request)).sheet!.level).toBe(2);
    await page.reload(); await expect(panel).toContainText('Nível 2');
    const next = (await f.sheet()).sheet!; expect(next.currentHp).toBe(23); expect(next.currentEnergy).toBe(17);
    expect(next.private!.historicalExperience).toBe(0); expect(next).not.toHaveProperty('experience');
    expect((await f.sheet(f.player.request)).sheet!.private).toBeNull(); expect((await f.other.request.get(f.path)).status()).toBe(404);
    await f.command(4, { targetId: f.character, userId: f.actor.id });
    expect((await f.change({ action: 13, reason: 'Revogado' }, f.player.request)).status()).toBe(403);
  } finally { await f.close(); }
});

test('reconciliação: classe histórica e desenvolvimento permanecem ao perder e recuperar acesso', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const secret = (await f.sheet()).sheet!.private!.secrets;
    expect((await f.change({ action: 2, secrets: { ...secret, access: { relic: true, firstEcho: true } }, reason: 'Aquisição sintética' })).status()).toBe(200);
    for (let level = 1; level < 8; level++) expect((await f.change({ action: 13, reason: 'Marco sintético' })).status()).toBe(200);
    expect((await f.change({ action: 2, secrets: { ...secret, access: { firstEcho: true } }, reason: 'Perda de acesso, preservando história' })).status()).toBe(200);
    const lost = (await f.sheet()).sheet!; expect(lost.level).toBe(8); expect(lost.private!.historicalClass).toBe(1); expect(lost.private!.levelCap).toBe(10);
    expect((await f.change({ action: 6, levelExperience: 1, reason: 'Tentativa acima do teto circunstancial' })).status()).toBe(400);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    await page.getByText('Dados reservados e concessões do mestre', { exact: true }).click();
    await expect(page.getByRole('region', { name: 'Ficha mecânica' })).toContainText('Classe histórica: Sobrenatural. Teto natural: 10.');
    expect((await f.sheet(f.player.request)).sheet!.private).toBeNull();
    expect((await f.change({ action: 2, secrets: { ...secret, access: { otherSupernatural: true, firstEcho: true } }, reason: 'Outra fonte válida' })).status()).toBe(200);
    await expect(page.getByRole('region', { name: 'Ficha mecânica' })).toContainText('Teto natural: 10.');
    expect((await f.sheet()).sheet!.level).toBe(8);
  } finally { await f.close(); }
});

test('identidade racial: registro inicial reservado pela ficha, prévia e reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const before = JSON.stringify(await f.sheet(f.player.request));
    const identity = { origin: 1, nature: 1, stage: 1, source: 'RACIAL_PRIVATE_SOURCE' };
    expect((await f.change({ action: 14, reason: 'Forjado', racialIdentity: identity }, f.player.request)).status()).toBe(403);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Identidade racial (reservada)', { exact: true }) });
    await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await section.getByLabel('Origem racial').selectOption('1');
    await section.getByLabel('Natureza energética').selectOption('1');
    await section.getByLabel('Estágio de hibridização').selectOption('1');
    await section.getByLabel('Fonte da identidade').fill(identity.source);
    await section.getByLabel('Motivo do registro').fill('Registro sintético de teste');
    await section.getByRole('button', { name: 'Prévia do registro racial' }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText(identity.source);
    await expect(dialog).toContainText('Conflito');
    expect((await f.sheet()).sheet!.private!.racialIdentity).toBeUndefined();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.racialIdentity).toEqual(identity);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    expect((await f.change({ action: 14, reason: 'Duplicado', racialIdentity: identity })).status()).toBe(400);
    await page.reload(); await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await expect(section).toContainText(identity.source);
    await expect(section.getByRole('button', { name: 'Prévia do registro racial' })).toHaveCount(0);
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Identidade racial (reservada)', { exact: true })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/RACIAL_PRIVATE_SOURCE|racialIdentity/);
  } finally { await f.close(); }
});

test('Ascensão: confirmação reservada da forma inativa sem inventar orçamento', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Identidade sintética', racialIdentity: { origin: 1, nature: 1, stage: 1, source: 'Fixture' } })).status()).toBe(200);
    const before = JSON.stringify(await f.sheet(f.player.request));
    const change = { action: 18, reason: 'INACTIVE_FORM_PRIVATE_REASON' };
    expect((await f.change(change, f.player.request)).status()).toBe(403);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Orçamento de Ascensão (reservado)', { exact: true }) });
    await section.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(section).toContainText('Não confirmada');
    await section.getByLabel('Motivo do registro da forma').fill(change.reason);
    await section.getByRole('button', { name: 'Prévia da forma inativa' }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Confirmar o registro da forma convencional inativa');
    expect((await f.sheet()).sheet!.private!.conventionalAscensionActive).toBeUndefined();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.conventionalAscensionActive).toBe(false);
    expect((await f.sheet()).sheet!.private!.ascensionUsage).toBeUndefined();
    expect((await f.change(change)).status()).toBe(400);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    await page.reload(); await section.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(section.getByText('Inativa', { exact: true })).toBeVisible();
    await expect(section.getByRole('button', { name: 'Prévia da forma inativa' })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/INACTIVE_FORM_PRIVATE_REASON|conventionalAscensionActive/);
  } finally { await f.close(); }
});

test('ficha: o mestre decide quem cai e quem morre a 0 HP, e o jogador não vê a decisão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const before = JSON.stringify(await f.sheet(f.player.request));
    expect((await f.change({ action: 26, survival: { category: 5 }, reason: 'x' }, f.player.request)).status()).toBe(403);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Ao chegar a 0 HP', { exact: true }) });
    const open = () => section.getByText('Ao chegar a 0 HP', { exact: true }).click();
    const now = (text: string) => expect(section.getByText('Hoje este personagem', { exact: false })).toContainText(text);
    const save = async () => {
      await section.getByLabel('Motivo da classificação').fill('SURVIVAL_PRIVATE_REASON');
      await section.getByRole('button', { name: 'Prévia da classificação' }).click();
      await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
      await expect(page.getByRole('dialog')).toHaveCount(0);
    };
    // Tem jogador, então sobrevive sem ninguém classificar.
    await open(); await now('cai e testa sobrevivência');
    await section.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption('4'); await save();
    await now('morre ao chegar a 0 HP');
    // A exceção individual vence a categoria e sobrevive ao recarregar.
    await section.getByRole('combobox', { name: 'Exceção só para este personagem' }).selectOption('yes'); await save();
    await now('cai e testa sobrevivência');
    await page.reload(); await open(); await now('cai e testa sobrevivência');
    await expect(section.getByRole('combobox', { name: 'Categoria', exact: true })).toHaveValue('4');
    await expect(section.getByRole('combobox', { name: 'Exceção só para este personagem' })).toHaveValue('yes');
    expect((await f.sheet()).sheet!.private).toMatchObject({ survival: { category: 4, override: true }, survivesAtZero: true });
    // Voltar tudo ao automático apaga o registro.
    await section.getByRole('combobox', { name: 'Categoria', exact: true }).selectOption(''); await section.getByRole('combobox', { name: 'Exceção só para este personagem' }).selectOption(''); await save();
    await expect.poll(async () => (await f.sheet()).sheet!.private).not.toHaveProperty('survival');
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/SURVIVAL_PRIVATE_REASON|survivesAtZero/);
  } finally { await f.close(); }
});

test('Ascensão: registro inicial reservado de uso, sem recarga ou ativação', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Saldo sintético' })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Identidade sintética', racialIdentity: { origin: 1, nature: 1, stage: 1, source: 'Fixture' } })).status()).toBe(200);
    const usage = { action: 15, reason: 'ASCENSION_PRIVATE_USAGE', ascensionUsage: { spentRounds: 2 } };
    expect((await f.change(usage, f.player.request)).status()).toBe(403);
    expect((await f.change({ ...usage, ascensionUsage: { spentRounds: 4 } })).status()).toBe(400);
    const before = JSON.stringify(await f.sheet(f.player.request));
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Orçamento de Ascensão (reservado)', { exact: true }) });
    await section.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(section).toContainText('Desconhecidas');
    await expect(section.getByLabel('Rodadas já gastas')).toHaveValue('');
    await section.getByLabel('Rodadas já gastas').fill('2');
    await section.getByLabel('Motivo do registro de uso').fill(usage.reason);
    await section.getByRole('button', { name: 'Prévia do registro de Ascensão' }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Confirmar o registro inicial do uso de Ascensão.');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('1');
    expect((await f.sheet()).sheet!.private!.ascensionUsage).toBeUndefined();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.ascensionUsage).toEqual({ spentRounds: 2 });
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    expect((await f.change({ ...usage, ascensionUsage: { spentRounds: 0 } })).status()).toBe(400);
    const saved = (await f.sheet()).sheet!;
    expect(saved.currentHp).toBe(23); expect(saved.currentEnergy).toBe(17);
    expect(saved.private).not.toHaveProperty('conventionalAscensionActive');
    await page.reload(); await section.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(section.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('1');
    await expect(section.getByRole('button', { name: 'Prévia do registro de Ascensão' })).toHaveCount(0);
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Orçamento de Ascensão (reservado)', { exact: true })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/ASCENSION_PRIVATE_USAGE|ascensionUsage/);
  } finally { await f.close(); }
});

test('evolução racial inicial pela ficha: uso e forma desconhecidos permanecem desconhecidos', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Saldo sintético' })).status()).toBe(200);
    const identity = { origin: 1, nature: 1, stage: 0, source: 'INITIAL_STAGE_PRIVATE_IDENTITY' };
    expect((await f.change({ action: 14, reason: 'Identidade sintética', racialIdentity: identity })).status()).toBe(200);
    const advance = { action: 17, targetHybridStage: 1, reason: 'INITIAL_STAGE_PRIVATE_REASON' };
    expect((await f.change(advance, f.player.request, true)).status()).toBe(403);
    expect((await f.change(advance, f.player.request)).status()).toBe(403);
    const before = JSON.stringify(await f.sheet(f.player.request));
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Identidade racial (reservada)', { exact: true }) });
    await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await section.getByLabel('Motivo da evolução racial').fill(advance.reason);
    const button = section.getByRole('button', { name: 'Prévia da evolução para Conflito', exact: true });
    await button.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Desconhecimento → Conflito');
    await expect(dialog.locator('dt').filter({ hasText: /^Limite de rodadas$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('3');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas gastas$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('Não registrado');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('Desconhecidas');
    expect((await f.sheet()).sheet!.private!.racialIdentity).toEqual(identity);
    await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    expect((await f.sheet()).sheet!.private!.racialIdentity).toEqual(identity);
    await button.click(); await expect(dialog).toBeVisible();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.racialIdentity).toEqual({ ...identity, stage: 1 });
    const saved = (await f.sheet()).sheet!;
    expect(saved.private!.ascensionUsage).toBeUndefined();
    expect(saved.private).not.toHaveProperty('conventionalAscensionActive');
    expect(saved.currentHp).toBe(23); expect(saved.currentEnergy).toBe(17);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    expect((await f.change(advance)).status()).toBe(400);
    await page.reload(); await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await expect(button).toHaveCount(0);
    await expect(section.getByRole('button', { name: 'Prévia da evolução para Coexistência', exact: true })).toBeVisible();
    const budget = panel.locator('details').filter({ has: page.getByText('Orçamento de Ascensão (reservado)', { exact: true }) });
    await budget.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(budget.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('Desconhecidas');
    await expect(budget.getByLabel('Rodadas já gastas')).toHaveValue('');
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Identidade racial (reservada)', { exact: true })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/INITIAL_STAGE_PRIVATE_IDENTITY|INITIAL_STAGE_PRIVATE_REASON|racialIdentity|ascensionUsage/);
  } finally { await f.close(); }
});

test('evolução racial: Conflito para Coexistência pela ficha, preservando orçamento e sigilo', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Saldo sintético' })).status()).toBe(200);
    const identity = { origin: 1, nature: 1, stage: 1, source: 'STAGE_PRIVATE_IDENTITY' };
    expect((await f.change({ action: 14, reason: 'Identidade sintética', racialIdentity: identity })).status()).toBe(200);
    expect((await f.change({ action: 15, reason: 'Uso sintético', ascensionUsage: { spentRounds: 2 } })).status()).toBe(200);
    const advance = { action: 17, targetHybridStage: 2, reason: 'STAGE_PRIVATE_REASON' };
    expect((await f.change(advance, f.player.request, true)).status()).toBe(403);
    expect((await f.change(advance, f.player.request)).status()).toBe(403);
    const before = JSON.stringify(await f.sheet(f.player.request));
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Identidade racial (reservada)', { exact: true }) });
    await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await section.getByLabel('Motivo da evolução racial').fill(advance.reason);
    const button = section.getByRole('button', { name: 'Prévia da evolução para Coexistência' });
    await button.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Conflito → Coexistência');
    await expect(dialog.locator('dt').filter({ hasText: /^Limite de rodadas$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('6');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas gastas$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('2');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('4');
    expect((await f.sheet()).sheet!.private!.racialIdentity).toEqual(identity);
    await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    expect((await f.sheet()).sheet!.private!.racialIdentity).toEqual(identity);
    await button.click(); await expect(dialog).toBeVisible();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.racialIdentity).toEqual({ ...identity, stage: 2 });
    const saved = (await f.sheet()).sheet!;
    expect(saved.private!.ascensionUsage).toEqual({ spentRounds: 2 });
    expect(saved.currentHp).toBe(23); expect(saved.currentEnergy).toBe(17);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(before);
    expect((await f.change(advance)).status()).toBe(400);
    await page.reload(); await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await expect(section).toContainText('Coexistência'); await expect(button).toHaveCount(0);
    const budget = panel.locator('details').filter({ has: page.getByText('Orçamento de Ascensão (reservado)', { exact: true }) });
    await budget.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(budget.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('4');
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Identidade racial (reservada)', { exact: true })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/STAGE_PRIVATE_IDENTITY|STAGE_PRIVATE_REASON|racialIdentity|ascensionUsage/);
  } finally { await f.close(); }
});

test('Avatar: concessão irreversível reservada, confirmação e reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Origem de fixture', racialIdentity: { origin: 0, nature: 0, source: 'Fixture humana' } })).status()).toBe(200);
    const playerBefore = JSON.stringify(await f.sheet(f.player.request));
    expect((await f.change({ action: 16, avatarMoment: 'Forjado', reason: 'Forjado' }, f.player.request)).status()).toBe(403);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Condição de Avatar (reservada)', { exact: true }) });
    await section.getByText('Condição de Avatar (reservada)', { exact: true }).click();
    await section.getByLabel('Momento da aquisição').fill('AVATAR_PRIVATE_MOMENT');
    await section.getByLabel('Fonte / motivo').fill('AVATAR_PRIVATE_SOURCE');
    await section.getByRole('button', { name: 'Prévia da aquisição de Avatar' }).click();
    await expect(page.getByRole('dialog')).toContainText('Confirmar esta aquisição de Avatar é irreversível.');
    expect((await f.sheet()).sheet!.private!.avatarAcquisition).toBeUndefined();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.avatarAcquisition?.moment).toBe('AVATAR_PRIVATE_MOMENT');
    expect((await f.sheet()).sheet!.private!.levelCap).toBe(6);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(playerBefore);
    await page.reload(); await section.getByText('Condição de Avatar (reservada)', { exact: true }).click();
    await expect(section).toContainText('Condição confirmada. Aquisição irreversível.');
    await expect(section.getByRole('button', { name: 'Prévia da aquisição de Avatar' })).toHaveCount(0);
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Condição de Avatar (reservada)', { exact: true })).toHaveCount(0);
    const exported = await (await f.player.request.get(`${f.path}/export`)).text();
    expect(exported).not.toMatch(/AVATAR_PRIVATE_MOMENT|AVATAR_PRIVATE_SOURCE|avatarAcquisition/);
  } finally { await f.close(); }
});

test('ficha: prévia pura, marco idempotente, dados secretos e comandos maliciosos', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const before = await f.view(); expect((await f.sheet()).sheet).toBeNull();
    const preview = await f.change({ action: 0 }, undefined, true); expect(preview.status()).toBe(200);
    expect((await f.sheet()).sheet).toBeNull(); expect((await f.view()).revision).toBe(before.revision);
    expect((await f.change({ action: 0 }, f.player.request)).status()).toBe(403);
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const original = JSON.stringify((await f.sheet(f.player.request)).sheet);
    const secrets = (await f.sheet()).sheet!.private!.secrets;
    expect((await f.change({ action: 2, secrets: { ...secrets, realRace: 'SHEET_PRIVATE_RACE', nature: 'SHEET_PRIVATE_NATURE', threat: 'SHEET_PRIVATE_NA', energyStock: 2000001 }, reason: 'Fixture reservada' })).status()).toBe(200);
    expect(JSON.stringify((await f.sheet(f.player.request)).sheet)).toBe(original);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Snapshot parcial fictício' })).status()).toBe(200);
    const xp = { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 14, targetId: f.character, sheetChange: { action: 13, reason: 'Fixture XP' } };
    expect((await post(f.gm.request, `${f.path}/commands`, xp)).status()).toBe(200);
    expect((await post(f.gm.request, `${f.path}/commands`, xp)).status()).toBe(200);
    let current = (await f.sheet(f.player.request)).sheet!;
    expect(current.level).toBe(2); expect(current).not.toHaveProperty('experience'); expect(current.currentHp).toBe(23); expect(current.currentEnergy).toBe(17); expect(current.budget.attributes).toBe(180);
    const noMutation = JSON.stringify(current);
    expect((await f.change({ action: 13, reason: 'Somente prévia' }, undefined, true)).status()).toBe(200);
    expect(JSON.stringify((await f.sheet(f.player.request)).sheet)).toBe(noMutation);
    const investments = current.investments.map(a => ({ ...a, investedPoints: a.kind === 0 ? 10 : 0 }));
    expect((await f.change({ action: 3, investments, currentHp: 999 }, f.player.request)).status()).toBe(403);
    expect((await f.change({ action: 3, investments, secrets: { realRace: 'forjado' } }, f.player.request)).status()).toBe(403);
    expect((await f.change({ action: 3, investments, level: 10 }, f.player.request)).status()).toBe(400);
    expect((await f.change({ action: 3, investments: [null] }, f.player.request)).status()).toBe(400);
    expect((await f.change({ action: 3, investments }, f.player.request, true)).status()).toBe(200);
    expect(JSON.stringify((await f.sheet(f.player.request)).sheet)).toBe(noMutation);
    expect((await f.change({ action: 3, investments }, f.player.request)).status()).toBe(200);
    current = (await f.sheet(f.player.request)).sheet!; expect(current.spent.attributes).toBe(70); expect(current.currentHp).toBe(23); expect(current.currentEnergy).toBe(17);
    expect(JSON.stringify(current)).not.toMatch(/SHEET_PRIVATE_|2000001/);
    expect((await f.change({ action: 11, locked: true, reason: 'Fixture de encontro' })).status()).toBe(200);
    expect((await f.change({ action: 3, investments }, f.player.request)).status()).toBe(400);
    expect((await f.change({ action: 13, reason: 'Nível em encontro fictício' })).status()).toBe(200);
    current = (await f.sheet(f.player.request)).sheet!;
    expect(current.level).toBe(3); expect(current.currentHp).toBe(23); expect(current.currentEnergy).toBe(17); expect(current.canEnterEncounter).toBe(false);
    expect((await f.change({ action: 11, locked: false })).status()).toBe(200);
    expect((await f.change({ action: 6, relevantMasteries: ['long-blades', 'bows'], reason: 'Combate fictício' })).status()).toBe(400);
    expect((await f.change({ action: 7, masteryId: 'bows', rank: 1 }, f.player.request)).status()).toBe(400);
    await f.command(16, { masteryRankCosts: [0, 1, 1, 1, 1, 1], reason: 'Custos exclusivos da fixture, não cânone' });
    expect((await f.change({ action: 7, masteryId: 'bows', rank: 1 }, f.player.request)).status()).toBe(200);
    expect((await f.sheet()).sheet!.masteries.find(m => m.groupId === 'bows')).toMatchObject({ rank: 1, experience: 0 });
    expect((await f.sheet()).sheet!.masteries.find(m => m.groupId === 'bows')).not.toHaveProperty('learningPercent');
    expect((await f.change({ action: 6, masteryExperience: 300, relevantMasteries: ['bows'], reason: 'Cliente antigo' })).status()).toBe(400);
    const missing = await f.player.request.get(`${f.path}/characters/${crypto.randomUUID()}`); expect(missing.status()).toBe(404);
    const stable = JSON.stringify((await f.sheet(f.player.request)).sheet);
    await Promise.all(Array.from({ length: 10 }, () => f.player.request.get(`${f.path}/export`)));
    expect(JSON.stringify((await f.sheet(f.player.request)).sheet)).toBe(stable);
  } finally { await f.close(); }
});

test('orçamento N+1: compra de maestria para no limite sem bloquear atributos e perícias', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    await f.command(16, { masteryRankCosts: [0, 1, 1, 1, 1, 1], reason: 'Custos unitários sintéticos' });
    expect((await f.change({ action: 7, masteryId: 'bows', rank: 2 })).status()).toBe(200);
    const saved = (await f.sheet()).sheet!;
    expect(saved.budget.masteries).toBe(2);
    expect(saved.spent.masteries).toBe(2);
    expect((await f.change({ action: 7, masteryId: 'long-blades', rank: 1 })).status()).toBe(400);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const masteryRow = panel.locator('tbody tr').filter({ hasText: 'Maestrias' });
    await expect(masteryRow.locator('td').nth(0)).toHaveText('2');
    await expect(masteryRow.locator('td').nth(1)).toHaveText('2');
    await expect(masteryRow.locator('td').nth(2)).toHaveText('0');
    await expect(panel.getByRole('button', { name: 'Prévia da compra de maestria' })).toBeDisabled();
    await expect(panel.getByLabel('Investimento FOR')).toBeEnabled();
    await expect(panel.getByRole('button', { name: 'Prévia da distribuição' })).toBeEnabled();
  } finally { await f.close(); }
});

test('política histórica não unitária é preservada e bloqueia novas compras até adoção explícita', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const historicalPolicy = [0, 1, 2, 2, 2, 2];
    await f.command(16, { masteryRankCosts: historicalPolicy, reason: 'Política histórica não unitária sintética' });
    const beforeBlockedPurchase = JSON.stringify(await f.view());
    expect((await f.change({ action: 7, masteryId: 'bows', rank: 1 })).status()).toBe(400);
    expect(JSON.stringify(await f.view())).toBe(beforeBlockedPurchase);

    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    await expect(panel.getByRole('alert')).toContainText('política não unitária desta campanha foi preservada');
    await expect(panel.getByRole('alert')).toContainText('[0,1,1,1,1,1]');
    await expect(panel.getByRole('button', { name: 'Prévia da compra de maestria' })).toBeDisabled();
    await expect(panel.getByLabel('Investimento FOR')).toBeEnabled();
    await expect(panel.getByRole('button', { name: 'Prévia da distribuição' })).toBeEnabled();

    // Only an explicit GM campaign command adopts the unit policy; no historical ledger is rewritten.
    await f.command(16, { masteryRankCosts: [0, 1, 1, 1, 1, 1], reason: 'Adoção explícita de um ponto por rank' });
    await page.reload();
    await expect(panel.getByRole('alert')).toHaveCount(0);
    await expect(panel.getByRole('button', { name: 'Prévia da compra de maestria' })).toBeEnabled();
    expect((await f.change({ action: 7, masteryId: 'bows', rank: 1 })).status()).toBe(200);
    expect((await f.sheet()).sheet!.masteries.find(mastery => mastery.groupId === 'bows')?.purchasedPoints).toBe(1);
  } finally { await f.close(); }
});

test('ficha: alocação com confirmação por teclado, hub e revogação sem vazamento', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Fixture parcial' })).status()).toBe(200);
    const page = await f.player.newPage(); const frames: string[] = [];
    page.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(page.getByRole('region', { name: 'Ficha mecânica' })).toBeVisible();
    await page.getByLabel('Investimento FOR', { exact: true }).fill('10');
    const before = JSON.stringify((await f.sheet(f.player.request)).sheet);
    await page.getByRole('button', { name: 'Prévia da distribuição', exact: true }).click();
    await expect(page.getByRole('dialog')).toBeVisible(); await page.keyboard.press('Escape');
    expect(JSON.stringify((await f.sheet(f.player.request)).sheet)).toBe(before);
    await page.getByRole('button', { name: 'Prévia da distribuição', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    expect((await f.sheet(f.player.request)).sheet!.spent.attributes).toBe(70);
    const privateData = (await f.sheet()).sheet!.private!.secrets;
    expect((await f.change({ action: 2, secrets: { ...privateData, realRace: 'LIVE_PRIVATE_RACE', energyStock: 2000001 }, reason: 'Fixture secreta' })).status()).toBe(200);
    expect((await f.change({ action: 13, reason: 'Barreira visível' })).status()).toBe(200);
    await expect.poll(() => frames.join('')).toContain('"level":2');
    expect(frames.join('')).not.toMatch(/LIVE_PRIVATE_RACE|2000001/);
    await expect(page.locator('.resource-summary')).toContainText('23'); await expect(page.locator('.resource-summary')).toContainText('17');
    await page.screenshot({ path: '../../.tools/phase02-sheet.png', fullPage: true });
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.screenshot({ path: '../../.tools/phase02-sheet-mobile.png', fullPage: true });
    await f.command(4, { targetId: f.character, userId: f.actor.id });
    await expect(page.getByRole('region', { name: 'Ficha mecânica' })).toHaveCount(0);
    expect((await f.sheet(f.player.request)).sheet).toBeNull();
    await page.reload(); await expect(page.getByRole('heading', { name: 'Ficha mecânica anônima', exact: true })).toBeVisible();
    await expect(page.getByRole('region', { name: 'Ficha mecânica' })).toHaveCount(0);
    expect((await f.change({ action: 3, investments: [] }, f.player.request, true)).status()).toBe(403);
  } finally { await f.close(); }
});

test('ficha: catálogo tipado, pré-requisitos, grupos individuais e aquisição sem custo fictício', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const node = (id: string, prerequisites: string[]) => ({ id, name: id, category: 'Fixture', cost: 1, minimumLevel: 1, prerequisites, description: 'Dado sintético, não cânone', source: 'fixture de teste', version: 'test-1', public: true, verified: true });
    const cycle = await post(f.gm.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 15, talentCatalog: [node('a', ['b']), node('b', ['a'])], reason: 'Teste de ciclo' });
    expect(cycle.status()).toBe(400);
    const leakingDependency = await post(f.gm.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 15,
      talentCatalog: [node('public-node', ['HIDDEN_DEPENDENCY']), { ...node('HIDDEN_DEPENDENCY', []), public: false }], reason: 'Verificar referência reservada' });
    expect(leakingDependency.status()).toBe(400);
    await f.command(15, { talentCatalog: [node('fixture-a', []), node('fixture-b', ['fixture-a']), { ...node('PRIVATE_TALENT', []), public: false }], reason: 'Fixtures verificadas para teste apenas' });
    expect((await f.change({ action: 9, talentId: 'fixture-b' }, f.player.request)).status()).toBe(400);
    expect((await f.change({ action: 9, talentId: 'fixture-a' }, f.player.request)).status()).toBe(200);
    expect((await f.change({ action: 9, talentId: 'fixture-b' }, f.player.request)).status()).toBe(200);
    expect((await f.change({ action: 9, talentId: 'PRIVATE_TALENT' }, f.player.request)).status()).toBe(400);
    const playerData = await (await f.player.request.get(f.path)).text(); expect(playerData).not.toContain('PRIVATE_TALENT');
    expect((await f.sheet()).sheet!.spent.talents).toBe(2);
    await f.command(17, { masteryCatalog: [1, 2].map(n => ({ id: `fixture-individual-${n}`, name: `Manifestação individual sintética ${n}`, conventional: false, shared: false, source: 'fixture apenas', public: true })), reason: 'Grupos de teste' });
    for (const id of ['fixture-individual-1', 'fixture-individual-2']) expect((await f.change({ action: 8, masteryId: id, rank: 1, reason: 'Treino sintético' })).status()).toBe(200);
    expect((await f.sheet()).sheet!.masteries.map(m => m.rank)).toEqual([1, 1]);
    expect((await f.change({ action: 10 }, f.player.request)).status()).toBe(400);
    expect((await f.change({ action: 11, locked: true })).status()).toBe(400);
    expect((await f.change({ action: 11, locked: true, reason: 'Ressalva explícita do mestre para fixture' })).status()).toBe(200);
    expect((await f.sheet()).sheet!.canEnterEncounter).toBe(true);
    const unknown = await post(f.player.request, `/api/campaigns/${crypto.randomUUID()}/sheet-preview`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 14, targetId: f.character, sheetChange: { action: 3 } });
    expect(unknown.status()).toBe(404);
  } finally { await f.close(); }
});

test('Aceitação: escolhas fixas reservadas e orçamento preservado', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Fixture', racialIdentity: { origin: 1, nature: 2, stage: 2, source: 'Fixture' } })).status()).toBe(200);
    expect((await f.change({ action: 15, reason: 'Fixture', ascensionUsage: { spentRounds: 4 } })).status()).toBe(200);
    const playerBefore = JSON.stringify(await f.sheet(f.player.request));
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Identidade racial (reservada)', { exact: true }) });
    await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await section.getByLabel('Capacidade 1', { exact: true }).fill('Hartowanie');
    await section.getByLabel('Fonte da capacidade 1', { exact: true }).fill('ACCEPTANCE_PRIVATE_SOURCE');
    await section.getByLabel('Referência fixa 1', { exact: true }).fill('200');
    await section.getByLabel('Capacidade 2', { exact: true }).fill('Odbicie');
    await section.getByLabel('Fonte da capacidade 2', { exact: true }).fill('Catálogo §6');
    await section.getByLabel('Referência variável 2', { exact: true }).check();
    await section.getByLabel('Motivo da evolução racial').fill('Aceitação confirmada');
    const button = section.getByRole('button', { name: 'Prévia da evolução para Aceitação' });
    await button.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Coexistência → Aceitação');
    await expect(dialog).toContainText('Hartowanie'); await expect(dialog).toContainText('Referência variável, até 500 por utilização');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas restantes$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('6');
    expect((await f.sheet()).sheet!.private!.acceptanceCapacities).toBeUndefined();
    await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    await button.click(); await expect(dialog).toBeVisible();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.racialIdentity!.stage).toBe(3);
    const saved = (await f.sheet()).sheet!;
    expect(saved.private!.acceptanceCapacities).toEqual([
      { name: 'Hartowanie', source: 'ACCEPTANCE_PRIVATE_SOURCE', fixedReferenceCost: 200, variableReference: false },
      { name: 'Odbicie', source: 'Catálogo §6', fixedReferenceCost: null, variableReference: true },
    ]);
    expect(saved.private!.ascensionUsage).toEqual({ spentRounds: 4 });
    expect(saved.currentHp).toBe(23); expect(saved.currentEnergy).toBe(17);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(playerBefore);
    await page.reload(); await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await expect(section).toContainText('Hartowanie'); await expect(button).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/acceptanceCapacities|ACCEPTANCE_PRIVATE_SOURCE/);
  } finally { await f.close(); }
});

test('Assimilação: evolução irreversível, orçamento ilimitado e histórico reservado', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Fixture', racialIdentity: { origin: 1, nature: 1, stage: 2, source: 'Fixture' } })).status()).toBe(200);
    expect((await f.change({ action: 15, reason: 'Fixture', ascensionUsage: { spentRounds: 4 } })).status()).toBe(200);
    const choices = [{ name: 'Capacidade de teste', source: 'ASSIMILATION_PRIVATE_SOURCE', fixedReferenceCost: 200, variableReference: false }];
    expect((await f.change({ action: 17, targetHybridStage: 3, reason: 'Fixture', acceptanceCapacities: choices })).status()).toBe(200);
    expect((await f.change({ action: 18, reason: 'Fixture' })).status()).toBe(200);
    const advance = { action: 17, targetHybridStage: 4, reason: 'Assimilação confirmada' };
    expect((await f.change(advance, f.player.request)).status()).toBe(403);
    const playerBefore = JSON.stringify(await f.sheet(f.player.request));
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    const section = panel.locator('details').filter({ has: page.getByText('Identidade racial (reservada)', { exact: true }) });
    await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await section.getByLabel('Motivo da evolução racial').fill(advance.reason);
    const button = section.getByRole('button', { name: 'Prévia da evolução para Assimilação' });
    await button.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Aceitação → Assimilação');
    await expect(dialog).toContainText('Confirmar a Assimilação é irreversível.');
    await expect(dialog).toContainText('Assimilação: sem limite de rodadas. Forma permanente.');
    await expect(dialog.locator('dt').filter({ hasText: /^Rodadas gastas antes da Assimilação$/ }).locator('xpath=following-sibling::dd[1]')).toHaveText('4');
    expect((await f.sheet()).sheet!.private!.racialIdentity!.stage).toBe(3);
    await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    await button.click(); await expect(dialog).toBeVisible();
    await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet()).sheet!.private!.racialIdentity!.stage).toBe(4);
    const saved = (await f.sheet()).sheet!;
    expect(saved.private!.assimilationHistory!.previousUsage).toEqual({ spentRounds: 4 });
    expect(saved.private!.ascensionUsage).toBeUndefined();
    expect(saved.private!.conventionalAscensionActive).toBeUndefined();
    expect(saved.private!.acceptanceCapacities).toEqual(choices);
    expect(saved.currentHp).toBe(23); expect(saved.currentEnergy).toBe(17);
    expect(JSON.stringify(await f.sheet(f.player.request))).toBe(playerBefore);
    expect((await f.change(advance)).status()).toBe(400);
    expect((await f.change({ ...advance, targetHybridStage: 3, acceptanceCapacities: [] })).status()).toBe(400);
    await page.reload(); await section.getByText('Identidade racial (reservada)', { exact: true }).click();
    await expect(section).toContainText('Histórico das escolhas da Aceitação');
    await expect(button).toHaveCount(0);
    await panel.getByText('Orçamento de Ascensão (reservado)', { exact: true }).click();
    await expect(panel).toContainText('Assimilação: sem limite de rodadas. Forma permanente.');
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/assimilationHistory|ASSIMILATION_PRIVATE_SOURCE/);
  } finally { await f.close(); }
});

test('revelação: condição e aspecto independentes, confirmação, hub, exportação e ocultação', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const secrets = (await f.sheet()).sheet!.private!.secrets;
    expect((await f.change({ action: 2, secrets: { ...secrets, avatarAspect: 'DISCLOSURE_PRIVATE_ASPECT', realRace: 'DISCLOSURE_PRIVATE_RACE' }, reason: 'Fixture' })).status()).toBe(200);
    expect((await f.change({ action: 14, reason: 'Fixture', racialIdentity: { origin: 0, nature: 0, stage: null, source: 'DISCLOSURE_PRIVATE_SOURCE' } })).status()).toBe(200);
    expect((await f.change({ action: 16, avatarMoment: 'Nascimento (fixture)', reason: 'Fixture' })).status()).toBe(200);
    expect((await f.change({ action: 19, disclosure: 8, reason: 'Forjado' }, f.player.request)).status()).toBe(403);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const playerPage = await f.player.newPage(); await playerPage.goto(`/#campaign/${f.id}/character/${f.character}`);
    const section = page.locator('details').filter({ has: page.getByText('Revelação de informações reservadas', { exact: true }) }).last();
    await section.getByText('Revelação de informações reservadas', { exact: true }).click();
    await section.getByLabel('Condição de Avatar', { exact: true }).check();
    await section.getByLabel('Motivo da revelação ou ocultação').fill('Revelação de fixture');
    await section.getByRole('button', { name: 'Prévia de visibilidade' }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog.getByRole('region', { name: 'Prévia dos campos revelados' })).toContainText('Condição de Avatar');
    expect((await f.sheet(f.player.request)).sheet!.disclosed).toBeUndefined();
    await dialog.getByRole('button', { name: 'Confirmar ficha' }).click();
    await expect(dialog).toHaveCount(0);
    await expect.poll(async () => (await f.sheet(f.player.request)).sheet!.disclosed).toEqual({ avatar: true });
    await expect(playerPage.getByRole('region', { name: 'Informações reveladas' })).toContainText('Condição de Avatar');
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/DISCLOSURE_PRIVATE_/);
    expect((await f.change({ action: 19, disclosure: 16, reason: 'Apenas aspecto' })).status()).toBe(200);
    await expect(playerPage.getByRole('region', { name: 'Informações reveladas' })).toContainText('DISCLOSURE_PRIVATE_ASPECT');
    expect((await f.sheet(f.player.request)).sheet!.disclosed).toEqual({ avatarAspect: 'DISCLOSURE_PRIVATE_ASPECT' });
    await playerPage.reload(); await expect(playerPage.getByRole('region', { name: 'Informações reveladas' })).toContainText('DISCLOSURE_PRIVATE_ASPECT');
    expect((await f.change({ action: 19, disclosure: 0, reason: 'Ocultar' })).status()).toBe(200);
    await expect(playerPage.getByRole('region', { name: 'Informações reveladas' })).toHaveCount(0);
    expect(await (await f.player.request.get(`${f.path}/export`)).text()).not.toMatch(/DISCLOSURE_PRIVATE_/);
    expect((await f.sheet()).sheet!.private!.avatarAcquisition).toBeTruthy();
  } finally { await f.close(); }
});


test('L11: talentos exigem dry-run e confirmação sem adquirir automaticamente', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`);
    await page.getByRole('button', { name: 'Administração', exact: true }).click();
    await page.getByText('Importar talentos verificados', { exact: true }).click();
    const talent = { id: 'synthetic-l11-talent', name: 'Fixture L11', category: 'fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture sintética', version: 'v1', verified: true, public: true };
    await page.getByLabel('Catálogo de talentos em JSON').fill(JSON.stringify([talent]));
    await page.getByLabel('Fonte / motivo da importação', { exact: true }).fill('Fixture L11');
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: 'Validar e importar talentos', exact: true }).click();
    await expect(page.getByRole('region', { name: 'Diagnóstico de talentos' })).toContainText('Novo registro');
    await expect(page.getByRole('dialog')).toBeVisible();
    expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: 'Confirmar talentos', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    const response = await f.gm.request.get(f.path); const saved = await response.json() as { talentCatalog: { id: string }[] };
    expect(saved.talentCatalog.some(t => t.id === talent.id)).toBe(true);
    expect((await f.sheet()).sheet).toBeNull();
  } finally { await f.close(); }
});


test('L11-QA: Public e Verified não autorizam executor novo e API exige decisão GM', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const node = { id: 'qa-potential', version: 'v1', name: 'Fixture QA', category: 'fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture sintética', verified: true, public: true, effects: [{ kind: 1, description: 'Fixture', value: 1.5 }] };
    await f.command(15, { talentCatalog: [node], reason: 'Publicação de descrição sintética' });
    const before = JSON.stringify(await f.view());
    const denied = await f.change({ action: 9, talentId: node.id }, f.player.request);
    expect(denied.status()).toBe(400); expect((await denied.json()).error).toBe('talent_executor_authorization_required');
    const fields = { talentPin: { id: node.id, version: node.version }, reason: 'Fixture autorizada pelo GM' };
    expect((await post(f.player.request, f.path + '/commands', { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 23, ...fields })).status()).toBe(403);
    expect((await post(f.gm.request, f.path + '/commands', { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 15, talentCatalog: [node], reason: 'Forjado', talentExecutorAuthorizations: [] })).status()).toBe(400);
    expect(JSON.stringify(await f.view())).toBe(before);
    await f.command(23, fields);
    expect((await f.change({ action: 9, talentId: node.id }, f.player.request)).status()).toBe(200);
    const acquired = JSON.stringify((await f.sheet()).sheet!.talents);
    await f.command(15, { talentCatalog: [{ ...node, version: 'v2', cost: 2 }], reason: 'Seleção explícita v2' });
    expect(JSON.stringify((await f.sheet()).sheet!.talents)).toBe(acquired);
    expect((await f.sheet()).sheet!.talents[0].version).toBe('v1');
    const projected = await (await f.player.request.get(f.path)).json() as Record<string, unknown>;
    expect(projected).not.toHaveProperty('talentRevisionHistory'); expect(projected).not.toHaveProperty('talentExecutorAuthorizations');
    await f.command(15, { talentCatalog: [{ ...node, version: 'private-v3', public: false }], reason: 'Fixture reservada' });
    const hidden = await f.change({ action: 9, talentId: node.id }, f.player.request);
    expect(hidden.status()).toBe(400); expect((await hidden.json()).error).toBe('talent_unavailable');
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Administração', exact: true }).click();
    await page.getByText('Importar talentos verificados', { exact: true }).click();
    await page.getByLabel('Fonte / motivo da importação', { exact: true }).fill('Fixture QA');
    await page.getByRole('button', { name: 'Validar e importar talentos', exact: true }).click();
    await expect(page.getByRole('region', { name: 'Diagnóstico de talentos' })).toContainText('Visibilidade:');
    await expect(page.getByRole('region', { name: 'Diagnóstico de talentos' })).toContainText('Elegibilidade/conhecimento:');
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
  } finally { await f.close(); }
});

test('ficha: XP de maestria arquivado, concessão de progresso fechada e rank narrativo com prévia', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    const panel = page.getByRole('region', { name: 'Ficha mecânica', exact: true });
    await panel.getByText('Aprendizagem e treinamento narrativo', { exact: true }).click();
    await expect(panel.getByText('O XP antigo está arquivado', { exact: false })).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Prévia de aprendizagem' })).toHaveCount(0);
    const form = panel.locator('form').filter({ has: page.getByRole('button', { name: 'Prévia da concessão narrativa' }) });
    const grant = async (rank: string, expected: string) => {
      await form.getByLabel('Grupo para concessão narrativa').selectOption('bows');
      await form.getByLabel('Novo rank').fill(rank); await form.getByLabel('Motivo do treinamento').fill('Treino fictício');
      await form.getByRole('button', { name: 'Prévia da concessão narrativa' }).click();
      await expect(page.getByRole('region', { name: 'Prévia das maestrias' })).toHaveText(expected);
      await page.getByRole('button', { name: 'Confirmar ficha', exact: true }).click();
      await expect(page.getByRole('dialog')).toHaveCount(0);
      if (!await form.isVisible()) await panel.getByText('Aprendizagem e treinamento narrativo', { exact: true }).click();
    };
    await grant('1', 'Arcos: sem registro → rank 1, progresso 0,00%');
    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByText('Arcos: rank 1, progresso 0,00%', { exact: true })).toBeVisible();
    await expect(player.getByText('Aprendizagem e treinamento narrativo')).toHaveCount(0);
    await grant('5', 'Arcos: rank 1, progresso 0,00% → rank 5, MAX');
    await expect(player.getByText('Arcos: rank 5, MAX', { exact: true })).toBeVisible();
    expect((await f.change({ action: 6, relevantMasteries: ['bows'] }, f.player.request)).status()).toBe(403);
    expect((await f.change({ action: 6, relevantMasteries: ['bows'], reason: 'Ainda fechado' })).status()).toBe(400);
  } finally { await f.close(); }
});

// D09-180: o mestre vê o ápice sem ativar nada. A ficha, a revisão e o histórico ficam idênticos.
test('Ressurgimento: prévia do ápice é só leitura, exige seis pesos e confirmação, e some quando a ficha muda', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.change({ action: 0 })).status()).toBe(200);
    expect((await f.change({ action: 12, currentHp: 23, currentEnergy: 17, reason: 'Saldo parcial sintético' })).status()).toBe(200);
    const url = `${f.path}/characters/${f.character}/resurgence-peak-reading`;
    const body = async (extra: Record<string, unknown> = {}) => ({ expectedRevision: (await f.view()).revision, neverUsedInCampaign: true, weights: [3, 1, 0, 0, 0, 0].map((weight, kind) => ({ kind, weight })), ...extra });
    // Jogador que controla a ficha e estranho recebem a mesma resposta de inexistente.
    for (const who of [f.player, f.other]) expect((await post(who.request, url, await body())).status()).toBe(404);
    for (const missing of ['expectedRevision', 'neverUsedInCampaign', 'weights']) {
      const sent: Record<string, unknown> = await body(); delete sent[missing];
      expect((await post(f.gm.request, url, sent)).status(), missing).toBe(400);
    }
    expect((await post(f.gm.request, url, await body({ weights: [0, 1, 2, 3, 4, 5].map(kind => kind === 2 ? { kind } : { kind, weight: 1 }) }))).status()).toBe(400);

    const page = await f.gm.newPage(); await page.goto(`/#campaign/${f.id}/character/${f.character}`);
    await page.getByText('Ressurgimento Instintivo (reservado)', { exact: true }).click();
    const panel = page.getByRole('region', { name: 'Prévia do ápice', exact: true });
    const read = panel.getByRole('button', { name: 'Calcular prévia do ápice' });
    const result = panel.getByRole('region', { name: 'Resultado do ápice' });
    const names = ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON'];
    for (const [index, name] of names.entries()) { await expect(panel.getByLabel(`Peso de ${name}`)).toHaveValue(''); if (index < 5) await panel.getByLabel(`Peso de ${name}`).fill(index === 0 ? '3' : index === 1 ? '1' : '0'); }
    await panel.getByLabel(/nunca usou o Ressurgimento/).check(); await expect(read).toBeDisabled();
    await panel.getByLabel('Peso de VON').fill('0'); await expect(read).toBeEnabled();
    await panel.getByLabel(/nunca usou o Ressurgimento/).uncheck(); await expect(read).toBeDisabled();
    await panel.getByLabel(/nunca usou o Ressurgimento/).check();
    await read.click(); await expect(panel.getByRole('alert')).toContainText('híbridos demoníacos ou divinos'); await expect(result).toHaveCount(0);

    expect((await f.change({ action: 14, racialIdentity: { origin: 1, nature: 1, stage: 2, source: 'Fixture' }, reason: 'Fixture' })).status()).toBe(200);
    // Saúde ainda não registrada: recusa com o motivo, sem supor que está tudo bem.
    expect((await (await post(f.gm.request, url, await body())).json() as { error: string }).error).toBe('resurgence_peak_health_not_confirmed');
    expect((await f.change({ action: 2, secrets: { ...(await f.sheet()).sheet!.private!.secrets, energyStock: 10001 }, reason: 'Fixture' })).status()).toBe(200);
    await f.command(18, { targetId: f.character, resourceChange: { action: 0, configuration: { controlOverride: 1, policies: [] }, reason: 'Fixture' } });
    await page.reload(); await page.getByText('Ressurgimento Instintivo (reservado)', { exact: true }).click();
    for (const [index, name] of names.entries()) await panel.getByLabel(`Peso de ${name}`).fill(index === 0 ? '3' : index === 1 ? '1' : '0');
    await panel.getByLabel(/nunca usou o Ressurgimento/).check();
    // Visão completa do mestre (com revisão, HP, Energy e relógio) e registro de eventos, antes e depois.
    const everything = async () => { const audit = await f.gm.request.get(`${f.path}/audit`); expect(audit.status()).toBe(200); return JSON.stringify([await f.view(), await audit.json()]); };
    const before = await everything();
    await read.click();
    await expect(result.getByRole('status')).toHaveText(/^Nível 1 para nível temporário 6 \(Marcial\).*Nada foi ativado\.$/);
    await expect(result.getByRole('row')).toHaveCount(7);
    await expect(result.getByRole('list', { name: 'O que a prévia não cobre' })).toContainText('A ativação continua bloqueada');
    await expect(result).not.toContainText('Pendência sem descrição');
    await panel.screenshot({ path: '../../.tools/resurgence-peak.png' });
    expect(await everything()).toBe(before);
    // Mudar um peso ou a ficha apaga o resultado, que já não descreve o que está na tela.
    await panel.getByLabel('Peso de INT').fill('2'); await expect(result).toHaveCount(0);
    await read.click(); await expect(result).toBeVisible();
    expect((await f.change({ action: 2, secrets: { ...(await f.sheet()).sheet!.private!.secrets, energyStock: 10002 }, reason: 'Mudança depois da prévia' })).status()).toBe(200);
    await expect(result).toHaveCount(0);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);

    const player = await f.player.newPage(); await player.goto(`/#campaign/${f.id}/character/${f.character}`);
    await expect(player.getByRole('region', { name: 'Ficha mecânica', exact: true })).toBeVisible();
    await expect(player.getByText('Prévia do ápice')).toHaveCount(0);
  } finally { await f.close(); }
});
