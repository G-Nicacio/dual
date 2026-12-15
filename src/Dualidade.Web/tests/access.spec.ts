import { test, expect, type Browser, type APIRequestContext } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
type View = { revision: number; characters: { id: string; name: string; shortcutId: string | null; playerNotes: string | null }[]; entries: { id: string }[] };
async function setup(browser: Browser) {
  const gm = await browser.newContext(); const a = await browser.newContext(); const b = await browser.newContext();
  const master = await login(gm.request); const playerA = await login(a.request, 'a@dualidade.test'); const playerB = await login(b.request, 'b@dualidade.test');
  const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Teste ${crypto.randomUUID()}` });
  expect(created.status()).toBe(200); const campaign = ((await created.json()) as { id: string }).id;
  const path = `/api/campaigns/${campaign}`;
  async function view(request = gm.request) { const response = await request.get(path); expect(response.status()).toBe(200); return response.json() as Promise<View>; }
  async function command(action: number, fields: Record<string, unknown> = {}) {
    const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
    expect(response.status(), await response.text()).toBe(200); return response.json() as Promise<{ createdId: string; inviteCode: string }>;
  }
  for (const [request, player] of [[a.request, playerA], [b.request, playerB]] as const) {
    const invite = await command(9, { email: player.email });
    expect((await post(request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
  }
  const owned = (await command(0, { name: 'Ficha atribuída A', gmNotes: 'ONLY_GM_MARKER' })).createdId;
  const other = (await command(0, { name: 'Ficha pública B', campaignVisible: true })).createdId;
  const alternate = (await command(0, { name: 'Ficha alternativa' })).createdId;
  const secret = (await command(0, { name: 'UNSEEN_CHARACTER_MARKER', gmNotes: 'ONLY_GM_MARKER' })).createdId;
  await command(2, { targetId: owned, userId: playerA.id }); await command(2, { targetId: other, userId: playerB.id });
  await command(3, { targetId: alternate, userId: playerA.id });
  await command(1, { targetId: owned, shortcutId: alternate, playerNotes: 'Registro A independente' });
  await command(1, { targetId: alternate, shortcutId: secret, playerNotes: 'Registro alternativo independente' });
  return { gm, a, b, master, playerA, playerB, campaign, path, command, view, owned, other, alternate, secret,
    close: async () => { await Promise.all([gm.close(), a.close(), b.close()]); } };
}

test('S001–S003: objetos, campos, enumeração, busca, exportação e toda ação mutável', async ({ browser }) => {
  const f = await setup(browser);
  try {
    const snapshot = await f.view(f.a.request); const text = JSON.stringify(snapshot);
    expect(text).not.toContain(f.secret); expect(text).not.toContain('UNSEEN_CHARACTER_MARKER'); expect(text).not.toContain('ONLY_GM_MARKER');
    expect(snapshot.characters.find(c => c.id === f.owned)?.shortcutId).toBe(f.alternate);
    expect(snapshot.characters.find(c => c.id === f.alternate)?.shortcutId).toBeNull();
    expect(snapshot.characters.find(c => c.id === f.other)?.playerNotes).toBeNull();
    const missing = await f.a.request.get(`${f.path}/characters/${crypto.randomUUID()}`);
    const hidden = await f.a.request.get(`${f.path}/characters/${f.secret}`);
    expect(hidden.status()).toBe(404); expect(await hidden.text()).toBe(await missing.text());
    expect(hidden.headers()['cache-control']).toBe('no-store');
    for (let surface = 0; surface < 6; surface++) {
      const entry = await f.command(6, { name: `UNSEEN_ENTRY_${surface}`, body: 'UNSEEN_BODY', surface });
      expect((await f.a.request.get(`${f.path}/entries/${entry.createdId}`)).status()).toBe(404);
    }
    const search = await f.a.request.get(`${f.path}/search?q=UNSEEN`);
    expect(await search.json()).toEqual({ characters: [], entries: [] });
    const exported = await f.a.request.get(`${f.path}/export`);
    expect(await exported.text()).not.toMatch(/UNSEEN|ONLY_GM_MARKER/);
    expect((await f.a.request.get(`${f.path}/audit`)).status()).toBe(403);
    for (let action = 0; action <= 21; action++) {
      const result = await post(f.a.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action, targetId: f.other, userId: f.playerB.id, name: 'forjado', sheetChange: action === 14 ? { action: 0 } : undefined, resourceChange: action === 18 ? { action: 2, policyIds: ['fixture'] } : undefined, assetChange: action === 19 ? { action: 0 } : undefined, combatChange: action === 20 ? { action: 0 } : undefined, arenaChange: action === 21 ? { action: 0 } : undefined });
      expect(result.status(), `action ${action}`).toBe(action === 10 ? 404 : 403);
    }
    expect((await post(f.a.request, `${f.path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 1, targetId: f.owned, actorId: f.master.id })).status()).toBe(400);
    const foreign = await post(f.b.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: 'Campanha externa' });
    const foreignId = ((await foreign.json()) as { id: string }).id;
    expect((await f.a.request.get(`/api/campaigns/${foreignId}`)).status()).toBe(404);
    expect((await post(f.a.request, `/api/campaigns/${foreignId}/commands`, { action: 0, expectedRevision: 0, commandId: crypto.randomUUID(), name: 'invasão' })).status()).toBe(404);
    const list = await (await f.a.request.get('/api/campaigns')).text(); expect(list).not.toContain(foreignId);
    const before = JSON.stringify(await f.view(f.a.request));
    await f.command(1, { targetId: f.secret, gmNotes: 'CHANGED_SECRET' });
    expect(JSON.stringify(await f.view(f.a.request))).toBe(before);
    // Navegação direta produz a mesma página para segredo e UUID inexistente.
    const direct = await f.a.newPage();
    await direct.goto(`/#campaign/${f.campaign}/character/${f.secret}`);
    await expect(direct.getByRole('status')).toHaveText('Não encontramos este recurso.');
    await direct.goto(`/#campaign/${f.campaign}/character/${crypto.randomUUID()}`);
    await expect(direct.getByRole('status')).toHaveText('Não encontramos este recurso.');
    // Sessão é revogável no servidor, mesmo com replay de cookie roubado antes do logout.
    const oldState = await f.a.storageState(); await post(f.a.request, '/api/auth/logout', {});
    const replay = await browser.newContext({ storageState: oldState });
    expect((await replay.request.get('/api/auth/me')).status()).toBe(401); await replay.close();
    expect((await f.b.request.post('/api/auth/logout', { data: {} })).status()).toBe(400);
  } finally { await f.close(); }
});

