import { test, expect, type Browser, type Page } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL sintético.');
type Neurology = { attempts: number; injuryId: string | null; cooldownUntil: number | null; lastAttempt: { riskPercent: number; injured: boolean } };
async function fixture(browser: Browser) {
  const gm = await browser.newContext(); const owner = await browser.newContext(); const third = await browser.newContext();
  await login(gm.request); const actor = await login(owner.request, 'a@dualidade.test'); const spectator = await login(third.request, 'b@dualidade.test');
  const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `L08 sintética ${crypto.randomUUID()}` });
  expect(created.status()).toBe(200); const id = (await created.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => await (await request.get(path)).json() as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(response.status(), await response.text()).toBe(200); return response.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  for (const [context, user] of [[owner, actor], [third, spectator]] as const) {
    const invite = await command(9, { email: user.email });
    expect((await post(context.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  }
  const a = (await command(0, { name: 'Portador sintético', campaignVisible: true })).createdId;
  const b = (await command(0, { name: 'Observador sintético', campaignVisible: true })).createdId;
  await command(2, { targetId: a, userId: actor.id }); await command(2, { targetId: b, userId: spectator.id });
  for (const targetId of [a, b]) {
    await command(14, { targetId, sheetChange: { action: 0 } });
    await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100000 }, reason: 'Fixture' } });
    await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 4000, reason: 'Fixture' } });
    await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1, policies: [
      { id: 'release-pay', name: 'Liberação sintética', version: '1', category: 3, referenceCost: 20, knownToController: true, surchargeApplies: false, ignoreLimit: true, source: 'Fixture' },
      { id: 'impose-pay', name: 'Imposição sintética', version: '1', category: 0, manifestationId: 'impose', referenceCost: 20, knownToController: true, surchargeApplies: false, ignoreLimit: true, source: 'Fixture' },
    ] }, reason: 'Fixture' } });
  }
  await command(17, { masteryCatalog: [{ id: 'regen-mastery', name: 'Regeneração sintética', conventional: false, public: true, source: 'Fixture' }], reason: 'Fixture' });
  await command(14, { targetId: a, sheetChange: { action: 8, masteryId: 'regen-mastery', rank: 5, reason: 'Fixture' } });
  await command(14, { targetId: a, sheetChange: { action: 14, racialIdentity: { origin: 2, nature: 1, source: 'L08_RESERVED_IDENTITY' }, reason: 'Fixture' } });
  const asset = async (assetChange: Record<string, unknown>) => command(19, { assetChange: { ...assetChange, reason: 'Fixture L08' } });
  for (const soul of [{ id: 'own-soul', name: 'Alma própria', characterId: a }, { id: 'relic-soul', name: 'Alma da Relíquia' }]) await asset({ action: 1, soul });
  for (const [techniqueId, soulId] of [['own', 'own-soul'], ['relic-tech', 'relic-soul']]) {
    await asset({ action: 2, technique: { id: techniqueId, name: techniqueId, concept: 'Fixture', description: '', limitations: '', visibility: 1 } });
    await asset({ action: 3, techniqueId, soulId });
  }
  await asset({ action: 4, relic: { id: 'relic', name: 'Relíquia sintética L08', originalSoulId: 'relic-soul', personality: '', history: '', innerWorld: '', form: 'Fixture', integrity: 100, maximumIntegrity: 100, visibility: 1 } });
  await asset({ action: 5, id: 'bond', relicId: 'relic', characterId: a, consent: true });
  const base = { version: '1', publicDescription: 'Fixture sintética', mechanics: 'Fixture', source: 'Fixture', verified: true, visibility: 1,
    access: { requirements: [], eligible: true, known: true }, activation: { kind: 0, actionCost: 'movement' }, targeting: { targets: 'self' }, duration: { unit: 'manual' }, effects: [], maintenancePolicyIds: [] };
  await asset({ action: 0, catalog: { manifestations: [
    { ...base, id: 'release', name: 'Liberação revelada L08', category: 7, origin: { entityKind: 2, techniqueId: 'relic-tech', relicId: 'relic' }, access: { requirements: [], eligible: true, known: false }, energyPolicyIds: ['release-pay'] },
    { ...base, id: 'L08_UNKNOWN_MANIFESTATION', name: 'L08_UNKNOWN_MANIFESTATION', category: 5, origin: { entityKind: 2, techniqueId: 'relic-tech', relicId: 'relic' }, access: { requirements: [], eligible: true, known: false }, energyPolicyIds: [] },
    { ...base, id: 'impose', name: 'Imposição própria L08', category: 6, origin: { entityKind: 0, techniqueId: 'own' }, energyPolicyIds: ['impose-pay'] },
    { ...base, id: 'regen', name: 'Regeneração sintética', category: 2, origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'regen-mastery', eligible: true, known: true },
      activation: { kind: 0, actionCost: 'bonus' }, targeting: { targets: 'self', resolution: 4, regeneration: true }, duration: { unit: 'event' }, energyPolicyIds: [] },
  ] } });
  await command(20, { combatChange: { action: 0, name: 'Encontro L08', reason: 'Fixture', profiles: [a, b].map((characterId, i) => ({ characterId,
    position: { x: i }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', attacks: [{ id: 'hit', name: 'Golpe sintético', source: 'Fixture', version: '1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 1 }], knownToController: true }], ...(i === 0 ? { regeneration: { id: 'regen', version: '1' } } : {}) })) } });
  await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [a, b].sort().map(characterId => ({ sides: 20, value: characterId === a ? 20 : 1 })) } });
  const sheet = (mesa: Mesa) => mesa.characters.find(c => c.id === a)!.sheet!;
  const neurology = (mesa: Mesa) => (sheet(mesa).resources!.private as unknown as { imposition?: Neurology }).imposition;
  const inventory = async (page: Page) => { await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await page.getByRole('button', { name: 'Técnicas e Relíquias', exact: true }).click(); };
  async function table(action: number) {
    const input = { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 22, tableChange: { action, reason: 'Fixture L08' } };
    const preview = await post(gm.request, `${path}/table-preview`, input); expect(preview.status(), await preview.text()).toBe(200);
    const response = await post(gm.request, `${path}/commands`, { ...input, tableChange: { ...input.tableChange, approval: (await preview.json() as { approval: string }).approval } });
    expect(response.status(), await response.text()).toBe(200);
  }
  return { gm, owner, third, actor, id, path, a, b, view, command, asset, sheet, neurology, inventory, table,
    reveal: () => asset({ action: 37, id: 'bond', definitionId: 'release', definitionVersion: '1' }),
    endTurn: (actorId: string) => command(20, { combatChange: { action: 4, actorId, reason: 'Fixture' } }),
    close: () => Promise.allSettled([gm.close(), owner.close(), third.close()]) };
}

