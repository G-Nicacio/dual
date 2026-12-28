import { test, expect, type Browser, type APIRequestContext } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
async function fixture(browser: Browser, ascension = false, strahlHp?: number, specialized = false, salvos = false, variants = false, variantsKnown = false, hartowanie = false, trwanie = false) {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  await login(gm.request); const userA = await login(a.request, 'a@dualidade.test'); const userB = await login(b.request, 'b@dualidade.test');
  const r = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Combate ${crypto.randomUUID()}` });
  expect(r.status()).toBe(200); const id = ((await r.json()) as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(result.status(), await result.text()).toBe(200); return result.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  for (const [request, user] of [[a.request, userA], [b.request, userB]] as const) {
    const invite = await command(9, { email: user.email });
    expect((await post(request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  }
  const owned = (await command(0, { name: 'Duelista A', campaignVisible: true })).createdId;
  const target = (await command(0, { name: 'Duelista B', campaignVisible: true })).createdId;
  const secret = (await command(0, { name: 'COMBAT_HIDDEN_PERSON' })).createdId;
  await command(2, { targetId: owned, userId: userA.id }); await command(2, { targetId: target, userId: userB.id });
  for (const targetId of [owned, target, secret]) {
    // At level 1 with VON 10 and no manipulation points, only 10% of stock is usable.
    const highEnergyStrahl = targetId === owned && strahlHp !== undefined && (salvos || variants) || targetId === owned && trwanie;
    await command(14, { targetId, sheetChange: { action: 0 } });
    await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: highEnergyStrahl ? 1_000_000 : 100_000, realRace: 'COMBAT_HIDDEN_RACE' }, reason: 'Fixture', ...((strahlHp !== undefined || trwanie) && targetId === owned ? { attributes: Array.from({ length: 6 }, (_, kind) => ({ kind, naturalValue: kind === 2 ? 320 : 10, naturalBudgetCost: 0, investedPoints: 0 })) } : {}) } });
    await command(14, { targetId, sheetChange: { action: 12, currentHp: targetId === owned && trwanie ? 600 : strahlHp !== undefined && targetId === owned ? strahlHp : 70, currentEnergy: targetId === owned && trwanie ? (hartowanie ? 4500 : 20000) : strahlHp !== undefined && targetId === owned ? (highEnergyStrahl ? 40000 : 4000) : 1000, reason: 'Fixture' } });
    await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1, policies: [
      { id: 'known', name: 'Custo aprovado', source: 'COMBAT_HIDDEN_SOURCE', version: 'test-1', category: 0, referenceCost: 10, knownToController: true, surchargeApplies: false },
      { id: 'COMBAT_HIDDEN_POLICY', name: 'COMBAT_HIDDEN_POLICY', source: 'fixture', version: 'test-1', category: 0, referenceCost: 1 }
    ] }, reason: 'Fixture' } });
    if (highEnergyStrahl && !trwanie) {
      expect((await view()).characters.find(c => c.id === owned)!.sheet!.currentEnergy,
        'Fixture Strahl: saldo após a reconciliação inicial da reserva').toBe(40000);
    }
  }
  if (ascension) {
    for (const sheetChange of [
      { action: 14, reason: 'ASCENSION_COMBAT_PRIVATE', racialIdentity: { origin: 1, nature: 1, stage: 1, source: 'ASCENSION_COMBAT_PRIVATE' } },
      { action: 15, reason: 'Fixture', ascensionUsage: { spentRounds: 0 } },
      { action: 18, reason: 'Fixture' },
    ]) await command(14, { targetId: owned, sheetChange });
  }
  if (strahlHp !== undefined) {
    await command(14, { targetId: owned, sheetChange: { action: 14, reason: 'Fixture', racialIdentity: { origin: 2, nature: 1, stage: null, source: 'COMBAT_HIDDEN_SOURCE' } } });
    await command(18, { targetId: owned, resourceChange: { action: 1, reason: 'Fixture', configuration: { controlLevel: 2, vitalPaymentEligible: true, policies: [
      { id: 'strahl-cost', manifestationId: 'test-strahl', name: 'Strahl', source: 'COMBAT_HIDDEN_SOURCE', version: 'test-1', category: 2, referenceCost: 5000, knownToController: true, ignoreLimit: true, vitalPayment: true },
      ...(salvos ? ['salven', 'splitter'].map((name, i) => ({ id: `${name}-cost`, manifestationId: `test-${name}`, name, source: 'Fixture', version: 'test-1', category: 2, referenceCost: i === 0 ? 5000 : 4500, knownToController: true, ignoreLimit: true })) : []),
      ...(variants ? [{ id: 'drain-cost', manifestationId: 'test-drain', name: 'Lebensraub', source: 'Fixture', version: 'test-1', category: 2, referenceCost: 6500, knownToController: true, ignoreLimit: true }] : [])
    ] } } });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{ id: 'test-strahl', version: 'test-1', name: 'Strahl convencional sintético', source: 'COMBAT_HIDDEN_SOURCE', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-strahl-mastery', eligible: true, known: true }, activation: { kind: 0, actionCost: 'main' },
      targeting: { targets: 'one', rangeMetres: 60, resolution: 1, attribute: 5 }, duration: {}, effects: [{ order: 0, operation: 1, onResult: 'success', description: 'Fixture', amount: 800, damageKind: 2 }], verified: true, energyPolicyIds: ['strahl-cost'] }] } } });
  }
  if (salvos) {
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: ['salven', 'splitter'].map((name, i) => ({
      id: `test-${name}`, version: 'test-1', name: i === 0 ? 'Salvenstrahl sintético' : 'Splitterstrahl sintético', source: 'Fixture', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-strahl-mastery', eligible: true, known: true }, activation: { kind: 0, actionCost: 'main' },
      targeting: { targets: i === 0 ? 'one' : 'multiple', rangeMetres: 60, resolution: 1, attribute: 5, strahlSalvo: i }, duration: {},
      effects: [{ order: 0, operation: 1, onResult: 'success', description: 'Fixture', amount: i === 0 ? 800 : 400, damageKind: 2 }], verified: true, visibility: 1, energyPolicyIds: [`${name}-cost`]
    })) } } });
  }
  if (variants) {
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{
      id: 'test-drain', version: 'test-1', name: 'Lebensraubstrahl sintético', source: 'Fixture', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-strahl-mastery', eligible: true, known: true }, activation: { kind: 0, actionCost: 'main' },
      targeting: { targets: 'one', rangeMetres: 60, resolution: 1, attribute: 5, strahlVariant: 1, lineOfEffect: true }, duration: {},
      effects: [{ order: 0, operation: 1, onResult: 'success', description: 'Fixture', amount: 600, damageKind: 2 }], verified: true, visibility: variantsKnown ? 1 : 0, energyPolicyIds: ['drain-cost']
    }] } } });
  }
  if (variantsKnown) await command(18, { targetId: owned, resourceChange: { action: 6, health: { action: 1, amount: 400, origin: 'DRAIN_PRIVATE_FIXTURE' }, reason: 'Fixture' } });
  if (specialized) {
    const talentCatalog = Array.from({ length: 4 }, (_, i) => ({ id: 'test-dm0' + (i + 1), name: 'Fixture DM0' + (i + 1), category: 'Fixture', cost: 1, minimumLevel: 1, prerequisites: [], description: 'Fixture', source: 'Fixture', version: 'test-1', verified: true, public: true, effects: [{ kind: i + 2, description: 'Fixture', value: i === 0 ? 2 : i === 1 ? .15 : i === 3 ? .5 : null }], maxUses: i === 3 ? 2 : null, restRecharge: i === 3 ? 1 : 0 }));
    await command(15, { talentCatalog, reason: 'Fixture' });
    for (const t of talentCatalog) await command(23, { talentPin: { id: t.id, version: t.version }, reason: 'Autorização operacional de fixture sintética' });
    for (const t of talentCatalog) await command(14, { targetId: owned, sheetChange: { action: 9, talentId: t.id } });
    await command(17, { masteryCatalog: [{ id: 'test-strahl-mastery', name: 'Fixture', conventional: false, public: true, source: 'Fixture' }], reason: 'Fixture' });
    await command(14, { targetId: owned, sheetChange: { action: 8, masteryId: 'test-strahl-mastery', rank: 5, reason: 'Fixture' } });
  }
  if (hartowanie) {
    await command(14, { targetId: owned, sheetChange: { action: 14, reason: 'Fixture', racialIdentity: { origin: 3, nature: 2, source: 'Fixture' } } });
    await command(17, { masteryCatalog: [{ id: 'test-hartowanie-mastery', name: 'Fixture', conventional: false, public: true, source: 'Fixture' }, ...(trwanie ? [{ id: 'test-divine-fixture-mastery', name: 'Fixture', conventional: false, public: true, source: 'Fixture' }] : [])], reason: 'Fixture' });
    await command(14, { targetId: owned, sheetChange: { action: 8, masteryId: 'test-hartowanie-mastery', rank: 5, reason: 'Fixture' } });
    await command(18, { targetId: owned, resourceChange: { action: 1, reason: 'Fixture', configuration: { controlLevel: 2, controlOverride: .8, policies: [
      { id: 'known', name: 'Custo aprovado', source: 'COMBAT_HIDDEN_SOURCE', version: 'test-1', category: 0, referenceCost: 10, knownToController: true, surchargeApplies: false },
      { id: 'test-hart-act', name: 'Ativação', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 200, knownToController: true, surchargeApplies: true, manifestationId: 'test-hartowanie' },
      { id: 'test-hart-upkeep', name: 'Manutenção', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 100, knownToController: true, surchargeApplies: false, maintenance: true, manifestationId: 'test-hartowanie' }
    ] } } });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{
      id: 'test-hartowanie', version: 'test-1', name: 'Hartowanie sintético', source: 'Fixture', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-hartowanie-mastery', eligible: true, known: true }, activation: { kind: 0, actionCost: 'bonus' },
      targeting: { targets: 'self', resolution: 4, hartowanie: true }, duration: { unit: 'sustained' }, effects: [], verified: true, visibility: 1,
      energyPolicyIds: ['test-hart-act'], maintenancePolicyIds: ['test-hart-upkeep']
    }] } } });
  }
  if (trwanie) {
    if (!hartowanie) await command(14, { targetId: owned, sheetChange: { action: 14, reason: 'Fixture', racialIdentity: { origin: 3, nature: 2, source: 'Fixture' } } });
    if (!hartowanie) await command(17, { masteryCatalog: [{ id: 'test-divine-fixture-mastery', name: 'Fixture', conventional: false, public: true, source: 'Fixture' }], reason: 'Fixture' });
    await command(14, { targetId: owned, sheetChange: { action: 8, masteryId: 'test-divine-fixture-mastery', rank: 5, reason: 'Fixture' } });
    await command(18, { targetId: owned, resourceChange: { action: 1, reason: 'Fixture', configuration: { controlLevel: 2, controlOverride: .8, policies: [
      { id: 'known', name: 'Custo aprovado', source: 'COMBAT_HIDDEN_SOURCE', version: 'test-1', category: 0, referenceCost: 10, knownToController: true, surchargeApplies: false },
      ...(hartowanie ? [
        { id: 'test-hart-act', name: 'Ativação', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 200, knownToController: true, surchargeApplies: true, manifestationId: 'test-hartowanie' },
        { id: 'test-hart-upkeep', name: 'Manutenção', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 100, knownToController: true, surchargeApplies: false, maintenance: true, manifestationId: 'test-hartowanie' }
      ] : []),
      { id: 'test-trwanie-act', name: 'Ativação', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 3000, knownToController: true, surchargeApplies: true, manifestationId: 'test-trwanie' },
      { id: 'test-trwanie-upkeep', name: 'Manutenção', source: 'Fixture', version: 'test-1', category: 0, referenceCost: 400, knownToController: true, surchargeApplies: false, maintenance: true, manifestationId: 'test-trwanie' }
    ] } } });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{
      id: 'test-trwanie', version: 'test-1', name: 'Trwanie sintético', source: 'Fixture', publicDescription: '', mechanics: '', category: 2,
      origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'test-divine-fixture-mastery', eligible: true, known: true }, activation: { kind: 0, actionCost: 'bonus' },
      targeting: { targets: 'self', resolution: 4, trwanie: true }, duration: { unit: 'globalRound', tick: 'end', termination: 'encounter' }, effects: [], verified: true, visibility: 1,
      energyPolicyIds: ['test-trwanie-act'], maintenancePolicyIds: ['test-trwanie-upkeep']
    }] } } });
  }
  const profiles = [owned, target, secret].map((characterId, i) => ({ characterId, position: { x: i }, source: 'COMBAT_HIDDEN_SOURCE', manualGeometryApproved: true,
    ...(trwanie && characterId === owned ? { trwanie: { id: 'test-trwanie', version: 'test-1' }, anatomy: [{ id: 'right-arm', name: 'Braço ausente', functional: false, severity: 3 }] } : {}),
    pendingAllocationApproval: 'Fixture com catálogo P01 incompleto', stanceNormalTurns: 1,
    ...(hartowanie && characterId === owned ? { hartowanie: { id: 'test-hartowanie', version: 'test-1' } } : {}),
    ...(salvos && characterId === owned ? { strahlSalvos: ['salven', 'splitter'].map(name => ({ id: `test-${name}`, version: 'test-1' })) } : {}),
    ...(variants && characterId === owned ? { strahlVariants: [{ id: 'test-drain', version: 'test-1' }] } : {}),
    mitigations: [{ id: 'COMBAT_HIDDEN_MITIGATION', source: 'fixture', nullBelowAmount: 1 }],
    attacks: [{ id: 'hit', name: 'Golpe de teste', source: 'COMBAT_HIDDEN_SOURCE', version: 'test-1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: hartowanie && trwanie && characterId === target ? 200 : 5 }], energyPolicyIds: strahlHp !== undefined && characterId === owned ? ['strahl-cost'] : ['known'], knownToController: true,
      ...(strahlHp !== undefined && characterId === owned ? { strahl: { id: 'test-strahl', version: 'test-1' } } : {}) },
      { id: 'COMBAT_HIDDEN_ATTACK', name: 'COMBAT_HIDDEN_ATTACK', source: 'fixture', version: 'test-1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 1 }] }] }));
  await command(20, { combatChange: { action: 0, name: 'Duelo aprovado', reason: 'Fixture', profiles } });
  const order = [owned, target, secret].sort();
  await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: order.map(key => ({ sides: 20, value: key === owned ? 20 : key === target ? 10 : 1 })) } });
  if (strahlHp !== undefined && (salvos || variants)) {
    expect((await view()).characters.find(c => c.id === owned)!.sheet!.currentEnergy,
      'Fixture Strahl: saldo antes de qualquer declaração').toBe(40000);
  }
  const combat = async (change: Record<string, unknown>, actorId = owned, request: APIRequestContext = a.request, preview = false) => {
    const v = await view(request); const e = v.encounters![0];
    return post(request, `${path}/${preview ? 'combat-preview' : 'commands'}`, { commandId: crypto.randomUUID(), expectedRevision: request === gm.request ? v.revision : e.revision,
      action: 20, targetId: actorId, combatChange: { encounterId: e.id, actorId, ...change } });
  };
  return { gm, a, b, id, path, owned, target, secret, userA, view, command, combat, close: async () => { await Promise.all([gm.close(), a.close(), b.close()]); } };
}

for (const master of [false, true]) test(`Strahl C1: DM04, Mestre ${master}, consentimento e replay`, async ({ browser }) => {
  const f = await fixture(browser, false, master ? 400 : 1000, true);
  try {
    if (master) {
      await f.command(21, { arenaChange: { action: 0, reason: 'Fixture', definition: { id: 'c1-map', version: 'test-1', name: 'Mapa Strahl', source: 'Fixture', bounds: { minimum: { x: -5, y: -5, z: 0 }, maximum: { x: 20, y: 20, z: 8 } }, settings: { resolution: .5 }, entities: [] } } });
      await f.command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: 'c1-map', mapVersion: 'test-1', encounterId: (await f.view()).encounters![0].id, profiles: [f.owned, f.target, f.secret].map(characterId => ({ characterId, source: 'Fixture', body: { width: .5, depth: .5, height: 1.8 }, modes: [0], publicPosition: characterId !== f.secret })) } });
      for (const [actorId, x] of [[f.secret, 10], [f.target, 6]] as const) await f.command(21, { arenaChange: { action: 4, actorId, destination: { x, y: 0, z: 0 }, reason: 'Fixture' } });
      await f.command(20, { combatChange: { action: 4, actorId: f.owned, reason: 'Fixture' } });
      const input = { commandId: crypto.randomUUID(), expectedRevision: (await f.view()).revision, action: 21, arenaChange: { action: 5, actorId: f.target, destination: { x: 2, y: 0, z: 0 }, reason: 'Fixture' } };
      const route = await post(f.gm.request, f.path + '/arena-preview', input); expect(route.status()).toBe(200);
      const plan = await route.json() as { plan: { fingerprint: string } };
      expect((await post(f.gm.request, f.path + '/commands', { ...input, arenaChange: { ...input.arenaChange, planFingerprint: plan.plan.fingerprint } })).status()).toBe(200);
    }
    const page = await f.a.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    if (master) { await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); await page.getByRole('combobox', { name: 'Defesa', exact: true }).selectOption('8'); await expect(page.getByRole('combobox', { name: 'Ataque de oportunidade' })).toContainText('Strahl'); }
    const option = page.getByRole('checkbox', { name: /Ativar DM04/ }); await expect(option).not.toBeChecked(); await option.check();
    const before = JSON.stringify(await f.view()); await page.getByRole('button', { name: master ? 'Revisar reação' : 'Revisar ataque', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Sacrifício vital: 717 HP'); await expect(page.getByRole('dialog')).toContainText('Expert: ignora cobertura');
    await expect(page.getByRole('dialog')).toContainText(master ? 'morte direta do conjurador' : 'Dano bruto antes do crítico: 2070');
    if (master) await expect(page.getByRole('dialog')).toContainText('sem débito de principal/bônus');
    expect(JSON.stringify(await f.view())).toBe(before); await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: master ? 'Revisar reação' : 'Revisar ataque', exact: true }).click();
    let sent: unknown; page.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as unknown; });
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    if (!master) {
      await expect.poll(async () => Boolean((await f.view()).encounters![0].private?.pending)).toBe(true);
      const state = await f.view(); expect(state.characters.find(c => c.id === f.owned)!.sheet!.talents[3].remainingUses).toBe(2);
      sent = { commandId: crypto.randomUUID(), expectedRevision: state.revision, action: 20, targetId: f.target, combatChange: { action: 3, actorId: f.target, defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 20 }] } };
      expect((await post(f.gm.request, f.path + '/commands', sent)).status()).toBe(200);
    }
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(master ? 0 : 283);
    expect((await post(master ? f.a.request : f.gm.request, f.path + '/commands', sent)).status()).toBe(200);
    const after = await f.view(); expect(after.characters.find(c => c.id === f.owned)!.sheet!.talents[3].remainingUses).toBe(1);
    expect(after.encounters![0].events.filter(e => e.kind === (master ? 'opportunity_attack' : 'attack'))).toHaveLength(1);
    if (master) expect(after.encounters![0].turn!.mainAvailable).toBe(true);
    else expect((after.encounters![0].private!.events as { kind: string; damage: { gross: number } }[]).find(e => e.kind === 'attack')!.damage.gross).toBe(3105);
    expect(JSON.stringify(await f.view(f.b.request))).not.toMatch(/strahlAmplificationUses|amplificationRemaining|strahl_vital_settled/);
  } finally { await f.close(); }
});
test('combate: confirmação, reação persistida, replay e sigilo no hub, exportação e reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const pageA = await f.a.newPage(); const pageB = await f.b.newPage(); const frames: string[] = [];
    pageA.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    for (const page of [pageA, pageB]) { await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click(); }
    const initial = JSON.stringify(await f.view());
    await pageA.getByRole('button', { name: 'Revisar ataque', exact: true }).click();
    const dialog = pageA.getByRole('dialog'); await expect(dialog).toContainText('Energy conhecida: 10');
    expect(JSON.stringify(await f.view())).toBe(initial);
    await pageA.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    await pageA.getByRole('button', { name: 'Revisar ataque', exact: true }).click();
    await pageA.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(pageB.getByRole('group', { name: 'Reação pendente de Duelista B' })).toBeVisible();
    let state = await f.view(); expect(state.encounters![0].private!.pending).toBeTruthy();
    expect(state.characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(1000);
    await pageB.reload(); await pageB.getByRole('button', { name: 'Combate', exact: true }).click();
    await pageB.getByRole('combobox', { name: /^Defesa/ }).selectOption('2');
    await pageB.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    await expect(pageB.getByRole('dialog')).toContainText('Consome uma reação.');
    let sent: Record<string, unknown> | undefined;
    pageB.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as Record<string, unknown>; });
    await pageB.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(pageB.getByRole('group', { name: 'Reação pendente de Duelista B' })).toHaveCount(0);
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(990);
    expect(sent).toBeDefined(); expect((await post(f.b.request, `${f.path}/commands`, sent)).status()).toBe(200);
    state = await f.view(); expect(state.encounters![0].events.filter(e => e.kind === 'attack')).toHaveLength(1);
    expect(state.encounters![0].participants.find(p => p.characterId === f.target)!.reactionsRemaining).toBe(0);
    const own = await f.view(f.a.request); const exported = await (await f.a.request.get(`${f.path}/export`)).text();
    for (const content of [JSON.stringify(own), exported, frames.join('')]) { expect(content).not.toMatch(/COMBAT_HIDDEN|randomCursor|echoDie|"seed"/); expect(content).not.toContain(f.secret); }
    await pageA.setViewportSize({ width: 390, height: 844 });
    expect(await pageA.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await pageA.screenshot({ path: '../../.tools/phase05-combat-mobile.png', fullPage: true });
    await pageA.getByRole('button', { name: 'Encerrar turno', exact: true }).click();
    await expect(pageA.getByRole('dialog')).toBeVisible();
    await f.command(4, { targetId: f.owned, userId: f.userA.id });
    await expect(pageA.getByRole('dialog')).toHaveCount(0);
    await expect(pageA.getByRole('group', { name: 'Ações de Duelista A' })).toHaveCount(0);
    expect((await f.combat({ action: 4 })).status()).toBe(403);
    await pageA.reload(); await pageA.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(pageA.getByRole('group', { name: 'Ações de Duelista A' })).toHaveCount(0);
  } finally { await f.close(); }
});

for (const [hp, arena] of [[400, false], [450, true]] as const) test(`Strahl L04-B: confirmação vital ${hp}, arena ${arena}, reação reconectada e sigilo`, async ({ browser }) => {
  const f = await fixture(browser, false, hp);
  try {
    if (arena) {
      await f.command(21, { arenaChange: { action: 0, reason: 'Fixture', definition: { id: 'test-strahl-map', version: 'test-1', name: 'Mapa Strahl', source: 'Fixture', bounds: { minimum: { x: -5, y: -5, z: 0 }, maximum: { x: 20, y: 20, z: 8 } }, settings: { resolution: .5 }, entities: [] } } });
      await f.command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: 'test-strahl-map', mapVersion: 'test-1', encounterId: (await f.view()).encounters![0].id, profiles: [f.owned, f.target, f.secret].map(characterId => ({ characterId, source: 'Fixture', body: { width: .5, depth: .5, height: 1.8 }, modes: [0], publicPosition: characterId !== f.secret })) } });
    }
    const page = await f.a.newPage(); const defender = await f.b.newPage(); const frames: string[] = [];
    defender.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: arena ? 'Arena' : 'Combate', exact: true }).click();
    await expect(page.getByRole('combobox', { name: arena ? 'Ataque da arena' : 'Ataque', exact: true })).toContainText('Strahl convencional sintético');
    await page.getByRole('combobox', { name: arena ? 'Alvo localizado' : 'Alvo do ataque', exact: true }).selectOption(f.target);
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: arena ? 'Revisar movimento e ataque' : 'Revisar ataque', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Sacrifício vital: 450 HP');
    await expect(page.getByRole('dialog')).toContainText(hp === 400 ? 'morte direta do conjurador' : 'inicia sobrevivência');
    expect(JSON.stringify(await f.view())).toBe(before);
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: arena ? 'Revisar movimento e ataque' : 'Revisar ataque', exact: true }).click(); await page.getByRole('button', { name: arena ? 'Confirmar arena' : 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => Boolean((await f.view()).encounters![0].private?.pending)).toBe(true);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(4000);
    await defender.goto(`/#campaign/${f.id}`); await defender.getByRole('button', { name: 'Combate', exact: true }).click(); await defender.reload();
    await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await defender.getByRole('combobox', { name: /^Defesa/ }).selectOption('2');
    await defender.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    await expect(defender.getByRole('dialog')).toContainText('Consome uma reação.');
    await expect(defender.getByRole('dialog')).not.toContainText('Sacrifício vital');
    let sent: unknown;
    defender.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as unknown; });
    await defender.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(0);
    expect(sent).toBeDefined(); expect((await post(f.b.request, `${f.path}/commands`, sent)).status()).toBe(200);
    const after = await f.view();
    expect(after.characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(0);
    expect(after.characters.find(c => c.id === f.owned)!.sheet!.resources!.life).toBe(hp === 400 ? 3 : 2);
    expect(after.encounters![0].events.filter(e => e.kind.startsWith('strahl_') || e.kind === 'attack').map(e => e.kind)).toEqual(['strahl_energy_committed', 'attack', 'strahl_vital_settled']);
    expect(after.encounters![0].events.filter(e => e.kind === 'attack')).toHaveLength(1);
    expect(after.encounters![0].events.find(e => e.kind === 'attack')!.echo).toBe(false);
    if (arena) await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(page.getByLabel('Eventos de combate')).toContainText('Sacrifício de Strahl liquidado');
    for (const content of [JSON.stringify(await f.view(f.b.request)), await (await f.b.request.get(`${f.path}/export`)).text(), frames.join('')]) {
      expect(content).not.toMatch(/strahl_energy_committed|strahl_vital_settled|COMBAT_HIDDEN_SOURCE|vitalCost|echoDie|randomCursor/);
    }
  } finally { await f.close(); }
});
test('combate: jogador não forja dados, custo, capacidades, estado administrativo ou alvo oculto', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const frozen = JSON.stringify(await f.view());
    for (const change of [{ action: 0 }, { action: 16, levelExperience: 999 }, { action: 12, targetId: f.owned, condition: {} },
      { action: 2, targetId: f.target, attackId: 'hit', physicalRolls: [{ sides: 20, value: 20 }] },
      { action: 2, targetId: f.target, attackId: 'hit', authorizeFirstEcho: true }, { action: 2, targetId: f.target, attackId: 'hit', profiles: [] }]) {
      expect((await f.combat(change)).status()).toBe(403);
    }
    expect((await f.combat({ action: 2, targetId: f.target, attackId: 'hit', cost: 0 })).status()).toBe(400);
    expect((await f.combat({ action: 2, targetId: f.target, attackId: 'COMBAT_HIDDEN_ATTACK' })).status()).toBe(400);
    const hidden = await f.combat({ action: 2, targetId: f.secret, attackId: 'hit' });
    const missing = await f.combat({ action: 2, targetId: crypto.randomUUID(), attackId: 'hit' });
    expect(hidden.status()).toBe(404); expect(await hidden.text()).toBe(await missing.text());
    expect((await f.combat({ action: 2, targetId: f.owned, attackId: 'hit' }, f.target)).status()).toBe(403);
    expect(JSON.stringify(await f.view())).toBe(frozen);
    const v = await f.view(f.a.request);
    expect((await post(f.a.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), action: 18, targetId: f.owned, expectedRevision: v.characters.find(c => c.id === f.owned)!.revision, resourceChange: { action: 2, policyIds: ['known'] } })).status()).toBe(400);
  } finally { await f.close(); }
});