test('S004–S005: hub aberto, revogação, reconnect e fichas independentes', async ({ browser }) => {
  const f = await setup(browser);
  try {
    const page = await f.a.newPage(); const frames: string[] = [];
    page.on('websocket', ws => ws.on('framereceived', frame => frames.push(String(frame.payload))));
    await page.goto('/');
    const campaignName = ((await (await f.a.request.get('/api/campaigns')).json()) as { id: string; name: string }[]).find(c => c.id === f.campaign)!.name;
    await page.getByRole('button', { name: campaignName, exact: true }).click();
    await page.getByRole('button', { name: 'Ficha atribuída A Disponível para controle' }).click();
    await expect(page.getByLabel('Notas do controlador')).toHaveValue('Registro A independente');
    await page.getByRole('button', { name: 'Abrir ficha vinculada' }).click();
    await expect(page.getByRole('heading', { name: 'Ficha alternativa', exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Abrir ficha vinculada' })).toHaveCount(0);
    expect((await f.view(f.a.request)).characters.find(c => c.id === f.owned)?.playerNotes).toBe('Registro A independente');
    await f.command(4, { targetId: f.alternate, userId: f.playerA.id });
    await expect(page.getByRole('status')).toHaveText('Não encontramos este recurso.');
    const afterRevocation = frames.length;
    await f.command(1, { targetId: f.alternate, publicNotes: 'AFTER_REVOKE_MARKER' });
    await f.command(1, { targetId: f.other, publicNotes: 'BARRIER_VISIBLE' });
    await expect.poll(() => frames.slice(afterRevocation).join('')).toContain('BARRIER_VISIBLE');
    expect(frames.slice(afterRevocation).join('')).not.toContain('AFTER_REVOKE_MARKER');
    expect(frames.slice(afterRevocation).join('')).not.toContain(f.alternate);
    expect(frames.join('')).not.toMatch(/UNSEEN_CHARACTER_MARKER|ONLY_GM_MARKER/);
    await page.reload();
    await expect(page.getByRole('button', { name: 'Ficha atribuída A Disponível para controle' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Ficha alternativa' })).toHaveCount(0);
    await f.command(5, { userId: f.playerA.id });
    await expect(page.getByRole('alert')).toContainText('Não encontramos este recurso.');
    expect((await f.a.request.get(f.path)).status()).toBe(404);
    await page.screenshot({ path: '../../.tools/phase01-revoked.png', fullPage: true });
  } finally { await f.close(); }
});

test('login por teclado, visão do mestre, ajuda filtrada e assinatura negada uniforme', async ({ browser }) => {
  const f = await setup(browser);
  try {
    const help = await f.command(6, { name: 'Ajuda compartilhada', body: 'Texto autorizado', surface: 4 });
    await f.command(7, { targetId: help.createdId, userId: f.playerA.id });
    expect((await f.view(f.a.request)).entries.map(e => e.id)).toContain(help.createdId);
    expect((await f.view(f.b.request)).entries.map(e => e.id)).not.toContain(help.createdId);
    await f.command(8, { targetId: help.createdId, userId: f.playerA.id });
    expect((await f.view(f.a.request)).entries.map(e => e.id)).not.toContain(help.createdId);
    await f.command(13, { targetId: help.createdId, campaignVisible: true });
    expect((await f.view(f.b.request)).entries.map(e => e.id)).toContain(help.createdId);
    await f.command(13, { targetId: help.createdId, campaignVisible: false });
    expect((await f.view(f.b.request)).entries.map(e => e.id)).not.toContain(help.createdId);
    const page = await f.gm.newPage(); await page.goto('/');
    await page.getByRole('button', { name: ((await (await f.gm.request.get('/api/campaigns')).json()) as { id: string; name: string }[]).find(c => c.id === f.campaign)!.name, exact: true }).click();
    await expect(page.getByText('VISÃO DO MESTRE')).toBeVisible();
    await page.screenshot({ path: '../../.tools/phase01-master.png', fullPage: true });
    const outsider = await f.a.newPage(); await outsider.goto('/');
    async function subscribe(request: APIRequestContext, campaign: string) {
      // Apenas obter a página autenticada; o protocolo abaixo é o transporte real do SignalR.
      expect((await request.get('/api/auth/me')).status()).toBe(200);
      return outsider.evaluate(async id => {
        const negotiate = await (await fetch('/hubs/campaigns/negotiate?negotiateVersion=1', { method: 'POST' })).json() as { connectionToken: string };
        return new Promise<string>((resolve, reject) => {
          const ws = new WebSocket(`ws://${location.host}/hubs/campaigns?id=${encodeURIComponent(negotiate.connectionToken)}`);
          const timer = setTimeout(() => { ws.close(); reject(new Error('Hub timeout')); }, 5000);
          ws.onopen = () => ws.send(JSON.stringify({ protocol: 'json', version: 1 }) + '\u001e');
          let invoked = false;
          ws.onmessage = event => {
            for (const raw of String(event.data).split('\u001e').filter(Boolean)) {
              const message = JSON.parse(raw) as { type?: number; error?: string };
              if (!invoked && message.type === undefined) { invoked = true; ws.send(JSON.stringify({ type: 1, invocationId: '1', target: 'Subscribe', arguments: [id] }) + '\u001e'); }
              if (message.type === 3) { clearTimeout(timer); ws.close(); resolve(message.error ?? 'ok'); }
            }
          };
        });
      }, campaign);
    }
    const foreign = await post(f.b.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: 'Outra mesa para hub' });
    const foreignId = ((await foreign.json()) as { id: string }).id;
    const hidden = await subscribe(f.a.request, foreignId); const missing = await subscribe(f.a.request, crypto.randomUUID());
    expect(hidden).toContain('not_found'); expect(hidden).toBe(missing);
    const loggedOut = await browser.newContext(); const loginPage = await loggedOut.newPage(); await loginPage.goto('/');
    await loginPage.getByLabel('E-mail', { exact: true }).fill('a@dualidade.test');
    await loginPage.getByLabel('Senha', { exact: true }).fill('local_fixture_only_42!');
    await loginPage.getByRole('button', { name: 'Entrar', exact: true }).focus(); await loginPage.keyboard.press('Enter');
    await expect(loginPage.getByRole('button', { name: 'Sair', exact: true })).toBeVisible();
    await loginPage.setViewportSize({ width: 390, height: 844 }); await loginPage.screenshot({ path: '../../.tools/phase01-mobile.png', fullPage: true });
    expect(await loginPage.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await loggedOut.close();
  } finally { await f.close(); }
});

test('resposta perdida após commit repete o comando original mesmo com revisão nova pelo hub', async ({ browser }) => {
  const f = await setup(browser);
  try {
    const page = await f.gm.newPage(); const keys: string[] = [];
    await page.route(`**${f.path}/commands`, async route => {
      const body = route.request().postDataJSON() as { action: number; commandId: string; name?: string };
      if (body.action === 0 && body.name === 'Criada uma vez') {
        keys.push(body.commandId);
        const response = await route.fetch();
        expect(response.status()).toBe(200);
        if (keys.length === 1) await route.abort('failed'); else await route.fulfill({ response });
      } else await route.continue();
    });
    await page.goto(`/#campaign/${f.campaign}`);
    await page.getByText('Nova ficha independente', { exact: true }).click();
    await page.getByLabel('Nome da nova ficha', { exact: true }).fill('Criada uma vez');
    await page.getByRole('button', { name: 'Criar ficha', exact: true }).click();
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Criada uma vez Disponível para controle' })).toBeVisible();
    await page.getByRole('button', { name: 'Criar ficha', exact: true }).click();
    await expect.poll(() => keys.length).toBe(2);
    expect(keys[0]).toBe(keys[1]);
    expect((await f.view()).characters.filter(c => c.name === 'Criada uma vez')).toHaveLength(1);
  } finally { await f.close(); }
});