test('L08: revelação, Liberação por movimento, cancelamento, replay, consentimento e reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); const other = await f.third.newPage(); const frames: string[] = [];
    other.on('websocket', socket => socket.on('framereceived', frame => frames.push(String(frame.payload))));
    await f.inventory(page); await f.inventory(other);
    await expect(page.getByRole('button', { name: 'Prévia: Liberar Liberação revelada L08', exact: true })).toHaveCount(0);
    await f.reveal(); const liberate = page.getByRole('button', { name: 'Prévia: Liberar Liberação revelada L08', exact: true }); await expect(liberate).toBeVisible();
    await expect(other.getByRole('heading', { name: 'Relíquia sintética L08', exact: true })).toHaveCount(0);
    const before = JSON.stringify(await f.view()); await liberate.click(); await expect(page.getByRole('dialog')).toContainText('saldo 4000 → 3980');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    let sent: Record<string, unknown> | undefined; page.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as Record<string, unknown>; });
    await liberate.click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click();
    const end = page.getByRole('button', { name: 'Prévia: encerrar Liberação sem custo', exact: true }); await expect(end).toBeVisible();
    expect((await post(f.owner.request, `${f.path}/commands`, sent)).status()).toBe(200);
    const active = await f.view(); expect(active.encounters![0].turn).toMatchObject({ mainAvailable: true, bonusAvailable: true, movementRemaining: 0 }); expect(f.sheet(active).currentEnergy).toBe(3980);
    expect((await post(f.owner.request, `${f.path}/commands`, { ...sent, commandId: crypto.randomUUID() })).status()).toBe(409);
    await f.asset({ action: 7, id: 'bond', consent: false }); await expect(end).toBeVisible();
    await page.reload(); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await page.getByRole('button', { name: 'Técnicas e Relíquias', exact: true }).click();
    await end.click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect(end).toHaveCount(0);
    expect(f.sheet(await f.view()).currentEnergy).toBe(3980); expect((await f.view()).encounters![0].turn!.bonusAvailable).toBe(true);
    for (const content of [JSON.stringify(await f.view(f.third.request)), await (await f.third.request.get(`${f.path}/export`)).text(), frames.join('')]) expect(content).not.toMatch(/Liberação revelada L08|L08_UNKNOWN_MANIFESTATION|L08_RESERVED|randomCursor|"seed"/);
    expect(JSON.stringify(await f.view(f.owner.request))).not.toContain('L08_UNKNOWN_MANIFESTATION');
    await f.asset({ action: 6, id: 'bond' }); await f.asset({ action: 5, id: 'new-bond', relicId: 'relic', characterId: f.a, consent: true });
    expect((await f.view(f.owner.request)).assets!.definitions.some(d => d.id === 'release')).toBe(false);
  } finally { await f.close(); }
});

