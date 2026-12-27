import { test, expect, type Page } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

const id = '00000000-0000-4000-8000-000000000072';
const other = '00000000-0000-4000-8000-000000000073';
const view: Mesa = { id, name: 'Mesa que voltou', isGameMaster: false, revision: null, characters: [], entries: [], notifications: [], members: [], invites: [], talentCatalog: [], masteryRankCosts: null, masteryCatalog: null } as unknown as Mesa;
// refuse decide, a cada tentativa, se a entrada falha: 503, 401 ou nada.
async function table(page: Page, refuse: (attempt: number) => number) {
  const seen = { attempts: 0, sockets: 0, open: 0, subscriptions: [] as string[] };
  await page.route('**/api/auth/me', route => route.fulfill({ json: { id: 'fixture-user', displayName: 'Fixture', email: 'fixture@dualidade.test' } }));
  await page.route('**/api/campaigns', route => route.fulfill({ json: [{ id, name: 'Fixture' }, { id: other, name: 'Outra' }] }));
  await page.route('**/api/auth/logout', route => route.fulfill({ status: 204 }));
  await page.route('**/hubs/campaigns/negotiate*', route => {
    const status = refuse(++seen.attempts);
    return status ? route.fulfill({ status, body: '' }) : route.fulfill({ json: { negotiateVersion: 1, connectionId: 'fixture', connectionToken: 'fixture', availableTransports: [{ transport: 'WebSockets', transferFormats: ['Text'] }] } });
  });
  await page.routeWebSocket('**/hubs/campaigns*', socket => {
    seen.sockets++; seen.open++; socket.onClose(() => { seen.open--; });
    const raw = (value: unknown) => socket.send(JSON.stringify(value) + '\u001e');
    socket.onMessage(message => {
      for (const part of String(message).split('\u001e').filter(Boolean)) {
        const input = JSON.parse(part) as { protocol?: string; target?: string; invocationId?: string; arguments?: string[] };
        if (input.protocol) { raw({}); continue; }
        if (input.target !== 'SubscribeStream') continue;
        const campaign = String(input.arguments?.[0]); seen.subscriptions.push(campaign);
        const snapshot = campaign === id ? view : { ...view, id: other, name: 'Outra mesa' };
        raw({ type: 1, target: 'SessionProjection', arguments: [{ streamId: campaign, sequence: 0, reset: true, snapshot, events: [] }] }); raw({ type: 3, invocationId: input.invocationId, result: null });
      }
    });
  });
  return seen;
}
const heading = (page: Page) => page.getByRole('heading', { name: 'Mesa que voltou', exact: true });

test('conexão: a primeira entrada que falha avisa, tenta de novo sozinha e abre a mesa', async ({ page }) => {
  const seen = await table(page, attempt => attempt <= 2 ? 503 : 0);
  await page.goto(`/#campaign/${id}`);
  await expect(page.getByRole('alert')).toContainText('Não foi possível conectar à mesa. Tentando de novo…');
  await expect(heading(page)).toHaveCount(0);
  await expect(heading(page)).toBeVisible({ timeout: 10_000 });
  await expect(page.getByRole('alert')).toHaveCount(0); await expect(page.getByLabel('Sincronização da mesa')).toHaveText('Sincronizada');
  expect(seen.attempts).toBe(3);
});

test('conexão: sessão encerrada não é tentada de novo e volta para a entrada', async ({ page }) => {
  const seen = await table(page, () => 401);
  await page.clock.install(); await page.goto(`/#campaign/${id}`);
  await expect(page.getByLabel('E-mail')).toBeVisible(); await page.clock.runFor(60_000);
  expect(seen.attempts).toBe(1);
});

test('conexão: esgotadas as tentativas o erro fica na tela, e reconectar à mão funciona', async ({ page }) => {
  let down = true; const seen = await table(page, () => down ? 503 : 0);
  await page.clock.install(); await page.goto(`/#campaign/${id}`);
  for (const [attempts, delay] of [[2, 2000], [3, 10_000], [4, 30_000]]) {
    await expect.poll(async () => { await page.clock.runFor(1); return seen.attempts; }).toBe(attempts);
    await expect(page.getByRole('alert')).toContainText('Tentando de novo…'); await page.clock.runFor(delay);
  }
  await expect(page.getByRole('alert')).toContainText('Não foi possível conectar à mesa. Reconecte para continuar.');
  await expect(page.getByLabel('Sincronização da mesa')).toHaveText('Sem conexão');
  await page.clock.runFor(120_000); expect(seen.attempts).toBe(5);
  down = false; await page.getByRole('button', { name: 'Reconectar' }).click();
  await expect(heading(page)).toBeVisible(); await expect(page.getByRole('alert')).toHaveCount(0);
});

