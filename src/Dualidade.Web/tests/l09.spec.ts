import { test, expect, type Browser, type Page } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL sintético.');
async function fixture(browser: Browser, demonic = false, reactive = false, hf1?: 'fortress' | 'fall' | 'priority' | 'klatka') {
  const gm = await browser.newContext(); const owner = await browser.newContext(); const other = await browser.newContext();
  await login(gm.request); const user = await login(owner.request, 'a@dualidade.test'); const third = await login(other.request, 'b@dualidade.test');
  const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `L09 sintética ${crypto.randomUUID()}` });
  expect(create.status()).toBe(200); const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
  const view = async (request = gm.request) => await (await request.get(path)).json() as Mesa;
  async function command(action: number, fields: Record<string, unknown> = {}) {
    if (hf1 && fields.combatChange) fields = { ...fields, combatChange: { reason: 'Fixture HF1 auditada', ...fields.combatChange as Record<string, unknown> } };
    const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(response.status(), await response.text()).toBe(200); return response.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  for (const [context, actor] of [[owner, user], [other, third]] as const) {
    const invite = await command(9, { email: actor.email });
    expect((await post(context.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  }
  const a = (await command(0, { name: 'Controlado L09', campaignVisible: true })).createdId;
  const b = (await command(0, { name: 'Terceiro L09', campaignVisible: false })).createdId;
  const c = hf1 === 'priority' ? (await command(0, { name: 'Primeiro HF1', campaignVisible: false })).createdId : null;
  const d = hf1 === 'priority' ? (await command(0, { name: 'Atacante HF1', campaignVisible: true })).createdId : null;
  const actors = [a, b, ...(c && d ? [c, d] : [])];
  if (c) await command(2, { targetId: c, userId: user.id });
  await command(2, { targetId: a, userId: user.id }); await command(2, { targetId: b, userId: third.id });
  const kinds = [0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 12];
  const pin = (kind: number) => ({ id: `synthetic-racial-${kind}`, version: 'l09-test' });
  const ref: Record<number, number> = { 2: 1500, 3: 300, 4: 400, 5: 400, 7: 500, 8: 800, 9: 2500, 10: 1500, 12: 300 };
  await command(17, { masteryCatalog: kinds.filter(k => ![0, 1, 7].includes(k)).map(k => ({ id: `synthetic-mastery-${k}`, name: `Maestria sintética ${k}`, conventional: false, public: true, source: 'Fixture' })), reason: 'Fixture' });
  for (const targetId of actors) {
    await command(14, { targetId, sheetChange: { action: 0 } });
    await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 1000000 }, attributes: [0, 1, 2, 3, 4, 5].map(kind => ({ kind, naturalValue: kind === 2 ? 320 : kind === 5 ? reactive && targetId === b ? 1000000000 : 100 : 10, naturalBudgetCost: 0, investedPoints: 0 })), reason: 'Fixture' } });
    await command(14, { targetId, sheetChange: { action: 12, currentHp: 1000, currentEnergy: 20000, reason: 'Fixture' } });
    await command(18, { targetId, resourceChange: { action: 0, configuration: { controlLevel: 2, policies: Object.entries(targetId === a ? ref : hf1 === 'priority' && targetId !== d ? { 8: 800 } : reactive ? { 10: 1500 } : {}).map(([kind, referenceCost]) => ({ id: pin(Number(kind)).id + '-pay', manifestationId: pin(Number(kind)).id, name: 'Pagamento sintético', version: '1', category: 0, referenceCost, knownToController: true, source: 'L09_RESERVED_PAYMENT' })).concat(targetId === a ? [{ id: 'klatka-upkeep', manifestationId: pin(9).id, name: 'Manutenção sintética', version: '1', category: 0, referenceCost: 300, knownToController: true, source: 'Fixture', maintenance: true, surchargeApplies: false }] : []) }, reason: 'Fixture' } });
  }
  await command(14, { targetId: a, sheetChange: { action: 14, racialIdentity: { origin: demonic ? 2 : 3, nature: demonic ? 1 : 2, source: 'L09_RESERVED_NATURE' }, reason: 'Fixture' } });
  for (const kind of kinds.filter(k => ![0, 1, 7].includes(k))) await command(14, { targetId: a, sheetChange: { action: 8, masteryId: `synthetic-mastery-${kind}`, rank: 5, reason: 'Fixture' } });
  if (hf1 === 'priority') for (const targetId of [b, c!]) {
    await command(14, { targetId, sheetChange: { action: 14, racialIdentity: { origin: 3, nature: 2, source: 'Fixture HF1' }, reason: 'Fixture' } });
    await command(14, { targetId, sheetChange: { action: 8, masteryId: 'synthetic-mastery-8', rank: 5, reason: 'Fixture' } });
  }
  if (reactive) {
    await command(14, { targetId: b, sheetChange: { action: 14, racialIdentity: { origin: 2, nature: 1, source: 'Fixture reativa' }, reason: 'Fixture' } });
    await command(14, { targetId: b, sheetChange: { action: 8, masteryId: 'synthetic-mastery-10', rank: 5, reason: 'Fixture' } });
  }
  await command(19, { assetChange: { action: 0, catalog: { items: [{ id: 'sword', version: '1', name: 'Espada sintética L09', kind: 0, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 30, weapon: { family: 'long-blades', dice: [{ count: 1, sides: 6 }], allowedAttributes: [0], reachMetres: 2, hands: 1 } }],
    manifestations: kinds.map(kind => ({ ...pin(kind), name: `Capacidade sintética ${kind}`, category: 2, publicDescription: 'Fixture de teste, não cânone', mechanics: 'L09_RESERVED_MECHANICS', source: 'L09_RESERVED_SOURCE', verified: true, visibility: 1,
      origin: { entityKind: 0 }, access: { requirements: [], eligible: true, known: true, ...(![0, 1, 7].includes(kind) ? { masteryId: `synthetic-mastery-${kind}` } : {}) },
      activation: { kind: kind <= 1 ? 1 : 0, actionCost: kind <= 1 ? 'free' : [2, 5].includes(kind) ? 'movement' : [3, 4].includes(kind) ? 'bonus' : [8,10].includes(kind) ? 'reaction' : 'main' },
      targeting: { targets: 'self', resolution: 4, racial: { kind, ...(kind === 1 ? { requiredRegions: ['wings'] } : {}), ...(kind === 9 ? { barrier: { body: { width: 6, depth: 6, height: 6 }, thickness: .1, source: 'Fixture', blocksVision: false, blocksMovement: true, blocksEffect: true } } : {}) } }, duration: { unit: 'manual' }, effects: [], energyPolicyIds: ref[kind] ? [pin(kind).id + '-pay'] : [], maintenancePolicyIds: kind === 9 ? ['klatka-upkeep'] : [] })) }, reason: 'Fixture' } });
  await command(20, { combatChange: { action: 0, name: 'Arsenal sintético', reason: 'Fixture', profiles: actors.map((characterId, i) => ({ characterId, ...(hf1 === 'priority' ? { team: characterId === d ? 'red' : 'blue' } : {}), position: { x: hf1 === 'priority' ? i : hf1 === 'klatka' ? i * 2.8 : hf1 ? i : reactive ? i : i * 10 }, source: 'Fixture', manualGeometryApproved: true, pendingAllocationApproval: 'Fixture', anatomy: [{ id: 'wings', name: 'Asas sintéticas' }], attacks: [{ id: 'hit', name: 'Golpe sintético', source: 'Fixture', version: '1', attribute: 0, dice: [], fixedDamage: [{ type: 0, amount: hf1 === 'fortress' ? 500 : hf1 === 'fall' ? 800 : 1 }], accuracyBonus: hf1 ? 100 : 0, ...(hf1 === 'fall' || hf1 === 'priority' ? { melee: false, reachMetres: 20, anatomyCompatible: hf1 === 'fall' } : {}), knownToController: true }], ...(i === 0 ? { racialCapabilities: kinds.map(pin) } : hf1 === 'priority' && characterId !== d ? { racialCapabilities: [pin(8)] } : reactive ? { racialCapabilities: [pin(10)] } : {}) })) } });
  await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: actors.toSorted().map(characterId => ({ sides: 20, value: hf1 === 'priority' ? characterId === c ? 20 : characterId === a ? 15 : characterId === b ? 10 : 1 : characterId === a ? 20 : 1 })) } });
  const openMap = async () => {
    await command(21, { arenaChange: { action: 0, definition: { id: 'racial-map', version: '1', name: 'Mapa L09', source: 'Fixture', bounds: { minimum: { x: -20, y: -20, z: 0 }, maximum: { x: 100, y: 100, z: 30 } }, settings: { resolution: 1 }, entities: [] }, reason: 'Fixture' } });
    await command(21, { arenaChange: { action: 1, mapId: 'racial-map', mapVersion: '1', encounterId: (await view()).encounters![0].id, profiles: [a, b].map((characterId, i) => ({ characterId, body: { width: 1, depth: 1, height: 2 }, modes: [0], source: 'Fixture', publicPosition: true, ...(i === 0 ? { racialFlight: pin(1) } : {}) })), reason: 'Fixture' } });
  };
  const combat = async (page: Page) => { await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click(); };
  const sheet = (m: Mesa) => m.characters.find(c => c.id === a)!.sheet!;
  return { gm, owner, other, user, id, path, a, b, c, d, view, command, pin, openMap, combat, sheet, close: () => Promise.allSettled([gm.close(), owner.close(), other.close()]) };
}