test('combate: mestre confirma dado físico, rejeita faces excedentes e encerra sem XP geral ou recarga', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    expect((await f.combat({ action: 2, targetId: f.target, attackId: 'hit' })).status()).toBe(200);
    const before = JSON.stringify(await f.view()); const page = await f.gm.newPage();
    await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await page.getByLabel('Motivo da ação').fill('Face física conferida pelo mestre');
    await page.getByText('Dados físicos e primeiro Eco', { exact: true }).click();
    await page.getByLabel('Rolagens físicas (JSON)').fill('[{"sides":20,"value":20},{"sides":6,"value":6}]');
    await page.getByRole('combobox', { name: /^Defesa/ }).selectOption('2');
    await page.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(page.getByRole('alert')).toContainText('faces físicas');
    expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await page.getByLabel('Rolagens físicas (JSON)').fill('[{"sides":20,"value":20}]');
    await page.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].private!.pending).toBeNull();
    const resolved = await f.view();
    expect(resolved.encounters![0].events.find(e => e.kind === 'attack')?.critical).toBe(true);
    expect(resolved.characters.find(c => c.id === f.target)!.sheet!.currentHp).toBe(63);
    await page.getByText('Arbitragem e encerramento', { exact: true }).click();
    await expect(page.getByLabel('XP geral por participante')).toHaveCount(0);
    await page.getByRole('button', { name: 'Revisar encerramento', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].ended).toBe(true);
    const end = await f.view();
    for (const previous of resolved.characters) {
      const next = end.characters.find(c => c.id === previous.id)!;
      expect(next.sheet!.currentHp).toBe(previous.sheet!.currentHp); expect(next.sheet!.currentEnergy).toBe(previous.sheet!.currentEnergy);
      expect(next.sheet!).not.toHaveProperty('experience'); expect(next.sheet!.level).toBe(previous.sheet!.level); expect(next.sheet!.allocationLocked).toBe(false);
    }
  } finally { await f.close(); }
});