// Entra com o servidor fora e para no meio da espera de 2 s, com uma tentativa já marcada.
// Os 20 s seguintes passam dela e ficam abaixo dos 30 s sem ping em que o SignalR desiste.
async function waiting(page: Page, seen: { attempts: number }) {
  await page.clock.install(); await page.goto(`/#campaign/${id}`);
  await expect.poll(async () => { await page.clock.runFor(1); return seen.attempts; }).toBe(2);
  await expect(page.getByRole('alert')).toContainText('Tentando de novo…');
}

test('conexão: trocar de campanha durante a espera cancela a tentativa da antiga', async ({ page }) => {
  let down = true; const seen = await table(page, () => down ? 503 : 0);
  await waiting(page, seen); down = false;
  await page.getByRole('button', { name: 'Outra', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Outra mesa', exact: true })).toBeVisible();
  await expect(page.getByLabel('Sincronização da mesa')).toHaveText('Sincronizada');
  await page.clock.runFor(20_000);
  await expect(page.getByRole('heading', { name: 'Outra mesa', exact: true })).toBeVisible();
  await expect(heading(page)).toHaveCount(0); await expect(page.getByRole('alert')).toHaveCount(0);
  expect(seen).toEqual({ attempts: 3, sockets: 1, open: 1, subscriptions: [other] });
});

test('conexão: reconectar à mão durante a espera deixa uma conexão e uma assinatura', async ({ page }) => {
  let down = true; const seen = await table(page, () => down ? 503 : 0);
  await waiting(page, seen); down = false;
  await page.getByRole('button', { name: 'Reconectar' }).click(); await expect(heading(page)).toBeVisible();
  await page.clock.runFor(20_000);
  await expect(heading(page)).toBeVisible(); await expect(page.getByRole('alert')).toHaveCount(0);
  expect(seen).toEqual({ attempts: 3, sockets: 1, open: 1, subscriptions: [id] });
});

test('conexão: sair durante a espera encerra as tentativas', async ({ page }) => {
  let down = true; const seen = await table(page, () => down ? 503 : 0);
  await waiting(page, seen); down = false;
  await page.getByRole('button', { name: 'Sair' }).click(); await expect(page.getByLabel('E-mail')).toBeVisible();
  await page.clock.runFor(20_000);
  await expect(page.getByLabel('E-mail')).toBeVisible(); await expect(page.getByRole('alert')).toHaveCount(0);
  expect(seen).toEqual({ attempts: 2, sockets: 0, open: 0, subscriptions: [] });
});

test('conexão: com o servidor de verdade, a queda na entrada se resolve sem recarregar a página', async ({ page }) => {
  test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');
  await login(page.request); const name = `Queda na entrada ${crypto.randomUUID()}`;
  const campaign = ((await (await post(page.request, '/api/campaigns', { commandId: crypto.randomUUID(), name })).json()) as { id: string }).id;
  let failures = 0, streams = 0, sockets = 0;
  page.on('websocket', socket => {
    if (!socket.url().includes('/hubs/campaigns')) return; sockets++;
    socket.on('framesent', frame => { if (String(frame.payload).includes('SubscribeStream')) streams++; });
  });
  await page.route('**/hubs/campaigns/negotiate*', route => failures++ < 2 ? route.abort('connectionreset') : route.continue());
  await page.goto(`/#campaign/${campaign}`);
  await expect(page.getByRole('alert')).toContainText('Tentando de novo…');
  await expect(page.getByLabel('Sincronização da mesa')).toHaveText('Sincronizada', { timeout: 10_000 });
  await expect(page.getByRole('alert')).toHaveCount(0); await expect(page.getByRole('heading', { name, exact: true })).toBeVisible();
  // Uma conexão, uma assinatura e a mesma sessão: a mudança seguinte chega uma vez só, e a campanha só tem o que foi pedido.
  const read = async () => (await (await page.request.get(`/api/campaigns/${campaign}`)).json()) as { revision: number; characters: { name: string }[] };
  const before = await read();
  expect((await post(page.request, `/api/campaigns/${campaign}/commands`, { commandId: crypto.randomUUID(), expectedRevision: before.revision, action: 0, name: 'Chegou depois' })).status()).toBe(200);
  await expect(page.getByText('Chegou depois', { exact: true }).first()).toBeVisible();
  expect(await read()).toMatchObject({ revision: before.revision + 1, characters: [{ name: 'Chegou depois' }] });
  expect([sockets, streams, failures]).toEqual([1, 1, 3]);
});