test('L09: Doskonałość com prévia, cancelamento, escolha, replay, reconexão e sigilo', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); const spectator = await f.other.newPage(); const frames: string[] = [];
    spectator.on('websocket', socket => socket.on('framereceived', frame => frames.push(String(frame.payload))));
    await f.combat(page); await f.combat(spectator);
    const use = page.getByRole('button', { name: 'Revisar Capacidade sintética 2', exact: true });
    await expect(use).toBeVisible(); await expect(spectator.getByRole('region', { name: 'Arsenal racial' })).toHaveCount(0);
    const before = JSON.stringify(await f.view()); await use.click(); await expect(page.getByRole('dialog')).toContainText('1875');
    await page.keyboard.press('Escape'); expect(JSON.stringify(await f.view())).toBe(before);
    let sent: Record<string, unknown> | undefined; page.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as Record<string, unknown>; });
    await use.click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    const end = page.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 2', exact: true }); await expect(end).toBeVisible();
    expect(f.sheet(await f.view()).currentEnergy).toBe(18125); expect((await f.view()).encounters![0].turn!.movementRemaining).toBe(0);
    expect((await post(f.owner.request, `${f.path}/commands`, sent)).status()).toBe(200);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); await expect(end).toBeVisible();
    await end.click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click(); await expect(end).toHaveCount(0);
    expect(f.sheet(await f.view()).currentEnergy).toBe(18125);
    for (const raw of [JSON.stringify(await f.view(f.other.request)), await (await f.other.request.get(`${f.path}/export`)).text(), frames.join('')]) expect(raw).not.toMatch(/synthetic-racial|Capacidade sintética|L09_RESERVED|randomCursor|"seed"/);
    await f.command(4, { targetId: f.a, userId: f.user.id }); expect((await post(f.owner.request, `${f.path}/commands`, sent)).status()).toBe(403);
  } finally { await f.close(); }
});