test('combate: mestre ativa e desativa Ascensão com prévia, movimento integral e sigilo', async ({ browser }) => {
  const f = await fixture(browser, true);
  try {
    const gm = await f.gm.newPage(); const player = await f.a.newPage();
    for (const page of [gm, player]) { await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click(); }
    const section = gm.getByRole('group', { name: 'Ascensão convencional (reservado)' });
    await expect(section).toContainText('Inativa');
    await expect(player.getByRole('group', { name: 'Ascensão convencional (reservado)' })).toHaveCount(0);
    expect((await f.combat({ action: 23 })).status()).toBe(403);
    expect((await f.combat({ action: 23 }, f.owned, f.a.request, true)).status()).toBe(403);
    const before = await f.view();
    const movement = before.encounters![0].turn!.movementRemaining;
    const initial = before.characters.find(c => c.id === f.owned)!.sheet!;
    expect(movement).toBeGreaterThan(0);
    await gm.getByLabel('Motivo da ação').fill('ASCENSION_COMBAT_PRIVATE');
    await section.getByRole('button', { name: 'Ativar Ascensão', exact: true }).click();
    const dialog = gm.getByRole('dialog');
    await expect(dialog).toContainText(`Movimento: ${movement} m`);
    await expect(dialog).toContainText('Energy conhecida: 0');
    expect(await f.view()).toEqual(before);
    await gm.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    await section.getByRole('button', { name: 'Ativar Ascensão', exact: true }).click();
    await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(section).toContainText('Forma: Ativa');
    const active = await f.view();
    expect(active.encounters![0].turn!.movementRemaining).toBe(0);
    const activated = active.characters.find(c => c.id === f.owned)!.sheet!;
    expect(activated.currentEnergy).toBe(initial.currentEnergy);
    expect(activated.currentHp).toBe(initial.currentHp);
    expect(activated.private!.ascensionUsage!.spentRounds).toBe(0);
    await gm.reload(); await gm.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(section).toContainText('Forma: Ativa');
    await gm.getByLabel('Motivo da ação').fill('ASCENSION_COMBAT_PRIVATE');
    await section.getByRole('button', { name: 'Desativar Ascensão', exact: true }).click();
    await expect(dialog).toContainText('Movimento: 0 m');
    await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(section).toContainText('Forma: Inativa');
    expect((await f.view()).encounters![0].turn!.movementRemaining).toBe(0);
    await f.command(20, { combatChange: { action: 16, reason: 'Fixture' } });
    const ended = await f.view(); const saved = ended.characters.find(c => c.id === f.owned)!.sheet!;
    expect(ended.encounters![0].ended).toBe(true);
    expect(saved.private!.conventionalAscensionActive).toBe(false);
    expect(saved.private!.ascensionUsage!.spentRounds).toBe(1);
    for (const content of [JSON.stringify(await f.view(f.a.request)), await (await f.a.request.get(`${f.path}/export`)).text()]) {
      expect(content).not.toMatch(/ASCENSION_COMBAT_PRIVATE|ascension_activated|ascension_deactivated|conventionalAscensionActive|ascensionUsage/);
    }
  } finally { await f.close(); }
});