test('L08: Imposição sem antecipação, sucesso, recuperação cerebral deliberada e lesão com fim normal do turno', async ({ browser }) => {
  test.setTimeout(40000); const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); await f.inventory(page);
    const impose = page.getByRole('button', { name: 'Prévia: Impor Imposição própria L08', exact: true }); await expect(impose).toBeVisible();
    const before = JSON.stringify(await f.view()); await impose.click(); await expect(page.getByRole('dialog')).toContainText('nenhuma rolagem foi antecipada');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await impose.click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect(page.getByRole('dialog')).toHaveCount(0);
    let state = await f.view(); expect(f.neurology(state)!.attempts).toBe(1); expect(f.neurology(state)!.lastAttempt.injured).toBe(false); expect(state.encounters![0].turn).toMatchObject({ mainAvailable: true, bonusAvailable: true, movementRemaining: 0 });
    async function recover() {
      await page.getByRole('button', { name: 'Combate', exact: true }).click();
      const form = page.getByRole('form', { name: 'Regeneração deliberada', exact: true }); await expect(form.getByLabel('Recuperação cerebral especializada', { exact: true })).toBeVisible();
      await form.getByLabel('HP solicitado', { exact: true }).fill('0'); await form.getByLabel('Recuperação cerebral especializada', { exact: true }).check();
      const initial = await f.view(); const old = f.neurology(initial)!;
      const resource = f.sheet(initial).resources!;
      const overloads = (resource.private as unknown as { manifestationOverloads: { manifestationId: string; accumulations: number }[] }).manifestationOverloads;
      const fee = Math.ceil(200 * (1 + .25 * (overloads.find(o => o.manifestationId === 'regen')?.accumulations ?? 0)) / resource.control);
      await form.getByRole('button', { name: 'Revisar regeneração deliberada', exact: true }).click(); await expect(page.getByRole('dialog')).toContainText('Energy conhecida: ' + fee);
      await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(JSON.stringify(initial));
      let sent: unknown; page.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as unknown; });
      await form.getByRole('button', { name: 'Revisar regeneração deliberada', exact: true }).click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
      await expect(form.getByLabel('Recuperação cerebral especializada', { exact: true })).toHaveCount(0);
      expect((await post(f.owner.request, `${f.path}/commands`, sent)).status()).toBe(200);
      const after = await f.view(); expect(f.neurology(after)).toMatchObject({ attempts: old.attempts, injuryId: null, cooldownUntil: null, lastAttempt: old.lastAttempt });
      expect(f.sheet(after).currentHp).toBe(f.sheet(initial).currentHp); expect(f.sheet(after).currentEnergy).toBe(f.sheet(initial).currentEnergy - fee); expect(after.encounters![0].turn!.bonusAvailable).toBe(false);
    }
    let injured = false;
    for (let attempt = 1; attempt <= 7; attempt++) {
      state = await f.view(); const status = f.neurology(state)!;
      if (status.lastAttempt.injured) {
        injured = true; expect(status.attempts).toBe(attempt); expect(state.encounters![0].activeCharacterId).toBe(f.b);
        expect(state.assets!.instances.filter(i => i.definitionId === 'impose' && i.status === 0)).toHaveLength(0);
        await f.endTurn(f.b); await recover(); break;
      }
      const root = state.assets!.instances.find(i => i.definitionId === 'impose' && i.status === 0)!;
      await f.asset({ action: 21, id: root.id }); await recover(); await f.endTurn(f.a); await f.endTurn(f.b);
      if (attempt < 7) {
        await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await page.getByRole('button', { name: 'Técnicas e Relíquias', exact: true }).click();
        await impose.click(); await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect(page.getByRole('dialog')).toHaveCount(0);
      }
    }
    expect(injured, 'A sétima tentativa é 100%; nenhuma semente ou resultado foi enviado pelo cliente.').toBe(true);
    const own = JSON.stringify(await f.view(f.owner.request)); const other = JSON.stringify(await f.view(f.third.request));
    expect(own).not.toMatch(/riskPercent|percentile|lastAttempt|randomCursor|L08_RESERVED/); expect(other).not.toMatch(/Imposição própria L08|riskPercent|percentile|lastAttempt|L08_RESERVED/);
  } finally { await f.close(); }
});