test('L09: voo vertical racial e teleporte validam movimento e destino pelo servidor', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.openMap(); const page = await f.owner.newPage(); await page.goto(`/#campaign/${f.id}`); await page.getByRole('button', { name: 'Arena', exact: true }).click();
    await page.getByLabel('Destino X', { exact: true }).fill('0'); await page.getByLabel('Destino Y', { exact: true }).fill('0'); await page.getByLabel('Destino Z', { exact: true }).fill('3');
    await page.getByLabel('Modo de movimento').selectOption('1'); await page.getByRole('button', { name: 'Revisar trajeto', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.a)!.position.z).toBe(3);
    expect(f.sheet(await f.view()).currentEnergy).toBe(20000);
    // O restante insuficiente da ação de movimento não financia Przeskok.
    await f.combat(page); const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 5' });
    await card.getByLabel('Destino X').fill('5'); await card.getByRole('button', { name: 'Revisar Capacidade sintética 5' }).click();
    await expect(page.getByRole('alert')).toContainText('Não foi possível concluir a solicitação.');
    await expect(page.getByRole('dialog')).toHaveCount(0); expect(f.sheet(await f.view()).currentEnergy).toBe(20000);
  } finally { await f.close(); }
});

test('L09: Zbrojownia cria peça independente, ataque convencional e dissipa sem reembolso', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 7' });
    await card.getByLabel('Modelo de arma aprovado').selectOption(JSON.stringify(['sword', '1']));
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 7' }).click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    const dissolve = card.getByRole('button', { name: 'Revisar dissipar Espada sintética L09' }); await expect(dissolve).toBeVisible();
    const active = await f.view(); expect(f.sheet(active).currentEnergy).toBe(19375);
    const item = active.assets!.items.find(i => i.name === 'Espada sintética L09')!; expect(item.quantity).toBe(1); expect(item.exactIntegrity).toBe(700);
    expect(active.encounters![0].profiles.find(p => p.characterId === f.a)!.attacks.some(a => a.weaponId === item.id)).toBe(true);
    await dissolve.click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click(); await expect(dissolve).toHaveCount(0);
    expect(f.sheet(await f.view()).currentEnergy).toBe(19375); expect((await f.view()).assets!.items.find(i => i.id === item.id)!.destroyed).toBe(true);
  } finally { await f.close(); }
});