test('combate: auxílio ao despertar usa um d20 puro, confirma uma vez e não publica estado reservado', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.command(20, { combatChange: { action: 12, targetId: f.target, reason: 'Fixture', condition: {
      id: 'sleep', definitionId: 'unconscious', source: 'COMBAT_HIDDEN_SLEEP', knownToController: true
    } } });
    const page = await f.a.newPage();
    await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const actions = page.locator('summary').filter({ hasText: /^Movimento, ajuda e manobras$/ });
    await actions.click();
    const button = page.getByRole('button', { name: 'Revisar tentativa de despertar', exact: true });
    await expect(button).toBeVisible();
    await page.getByLabel('Quem tentar acordar').selectOption(f.target);
    const before = await f.view();
    await button.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Recurso de ação: principal');
    await expect(dialog).toContainText('Energy conhecida: 0');
    expect(await f.view()).toEqual(before);
    await page.keyboard.press('Escape'); await expect(dialog).toHaveCount(0);
    expect((await f.combat({ action: 27, targetId: f.target, physicalRolls: [{ sides: 20, value: 20 }] })).status()).toBe(403);
    await button.click();
    let sent: Record<string, unknown> | undefined;
    page.on('request', request => { if (request.url().endsWith('/commands')) sent = request.postDataJSON() as Record<string, unknown>; });
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].events.filter(e => e.kind === 'awakening_assist').length).toBe(1);
    expect(sent).toBeDefined(); expect((await post(f.a.request, `${f.path}/commands`, sent)).status()).toBe(200);
    const assisted = await f.view();
    const event = assisted.encounters![0].events.find(e => e.kind === 'awakening_assist')!;
    expect(event.natural).toBeGreaterThanOrEqual(1); expect(event.natural).toBeLessThanOrEqual(20);
    expect(assisted.encounters![0].turn!.mainAvailable).toBe(false);
    expect(assisted.encounters![0].events.filter(e => e.kind === 'awakening_assist')).toHaveLength(1);
    for (const request of [f.a.request, f.b.request]) {
      expect(JSON.stringify(await f.view(request))).not.toMatch(/awakeningAssist|COMBAT_HIDDEN_SLEEP/);
      expect(await (await request.get(`${f.path}/export`)).text()).not.toMatch(/awakeningAssist|COMBAT_HIDDEN_SLEEP/);
    }
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await actions.click();
    await expect(button).toBeVisible();
    await expect(button).toBeDisabled();
    await f.command(20, { combatChange: { action: 4, actorId: f.owned, reason: 'Fixture', physicalRolls: [] } });
    await f.command(20, { combatChange: { action: 4, actorId: f.target, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 20 }] } });
    const awakened = await f.view();
    const result = awakened.encounters![0].events.find(e => e.kind === 'awakening')!;
    expect(result.natural).toBe(20); expect(result.attackTotal).toBe(20 + event.natural!); expect(result.hit).toBe(true);
    expect(awakened.encounters![0].participants.find(p => p.characterId === f.target)!.conditions).toEqual([]);
    for (const previous of before.characters) {
      const next = awakened.characters.find(c => c.id === previous.id)!;
      expect(next.sheet!.currentHp).toBe(previous.sheet!.currentHp); expect(next.sheet!.currentEnergy).toBe(previous.sheet!.currentEnergy);
    }
  } finally { await f.close(); }
});