// D09-105: a avaliação da técnica particular é leitura do mestre, à parte de tudo que o jogo executa.
test('D09-105: o mestre avalia uma técnica particular e nenhum jogador recebe a avaliação', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await f.inventory(page);
    const before = await f.view();
    await page.getByText('Avaliar técnica particular', { exact: true }).click();
    const box = page.locator('details', { hasText: 'Avaliar técnica particular' });
    await box.locator('select[name="technique"]').selectOption('own');
    await box.getByLabel('Fonte da avaliação').fill('L08_RESERVED_LEITURA'); await box.locator("input[name=\"reason\"]").fill('Fixture');
    await box.getByRole('button', { name: 'Prévia da avaliação' }).click();
    await expect(page.getByText('Avalie pelo menos um item.')).toBeVisible();
    await box.getByLabel('Quanto contribui em Ataque').selectOption({ label: 'É o ponto central' }); await box.getByLabel('Quanto contribui em Energy').selectOption({ label: 'Não contribui' });
    await box.getByLabel('Observação sobre Ataque (opcional)').fill('Só de perto');
    await box.getByRole('button', { name: 'Prévia da avaliação' }).click();
    await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.getByText('Avaliação do mestre, 2 de 5 itens: Ataque, é o ponto central (Só de perto); Energy, não contribui. Não avaliado: Resistência, Mobilidade e iniciativa, Perícias. Fonte: L08_RESERVED_LEITURA.')).toBeVisible();
    const after = await f.view();
    expect(after.characters.map(item => item.sheet)).toEqual(before.characters.map(item => item.sheet)); expect(after.assets?.definitions).toEqual(before.assets?.definitions);
    for (const request of [f.owner.request, f.third.request]) expect(JSON.stringify(await f.view(request))).not.toMatch(/L08_RESERVED_LEITURA|techniqueReadings/);
  } finally { await f.close(); }
});

test('L08: pausa e revogação invalidam a confirmação sem cobrar ou antecipar o risco', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); await f.inventory(page);
    const impose = page.getByRole('button', { name: 'Prévia: Impor Imposição própria L08', exact: true }); await impose.click(); await expect(page.getByRole('dialog')).toBeVisible();
    const before = await f.view(); await f.table(0);
    await page.getByRole('button', { name: 'Confirmar patrimônio', exact: true }).click(); await expect(page.getByRole('dialog')).toContainText('Não foi possível confirmar');
    expect(f.sheet(await f.view()).currentEnergy).toBe(f.sheet(before).currentEnergy); expect(f.neurology(await f.view())).toBeUndefined();
    await page.keyboard.press('Escape'); await f.table(1); await page.reload(); await page.getByRole('button', { name: 'Inventário e catálogos', exact: true }).click(); await page.getByRole('button', { name: 'Técnicas e Relíquias', exact: true }).click();
    await impose.click(); await expect(page.getByRole('dialog')).toBeVisible(); await f.command(4, { targetId: f.a, userId: f.actor.id });
    await expect(page.getByRole('dialog')).toHaveCount(0); await expect(impose).toHaveCount(0);
    await f.inventory(page); await expect(impose).toHaveCount(0); expect(f.sheet(await f.view()).currentEnergy).toBe(f.sheet(before).currentEnergy);
  } finally { await f.close(); }
});