test('L09: Blutspur não mostra indicação na prévia nem concede identidade ou ficha do alvo', async ({ browser }) => {
  const f = await fixture(browser, true);
  try {
    await f.command(19, { assetChange: { action: 41, reason: 'Fixture', bloodSample: { id: 'blood', holderId: f.a, targetId: f.b, source: 'L09_RESERVED_BLOOD', commandId: '00000000-0000-0000-0000-000000000000' } } });
    const page = await f.owner.newPage(); await f.combat(page); const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 3' });
    await card.getByLabel('Amostra registrada').selectOption('blood'); await card.getByRole('button', { name: 'Revisar Capacidade sintética 3' }).click();
    await expect(page.getByRole('dialog')).toBeVisible(); await expect(card.getByRole('status')).toHaveCount(0); await page.keyboard.press('Escape'); await expect(page.getByRole('dialog')).toHaveCount(0);
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 3' }).click(); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByRole('status')).toContainText('Localização autorizada: (10, 0, 0)');
    expect(f.sheet(await f.view()).currentEnergy).toBe(19625);
    expect(JSON.stringify(await f.view(f.owner.request))).not.toMatch(/L09_RESERVED|"name":"Terceiro L09"/);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click(); await expect(card.getByRole('status')).toContainText('Localização autorizada');
  } finally { await f.close(); }
});

test('L09-QA: Doskonałość Expert usa bônus pela interface, mantém movimento e reconecta', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 2' });
    const before = (await f.view()).encounters![0].turn!.movementRemaining;
    await card.getByLabel('Usar ação bônus').check(); await card.getByRole('button', { name: 'Revisar Capacidade sintética 2', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 2' })).toBeVisible();
    expect((await f.view()).encounters![0].turn!.movementRemaining).toBe(before);
    expect((await f.view()).encounters![0].turn!.bonusAvailable).toBe(false);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(card.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 2' })).toBeVisible();
  } finally { await f.close(); }
});

test('L09-QA: Fortaleza persistente confirma ação principal e preserva escudo na reconexão', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 8' });
    await card.getByLabel('Fortaleza persistente (ação principal)').check();
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 8', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('2000');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 8' })).toBeVisible();
    expect(f.sheet(await f.view()).currentEnergy).toBe(18000);
    expect((await f.view()).encounters![0].turn!.mainAvailable).toBe(false);
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    await expect(card.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 8' })).toBeVisible();
  } finally { await f.close(); }
});