test('Strahl C2: controlador declara salva conhecida, sigilo, defesa reconectada', async ({ browser }) => {
  const f = await fixture(browser, false, 1000, false, true);
  try {
    const hidden = await f.combat({ action: 28, salvo: { definition: { id: 'test-salven', version: 'test-1' }, targets: [f.secret] } }, f.owned, f.a.request, true);
    const missing = await f.combat({ action: 28, salvo: { definition: { id: 'test-salven', version: 'test-1' }, targets: [crypto.randomUUID()] } }, f.owned, f.a.request, true);
    expect(hidden.status()).toBe(404); expect(missing.status()).toBe(404);
    expect(await hidden.json()).toEqual(await missing.json());
    expect(JSON.stringify(await f.view(f.b.request))).not.toContain('test-salven');
    const page = await f.a.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const variant = page.getByRole('combobox', { name: 'Variante', exact: true });
    await expect(variant).toContainText('Salvenstrahl sintético'); await expect(variant).toContainText('Splitterstrahl sintético');
    await expect(page.getByRole('combobox', { name: 'Alvo do grupo 1' }).locator('option')).toHaveCount(1);
    await page.getByRole('spinbutton', { name: 'Feixes do grupo 1' }).fill('2');
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: 'Revisar salva' }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 15625');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await variant.selectOption('1'); await page.getByRole('button', { name: 'Revisar salva' }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 14063');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => Boolean((await f.view(f.b.request)).encounters![0].reaction)).toBe(true);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(40000);
    const defender = await f.b.newPage(); await defender.goto('/#campaign/' + f.id); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await defender.reload(); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(defender.getByText('Esta escolha vale somente para este feixe.', { exact: false })).toBeVisible();
    await defender.getByRole('combobox', { name: 'Defesa', exact: true }).selectOption('2');
    await defender.getByRole('button', { name: 'Revisar reação', exact: true }).click();
    await defender.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(25937);
    const final = await f.view(); expect(final.encounters![0].participants.find(p => p.characterId === f.target)!.reactionsRemaining).toBe(0);
    expect(final.encounters![0].events.filter(e => e.kind === 'attack')).toHaveLength(2);
    expect(JSON.stringify(await f.view(f.b.request))).not.toContain('test-splitter');
  } finally { await f.close(); }
});