test('L09-QA: Klatka contra terceiro abre resistência persistente autorizada sem gastar reação', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.openMap(); const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 9' });
    await card.getByLabel('Destino X', { exact: true }).fill('10');
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 9', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    const victim = await f.other.newPage(); await f.combat(victim);
    await expect(victim.getByText('Resistência à formação de Klatka', { exact: true })).toBeVisible();
    await victim.reload(); await victim.getByRole('button', { name: 'Combate', exact: true }).click();
    await victim.getByRole('button', { name: 'Revisar posicionamento da formação', exact: true }).click();
    await victim.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(victim.getByText('Resistência à formação de Klatka', { exact: true })).toHaveCount(0);
    expect((await f.view()).encounters![0].participants.find(p => p.characterId === f.b)!.reactionsRemaining).toBe(1);
  } finally { await f.close(); }
});

test('L09-QA: Rozbicie mundano resolve alvo autorizado pelo mestre com prévia e sigilo', async ({ browser }) => {
  const f = await fixture(browser);
  try {
    await f.openMap();
    await f.command(21, { arenaChange: { action: 2, reason: 'Arbitragem sintética auditada', entity: { id: 'mundane-ui', name: 'Objeto mundano sintético', source: 'Fonte reservada', position: { x: 1, y: 0, z: 0 }, body: { width: 1, depth: 1, height: 2 }, integrity: 100, public: true, properties: ['mundane'], rupture: { id: 'approval-ui', referenceCost: 500, difficulty: 0, maximumIntegrity: 100, source: 'Fonte reservada', reason: 'Razão reservada' } } } });
    const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 12' });
    await card.getByLabel('Construção ao toque').selectOption('mundane-ui');
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 12', exact: true }).click();
    await expect(page.getByRole('dialog')).toContainText('625');
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByLabel('Construção ao toque').locator('option[value="mundane-ui"]')).toHaveCount(0);
    expect(f.sheet(await f.view()).currentEnergy).toBe(19375);
    expect(JSON.stringify(await f.view(f.owner.request))).not.toMatch(/Fonte reservada|Razão reservada/);
  } finally { await f.close(); }
});

test('L09-QA: Höllenschrei e Cisza usam decisões reais de interface persistentes após reconexão', async ({ browser }) => {
  const f = await fixture(browser, false, true);
  try {
    const owner = await f.owner.newPage(); await f.combat(owner);
    const card = owner.getByRole('article', { name: 'Capacidade Capacidade sintética 4' });
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 4', exact: true }).click();
    await owner.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByRole('button', { name: 'Revisar encerrar Capacidade sintética 4' })).toBeVisible();
    await f.command(20, { combatChange: { action: 2, actorId: f.a, targetId: f.b, attackId: 'hit', reason: 'Fixture' } });
    const reactor = await f.other.newPage(); await f.combat(reactor);
    await reactor.getByRole('button', { name: 'Revisar Capacidade sintética 10', exact: true }).click();
    await reactor.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(owner.getByText('Proteção da concentração pendente', { exact: true })).toBeVisible();
    await owner.reload(); await owner.getByRole('button', { name: 'Combate', exact: true }).click();
    await owner.getByRole('button', { name: 'Revisar rerrolagem de Cisza', exact: true }).click();
    await owner.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(owner.getByText('Proteção da concentração pendente', { exact: true })).toHaveCount(0);
    expect(f.sheet(await f.view()).currentEnergy).toBe(19500);
    expect((await f.view()).characters.find(c => c.id === f.b)!.sheet!.currentEnergy).toBe(18125);
  } finally { await f.close(); }
});

test('L09-HF1: Fortaleza suporta três impactos e Bastion convencional a reforça pela interface', async ({ browser }) => {
  const f = await fixture(browser, false, false, 'fortress');
  try {
    const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 8' });
    await card.getByLabel('Fortaleza persistente (ação principal)').check();
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 8', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(card.getByRole('status')).toContainText('800');
    await f.command(20, { combatChange: { action: 4, actorId: f.a } });
    await f.command(20, { combatChange: { action: 2, actorId: f.b, targetId: f.a, attackId: 'hit' } });
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 8', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => f.sheet(await f.view()).currentEnergy).toBe(16750);
    await f.command(20, { combatChange: { action: 3, actorId: f.a, physicalRolls: [{ sides: 20, value: 10 }], reason: 'Fixture: impacto não crítico' } });
    await expect(card.getByRole('status')).toContainText('700'); expect(f.sheet(await f.view()).currentHp).toBe(1000);
    const gm = await f.gm.newPage(); await f.combat(gm); await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: impacto não crítico');
    await gm.getByText('Dados físicos e primeiro Eco', { exact: true }).click();
    for (const [capacity, hp] of [[200, 1000], [0, 700]]) {
      await f.command(20, { combatChange: { action: 4, actorId: f.b } });
      await f.command(20, { combatChange: { action: 4, actorId: f.a } });
      await f.command(20, { combatChange: { action: 2, actorId: f.b, targetId: f.a, attackId: 'hit' } });
      await gm.getByLabel('Rolagens físicas (JSON)').fill('[{"sides":20,"value":10}]');
      await gm.getByRole('button', { name: 'Revisar reação', exact: true }).click();
      await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
      await expect.poll(async () => (await f.view()).encounters![0].reaction).toBeNull();
      expect(f.sheet(await f.view()).currentHp).toBe(hp);
      if (capacity) await expect(card.getByRole('status')).toContainText(String(capacity));
      else await expect(card.getByRole('status')).toHaveCount(0);
    }
    await page.reload(); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    expect(f.sheet(await f.view()).currentEnergy).toBe(16750);
  } finally { await f.close(); }
});

test('L09-HF1: Klatka resolve corpo parcialmente intersectado após reconexão e conserva replay', async ({ browser }) => {
  const f = await fixture(browser, false, false, 'klatka');
  try {
    await f.openMap(); const page = await f.owner.newPage(); await f.combat(page);
    const card = page.getByRole('article', { name: 'Capacidade Capacidade sintética 9' });
    await card.getByRole('button', { name: 'Revisar Capacidade sintética 9', exact: true }).click();
    await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    const victim = await f.other.newPage(); await f.combat(victim);
    await expect(victim.getByText('O corpo completo deve ficar dentro da estrutura.', { exact: false })).toBeVisible();
    await victim.reload(); await victim.getByRole('button', { name: 'Combate', exact: true }).click();
    let sent: unknown; victim.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as unknown; });
    await victim.getByRole('button', { name: 'Revisar posicionamento da formação', exact: true }).click();
    await victim.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect(victim.getByText('Resistência à formação de Klatka', { exact: true })).toHaveCount(0);
    const state = await f.view(); const body = state.arena!.tokens.find(t => t.characterId === f.b)!;
    expect(body.position.x + body.body.width / 2).toBeLessThanOrEqual(3); expect(body.position.x - body.body.width / 2).toBeGreaterThanOrEqual(-3);
    expect(state.characters.find(c => c.id === f.b)!.sheet!.currentHp).toBe(1000);
    expect((await post(f.other.request, `${f.path}/commands`, sent)).status()).toBe(200);
    expect(JSON.stringify(await f.view())).toBe(JSON.stringify(state));
  } finally { await f.close(); }
});