test('Strahl C3: variante reservada, defesa reconectada e custo unico', async ({ browser }) => {
  const f = await fixture(browser, false, 1000, false, false, true);
  try {
    const variant = { definition: { id: 'test-drain', version: 'test-1' }, targetId: f.target };
    expect((await f.combat({ action: 29, variant }, f.owned, f.a.request, true)).status()).toBe(400);
    const gm = await f.gm.newPage(); await gm.goto('/#campaign/' + f.id); await gm.getByRole('button', { name: 'Combate', exact: true }).click();
    await gm.getByLabel('Motivo da ação').fill('Fixture');
    const form = gm.getByRole('group', { name: 'Vernichtung / Lebensraub (mestre)' });
    await form.getByRole('combobox', { name: 'Alvo', exact: true }).selectOption(f.target);
    const before = JSON.stringify(await f.view());
    await form.getByRole('button', { name: 'Revisar variante' }).click();
    await expect(gm.getByRole('dialog')).toContainText('Energy conhecida: 8125');
    await gm.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await form.getByRole('button', { name: 'Revisar variante' }).click();
    await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view(f.b.request)).encounters![0].reaction?.kind).toBe('strahl-variant');
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(40000);
    const defender = await f.b.newPage(); await defender.goto('/#campaign/' + f.id); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await defender.reload(); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(defender.getByText('Defesa individual. Energy, ação, reações e impactos serão liquidados juntos.', { exact: false })).toBeVisible();
    await defender.getByRole('combobox', { name: 'Defesa', exact: true }).selectOption('2');
    await defender.getByRole('button', { name: 'Revisar reação' }).click();
    await defender.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(31875);
    const final = await f.view();
    expect(final.encounters![0].events.filter(e => e.kind === 'attack')).toHaveLength(1);
    expect(JSON.stringify(await f.view(f.b.request))).not.toMatch(/test-drain|drainParcels|strahl_drain_settled/);
  } finally { await f.close(); }
});


test('Strahl C3: controlador declara variante conhecida e autoriza feridas', async ({ browser }) => {
  const f = await fixture(browser, false, 1000, false, false, true, true);
  try {
    const definition = { id: 'test-drain', version: 'test-1' };
    const hidden = await f.combat({ action: 29, variant: { definition, targetId: f.secret } }, f.owned, f.a.request, true);
    const missing = await f.combat({ action: 29, variant: { definition, targetId: crypto.randomUUID() } }, f.owned, f.a.request, true);
    expect(hidden.status()).toBe(404); expect(missing.status()).toBe(404);
    expect(await hidden.json()).toEqual(await missing.json());
    expect(JSON.stringify(await f.view(f.b.request))).not.toContain('test-drain');
    expect(JSON.stringify(await f.view(f.a.request))).not.toContain('DRAIN_PRIVATE_FIXTURE');
    const page = await f.a.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const form = page.getByRole('group', { name: 'Vernichtung / Lebensraub', exact: true });
    await expect(form.getByRole('combobox', { name: 'Variante' })).toContainText('Lebensraubstrahl sintético');
    await expect(form.getByRole('combobox', { name: 'Alvo', exact: true }).locator('option')).toHaveCount(1);
    await expect(form.getByRole('button', { name: 'Revisar variante' })).toBeDisabled();
    await form.getByRole('checkbox', { name: 'Ferida 1: 400 HP' }).check();
    const before = JSON.stringify(await f.view());
    await form.getByRole('button', { name: 'Revisar variante' }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 8125');
    await expect(page.getByRole('dialog')).not.toContainText('Alvos autoritativos');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await form.getByRole('button', { name: 'Revisar variante' }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view(f.b.request)).encounters![0].reaction?.kind).toBe('strahl-variant');
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(40000);
    const defender = await f.b.newPage(); await defender.goto('/#campaign/' + f.id); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await defender.reload(); await defender.getByRole('button', { name: 'Combate', exact: true }).click();
    await defender.getByRole('button', { name: 'Revisar reação' }).click();
    await defender.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(31875);
    expect((await f.view()).encounters![0].events.filter(e => e.kind === 'attack')).toHaveLength(1);
    expect(JSON.stringify(await f.view(f.b.request))).not.toMatch(/test-drain|drainParcels|DRAIN_PRIVATE_FIXTURE/);
  } finally { await f.close(); }
});


test('Hartowanie D2a: ativação confirmada, reconexão e sigilo', async ({ browser }) => {
  const f = await fixture(browser, false, undefined, false, false, false, false, true);
  try {
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(1000);
    const page = await f.a.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const activate = page.getByRole('button', { name: 'Revisar Hartowanie' });
    const before = JSON.stringify(await f.view());
    await activate.click(); await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 250');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await activate.click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(750);
    await expect(page.getByText('Proteção ativa.', { exact: true })).toBeVisible();
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(page.getByText('Proteção ativa.', { exact: true })).toBeVisible();
    await expect(activate).toHaveCount(0);
    const own = (await f.view(f.a.request)).encounters![0];
    expect(own.turn!.bonusAvailable).toBe(false); expect(own.turn!.mainAvailable).toBe(true);
    const other = (await f.view(f.b.request)).encounters![0];
    expect(other.participants.find(p => p.characterId === f.owned)!.hartowanieActive ?? null).toBeNull();
    expect(JSON.stringify(other)).not.toMatch(/test-hartowanie|hartowanie_activated/);
    const stop = page.getByRole('button', { name: 'Revisar encerramento do Hartowanie' });
    await expect(stop).toBeEnabled();
    const activeSnapshot = JSON.stringify(await f.view());
    await stop.click(); await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 0');
    await expect(page.getByRole('dialog')).toContainText('Recurso de ação: livre');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(activeSnapshot);
    await stop.click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view(f.a.request)).encounters![0].participants.find(p => p.characterId === f.owned)!.hartowanieActive).toBe(false);
    await expect(activate).toBeDisabled();
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(750);
    const stopped = (await f.view(f.a.request)).encounters![0];
    expect(stopped.turn!.bonusAvailable).toBe(false); expect(stopped.turn!.mainAvailable).toBe(true);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(stop).toHaveCount(0); await expect(activate).toBeDisabled();
    expect(JSON.stringify((await f.view(f.b.request)).encounters![0])).not.toMatch(/test-hartowanie|hartowanie_ended/);
  } finally { await f.close(); }
});

test('L06 D/E: ativação, reconstrução Mestre, Expert persistente e liquidação multiplayer', async ({ browser }) => {
  const f = await fixture(browser, false, undefined, false, false, false, false, false, true);
  try {
    const page = await f.a.newPage(); const frames: string[] = [];
    const spectator = await f.b.newPage(); spectator.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await spectator.goto('/#campaign/' + f.id); await spectator.getByRole('button', { name: 'Combate', exact: true }).click();
    const before = JSON.stringify(await f.view());
    await page.getByRole('button', { name: 'Revisar ativação de Trwanie', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 3750');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    await page.getByRole('button', { name: 'Revisar ativação de Trwanie', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(16250);
    let own = (await f.view(f.a.request)).encounters![0].participants.find(p => p.characterId === f.owned)!;
    expect(own.trwanie!.active).toBe(true); expect(own.trwanie!.maximumRounds).toBe(5);
    expect(own.anatomy![0].functional).toBe(true); expect(own.anatomy![0].temporaryReconstruction).toBe(true);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(page.getByText(/reconstrução temporária Mestre/)).toBeVisible();
    const other = (await f.view(f.b.request)).encounters![0]; expect(other.participants.find(p => p.characterId === f.owned)!.trwanie ?? null).toBeNull();
    expect(JSON.stringify(other)).not.toMatch(/test-trwanie|trwanie_activated/);
    await page.getByRole('button', { name: 'Revisar encerramento de Trwanie', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 0');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view(f.a.request)).encounters![0].participants.find(p => p.characterId === f.owned)!.trwanie!.active).toBe(false);
    own = (await f.view(f.a.request)).encounters![0].participants.find(p => p.characterId === f.owned)!;
    expect(own.anatomy![0].functional).toBe(false); expect(own.anatomy![0].severity).toBe(3);
    // Fresh round restores reaction/bonus without altering Energy; first activation's overload decays only by the real clock.
    for (let round = 0; round < 2; round++) for (const actorId of [f.owned, f.target, f.secret])
      await f.command(20, { combatChange: { action: 4, actorId, reason: 'Rodada sintética' } });
    await f.command(20, { combatChange: { action: 4, actorId: f.owned, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 2, actorId: f.target, targetId: f.owned, attackId: 'hit', reason: 'Fixture' } });
    await expect(page.getByRole('button', { name: 'Revisar Trwanie Expert como reação', exact: true })).toBeVisible();
    const cursor = (await f.view()).encounters![0].private!.randomCursor;
    await page.getByRole('button', { name: 'Revisar Trwanie Expert como reação', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('Consome uma reação');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view(f.a.request)).encounters![0].reaction!.trwanieCommitted).toBe(true);
    expect((await f.view()).encounters![0].private!.randomCursor).toBe(cursor);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(page.getByText(/Reação já comprometida/)).toBeVisible();
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(12500);
    expect((await f.view(f.a.request)).encounters![0].reaction!.choices).toEqual([0]);
    await f.command(20, { combatChange: { action: 3, actorId: f.owned, defense: 0, physicalRolls: [{ sides: 20, value: 15 }], reason: 'Acerto após escolha Expert' } });
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(600);
    expect((await f.view()).characters.find(c => c.id === f.owned)!.sheet!.resources!.private!.health.trwanie!.impacts).toHaveLength(1);
    for (const actorId of [f.target, f.secret]) await f.command(20, { combatChange: { action: 4, actorId, reason: 'Fixture' } });
    await expect(page.getByRole('button', { name: 'Revisar encerramento de Trwanie', exact: true })).toBeEnabled();
    await page.getByRole('button', { name: 'Revisar encerramento de Trwanie', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(595);
    expect(frames.some(frame => /test-trwanie|trwanie_activated|trwanie_ended/.test(frame))).toBe(false);
    expect(await (await f.b.request.get(`${f.path}/export`)).text()).not.toContain('test-trwanie');
  } finally { await f.close(); }
});


test('Manutenção divina: escolha privada, prévia cancelada, reconexão e liquidação única', async ({ browser }) => {
  const f = await fixture(browser, false, undefined, false, false, false, false, true, true);
  try {
    const page = await f.a.newPage(); const spectator = await f.b.newPage();
    const frames: string[] = [];
    spectator.on('websocket', socket => socket.on('framereceived', frame => frames.push(frame.payload.toString())));
    await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await spectator.goto('/#campaign/' + f.id); await spectator.getByRole('button', { name: 'Combate', exact: true }).click();
    await f.command(20, { combatChange: { action: 30, actorId: f.owned, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 4, actorId: f.owned, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 2, actorId: f.target, targetId: f.owned, attackId: 'hit', reason: 'Fixture' } });
    const reaction = (await f.view(f.a.request)).encounters![0].reaction!;
    expect(reaction.trwanieAvailable).toBe(true);
    await f.command(20, { combatChange: { action: 34, actorId: f.owned, trwanieWindowId: reaction.id, reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 3, actorId: f.owned, defense: 0, physicalRolls: [{ sides: 20, value: 15 }], reason: 'Fixture' } });
    for (const actorId of [f.target, f.secret, f.owned, f.target, f.secret]) await f.command(20, { combatChange: { action: 4, actorId, reason: 'Fixture' } });
    const waiting = await f.view(); const e = waiting.encounters![0]; const offer = e.divineMaintenance!;
    expect(e.round).toBe(2); expect(e.turn).toBeNull(); expect(waiting.timeline!.seconds).toBe(20);
    const sheet = waiting.characters.find(c => c.id === f.owned)!.sheet!;
    expect(sheet.currentEnergy).toBe(500); expect(sheet.currentHp).toBe(600);
    expect(sheet.resources!.private!.health.trwanie!.impacts.flatMap(i => i.components).reduce((sum, c) => sum + c.amount, 0)).toBe(120);
    expect(offer.offer).toMatchObject({ hartowanieCost: 94, trwanieCost: 500, canKeepHartowanie: true, canKeepTrwanie: true, canKeepBoth: false });
    expect((await f.view(f.a.request)).encounters![0].divineMaintenance).toEqual(offer);
    expect((await f.view(f.b.request)).encounters![0].divineMaintenance ?? null).toBeNull();
    expect((await f.combat({ action: 35, divineMaintenanceId: offer.id, divineMaintenancePriority: 2 }, f.owned, f.b.request)).status()).toBe(403);
    const keep = page.getByRole('button', { name: 'Revisar manter Trwanie (500 Energy)', exact: true });
    await expect(keep).toBeVisible();
    await expect(spectator.getByRole('button', { name: /Revisar manter/ })).toHaveCount(0);
    await keep.click(); await expect(page.getByRole('dialog')).toContainText('Energy conhecida: 500');
    await page.keyboard.press('Escape'); await expect(page.getByRole('button', { name: 'Confirmar ação', exact: true })).toHaveCount(0);
    expect(JSON.stringify(await f.view())).toBe(JSON.stringify(waiting));
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(keep).toBeVisible();
    expect((await f.view(f.a.request)).encounters![0].divineMaintenance!.id).toBe(offer.id);
    await keep.click(); await expect(page.getByRole('dialog')).toContainText('Hartowanie termina');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].round).toBe(3);
    const resumed = await f.view(); const next = resumed.encounters![0];
    expect(next.divineMaintenance ?? null).toBeNull(); expect(next.turn!.characterId).toBe(f.owned); expect(resumed.timeline!.seconds).toBe(20);
    const own = next.participants.find(p => p.characterId === f.owned)!;
    expect(own.hartowanieActive).toBe(false); expect(own.trwanie!.active).toBe(true);
    expect(resumed.characters.find(c => c.id === f.owned)!.sheet!.currentEnergy).toBe(0);
    expect(resumed.characters.find(c => c.id === f.owned)!.sheet!.currentHp).toBe(600);
    await expect(keep).toHaveCount(0);
    for (const actorId of [f.owned, f.target, f.secret]) await f.command(20, { combatChange: { action: 4, actorId, reason: 'Fixture' } });
    const ended = await f.view(); const health = ended.characters.find(c => c.id === f.owned)!.sheet!;
    expect(ended.encounters![0].round).toBe(4); expect(ended.timeline!.seconds).toBe(30);
    expect(health.currentHp).toBe(480); expect(health.currentEnergy).toBe(0);
    expect(health.resources!.private!.health.trwanieSettlements).toHaveLength(1);
    expect(frames.some(frame => frame.includes(offer.id))).toBe(false);
    expect(await (await f.b.request.get(`${f.path}/export`)).text()).not.toContain(offer.id);
  } finally { await f.close(); }
});

test('F1: mestre define a recompensa ao criar o encontro, jogador não a vê', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.command(20, { combatChange: { action: 16, reason: 'Fixture' } });
    const page = await f.gm.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await page.getByText('Preparar encontro (mestre)', { exact: true }).click(); const form = page.locator('form').filter({ has: page.getByLabel('Nome do encontro', { exact: true }) });
    await form.getByLabel('Nome do encontro', { exact: true }).fill('Luta com recompensa'); await form.getByLabel('Fonte e decisões do mestre', { exact: true }).fill('Fixture');
    await form.getByText('Modo avançado', { exact: true }).click();
    await form.getByRole('textbox', { name: /^Perfis aprovados/ }).fill(JSON.stringify([f.owned, f.target].map((characterId, i) => ({ characterId, position: { x: i }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', attacks: [{ id: 'hit', name: 'Golpe', source: 'Fixture', version: 'test-1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: 5 }], knownToController: true }] }))));
    await expect(form.getByLabel('Percentual por maestria relevante', { exact: true })).toHaveCount(0);
    await form.getByRole('combobox', { name: /^Tipo/ }).selectOption('1'); await expect(form.getByLabel('XP bruto por maestria relevante', { exact: true })).toBeVisible();
    await form.getByRole('combobox', { name: /^Tipo/ }).selectOption('0'); await form.getByLabel('Percentual por maestria relevante', { exact: true }).fill('0');
    await form.getByRole('button', { name: 'Revisar encontro', exact: true }).click(); await expect(form.locator('..').getByRole('alert')).toContainText('maior que zero');
    await form.getByLabel('Percentual por maestria relevante', { exact: true }).fill('12.5'); await form.getByRole('button', { name: 'Revisar encontro', exact: true }).click(); await expect(form.locator('..').getByRole('alert')).toContainText('Não use ponto');
    const exact = '12,5000000000000000000000001'; await form.getByLabel('Percentual por maestria relevante', { exact: true }).fill(exact); await form.getByRole('button', { name: 'Revisar encontro', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Confirmar encontro?' }); await expect(dialog).toContainText(exact + '%'); await expect(dialog).toContainText('paga no fim do combate');
    await dialog.getByRole('button', { name: 'Criar encontro', exact: true }).click();
    // A tela mostra a recompensa depois que o servidor grava; antes disso a leitura ainda traria o encontro anterior.
    await expect(page.getByText(`Recompensa de maestria: ${exact}% por maestria relevante · paga no fim do combate`, { exact: true })).toBeVisible();
    expect((await f.view()).encounters!.at(-1)!.private!.reward!.amount).toBe(exact.replace(',', '.'));
    const player = await f.a.newPage(); await player.goto('/#campaign/' + f.id); await player.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(player.getByText('Preparado', { exact: false })).toBeVisible(); await expect(player.getByText('Recompensa de maestria')).toHaveCount(0);
    expect(JSON.stringify(await f.view(f.a.request))).not.toContain('reward');
  } finally { await f.close(); }
});