test('L09-HF1: ataque incapacita asas depois de voo legítimo e liquida uma queda sem Derrubado', async ({ browser }) => {
  const f = await fixture(browser, false, false, 'fall');
  try {
    await f.openMap(); const owner = await f.owner.newPage(); await owner.goto(`/#campaign/${f.id}`); await owner.getByRole('button', { name: 'Arena', exact: true }).click();
    await owner.getByLabel('Destino Z', { exact: true }).fill('4'); await owner.getByLabel('Modo de movimento').selectOption('1');
    await owner.getByRole('button', { name: 'Revisar trajeto', exact: true }).click(); await owner.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    await expect.poll(async () => (await f.view()).arena!.tokens.find(t => t.characterId === f.a)!.position.z).toBe(4);
    await f.command(20, { combatChange: { action: 4, actorId: f.a } });
    const attacker = await f.other.newPage(); await attacker.goto(`/#campaign/${f.id}`); await attacker.getByRole('button', { name: 'Arena', exact: true }).click();
    await attacker.getByLabel('Alvo localizado').selectOption(f.a); await attacker.getByRole('button', { name: 'Revisar movimento e ataque', exact: true }).click();
    await attacker.getByRole('button', { name: 'Confirmar arena', exact: true }).click();
    const gm = await f.gm.newPage(); await f.combat(gm); await gm.getByLabel('Motivo da ação', { exact: true }).fill('Fixture: ataque nas asas e queda causal');
    await gm.getByText('Dados físicos e primeiro Eco', { exact: true }).click(); await gm.getByLabel('Rolagens físicas (JSON)').fill('[{"sides":20,"value":10},{"sides":20,"value":1}]');
    let sent: unknown; gm.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as unknown; });
    await gm.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await gm.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => f.sheet(await f.view()).currentHp).toBe(190);
    const state = await f.view(); const target = state.encounters![0].participants.find(p => p.characterId === f.a)!;
    expect(target.anatomy![0].functional).toBe(false); expect(target.position.z).toBe(0); expect(target.conditions?.some(c => c.definitionId === 'prone')).toBe(false);
    expect(state.encounters![0].events.filter(e => e.kind === 'racial_fall_settled')).toHaveLength(1);
    expect((await post(f.gm.request, `${f.path}/commands`, sent)).status()).toBe(200);
    await gm.reload(); await gm.getByRole('button', { name: 'Combate', exact: true }).click(); expect(JSON.stringify(await f.view())).toBe(JSON.stringify(state));
    await gm.screenshot({ path: '../../.tools/l09hf1-browser-fall.png', fullPage: true });
  } finally { await f.close(); }
});

test('L09-HF1: três reatores seguem iniciativa e mantêm a decisão entre reconexões', async ({ browser }) => {
  const f = await fixture(browser, false, false, 'priority');
  try {
    for (const actorId of [f.c!, f.a, f.b]) await f.command(20, { combatChange: { action: 4, actorId } });
    await f.command(20, { combatChange: { action: 2, actorId: f.d!, targetId: f.a, attackId: 'hit' } });
    const first = await f.owner.newPage(); const last = await f.other.newPage(); await f.combat(first); await f.combat(last);
    expect((await f.view()).encounters![0].reaction!.reactorId).toBe(f.c);
    await expect(last.getByRole('button', { name: 'Revisar reação', exact: true })).toHaveCount(0);
    let sent: unknown; first.on('request', r => { if (r.url().endsWith('/commands')) sent = r.postDataJSON() as unknown; });
    await first.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await first.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].reaction!.reactorId).toBe(f.a);
    expect((await post(f.owner.request, `${f.path}/commands`, sent)).status()).toBe(200);
    await first.reload(); await first.getByRole('button', { name: 'Combate', exact: true }).click();
    await first.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await first.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].reaction!.reactorId).toBe(f.b);
    await last.reload(); await last.getByRole('button', { name: 'Combate', exact: true }).click();
    await last.getByRole('button', { name: 'Revisar reação', exact: true }).click(); await last.getByRole('button', { name: 'Confirmar ação', exact: true }).click();
    await expect.poll(async () => (await f.view()).encounters![0].reaction).toBeNull();
    expect(f.sheet(await f.view()).currentEnergy).toBe(20000);
  } finally { await f.close(); }
});