test('D2: mestre lê o registro bruto, zero não é desconhecido e jogador não recebe nada', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.gm.newPage(); await page.goto('/#campaign/' + f.id); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const open = async () => { const panel = page.locator('details.combat-score'); if (!await panel.evaluate(d => (d as HTMLDetailsElement).open)) await panel.locator('summary').first().click(); return panel; };
    const cells = async (who: string) => (await open()).getByRole('row', { name: new RegExp('^' + who) }).getByRole('cell').allTextContents();
    expect(await cells('Duelista A')).toEqual(['0', '0', '0', '0', '0', '0', '0']); await expect(await open()).toContainText('Nenhuma.');
    await expect(await open()).toContainText('Não são pontos');

    const hp = async (id: string) => (await f.view()).characters.find(c => c.id === id)!.sheet!.currentHp!; const before = await hp(f.target);
    await f.command(20, { combatChange: { action: 2, actorId: f.owned, targetId: f.target, attackId: 'hit', reason: 'Fixture' } });
    await f.command(20, { combatChange: { action: 3, actorId: f.target, defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: 19 }] } });
    const dealt = before - await hp(f.target); expect(dealt).toBeGreaterThan(0); const shown = dealt.toLocaleString('pt-BR');
    await expect.poll(() => cells('Duelista A')).toEqual([shown, '0', '0', '0', '0', '0', '0']); expect((await cells('Duelista B'))[2]).toBe(shown);

    // Dano arbitrado: derruba e chega ao limite de falhas. A morte só é declarada no fim do turno, sem autor conhecido.
    const harm = (amount: number) => f.command(18, { targetId: f.target, resourceChange: { action: 6, health: { action: 1, amount, origin: 'Fixture' }, reason: 'Fixture' } });
    const left = await hp(f.target); await harm(left); for (let i = 0; i < 4; i++) await harm(1);
    await f.command(20, { combatChange: { action: 4, actorId: f.owned, reason: 'Fixture' } }); await f.command(20, { combatChange: { action: 4, actorId: f.target, reason: 'Fixture' } });
    const marks = (await open()).getByRole('list', { name: 'Quedas e mortes' }).getByRole('listitem'); await expect(marks).toHaveCount(2);
    await expect(marks.nth(0)).toContainText('Queda de Duelista B'); await expect(marks.nth(0)).toContainText('autoria desconhecida');
    await expect(marks.nth(1)).toContainText('Morte de Duelista B'); await expect(marks.nth(1)).toContainText('causa e autoria desconhecidas'); await expect(marks.nth(1)).not.toContainText('Duelista A');
    await expect(await open()).toContainText(`Dano sem autoria conhecida: ${left.toLocaleString('pt-BR')} efetivo e 4 de excesso`); expect((await cells('Duelista A'))[0]).toBe(shown);

    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); expect((await cells('Duelista A'))[0]).toBe(shown);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.screenshot({ path: '../../.tools/combat-score-mobile.png', fullPage: true }); await page.setViewportSize({ width: 1280, height: 900 }); await (await open()).screenshot({ path: '../../.tools/combat-score.png' });

    const player = await f.a.newPage(); await player.goto('/#campaign/' + f.id); await player.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(player.getByText('Encontro autorizado')).toBeVisible(); await expect(player.getByText('Registro da luta')).toHaveCount(0);
    for (const body of [JSON.stringify(await f.view(f.a.request)), await (await f.a.request.get(f.path + '/export')).text()]) { expect(body).not.toContain('"score"'); expect(body).not.toContain('milestones'); }
  } finally { await f.close(); }
});
