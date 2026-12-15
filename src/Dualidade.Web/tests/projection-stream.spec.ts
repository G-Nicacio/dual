import { test, expect } from '@playwright/test';
import type { ProjectionPacket } from '../src/projection-stream';
import type { Mesa } from '../src/mesa';

test('sincronização: lacuna suspende a mesa até snapshot novo e descarta duplicados e quadros antigos', async ({ page }) => {
  const id = '00000000-0000-4000-8000-000000000071';
  const view: Mesa = { id, name: 'Estado inicial', isGameMaster: false, revision: null, characters: [], entries: [], notifications: [], members: [], invites: [], talentCatalog: [], masteryRankCosts: null, masteryCatalog: [] };
  await page.route('**/api/auth/me', route => route.fulfill({ json: { id: 'fixture-user', displayName: 'Fixture', email: 'fixture@dualidade.test' } }));
  await page.route('**/api/campaigns', route => route.fulfill({ json: [{ id, name: view.name }] }));
  await page.route('**/hubs/campaigns/negotiate*', route => route.fulfill({ json: { negotiateVersion: 1, connectionId: 'fixture', connectionToken: 'fixture', availableTransports: [{ transport: 'WebSockets', transferFormats: ['Text'] }] } }));
  let send!: (packet: ProjectionPacket) => void; let reset!: () => void; let subscriptions = 0;
  await page.routeWebSocket('**/hubs/campaigns*', socket => {
    const raw = (value: unknown) => socket.send(JSON.stringify(value) + '\u001e');
    send = packet => raw({ type: 1, target: 'SessionProjection', arguments: [packet] });
    socket.onMessage(message => {
      for (const part of String(message).split('\u001e').filter(Boolean)) {
        const input = JSON.parse(part) as { protocol?: string; target?: string; invocationId?: string };
        if (input.protocol) { raw({}); continue; }
        if (input.target !== 'SubscribeStream') continue; subscriptions++;
        const respond = () => { send({ streamId: `stream-${subscriptions}`, sequence: 0, reset: true, snapshot: { ...view, name: subscriptions === 1 ? view.name : 'Estado ressincronizado' }, events: [] }); raw({ type: 3, invocationId: input.invocationId }); };
        if (subscriptions === 1) respond(); else reset = respond;
      }
    });
  });
  await page.goto(`/#campaign/${id}`); await expect(page.getByRole('heading', { name: 'Estado inicial', exact: true })).toBeVisible();
  const update = (sequence: number, name: string): ProjectionPacket => ({ streamId: 'stream-1', sequence, reset: false, snapshot: { ...view, name }, events: [{ sequence, kind: 'projection_changed' }] });
  send(update(1, 'Estado confirmado')); await expect(page.getByRole('heading', { name: 'Estado confirmado', exact: true })).toBeVisible();
  send(update(1, 'DUPLICADO')); await expect(page.getByRole('heading', { name: 'DUPLICADO', exact: true })).toHaveCount(0);
  send(update(3, 'LACUNA')); await expect.poll(() => subscriptions).toBe(2);
  await expect(page.getByLabel('Sincronização da mesa')).toHaveText('Ressincronizando'); await expect(page.getByRole('heading', { name: 'Estado confirmado', exact: true })).toHaveCount(0);
  send(update(2, 'QUADRO ATRASADO')); await expect(page.getByRole('heading', { name: 'QUADRO ATRASADO', exact: true })).toHaveCount(0);
  reset(); await expect(page.getByRole('heading', { name: 'Estado ressincronizado', exact: true })).toBeVisible();
  send({ streamId: 'stream-1', sequence: 0, reset: true, snapshot: { ...view, name: 'RESET ANTIGO' }, events: [] });
  send(update(4, 'QUADRO ANTIGO')); await expect(page.getByRole('heading', { name: 'Estado ressincronizado', exact: true })).toBeVisible();
  expect(subscriptions).toBe(2);
});

test('sincronização: perder o reset de um fluxo novo também exige ressincronizar', async ({ page }) => {
  await page.goto('/#diagnostic');
  const outcomes = await page.evaluate(async () => {
    const { ProjectionInbox } = await import('/src/projection-stream.ts');
    const inbox = new ProjectionInbox('fixture'); const snapshot = { id: 'fixture' };
    return [inbox.accept({ streamId: 'one', sequence: 0, reset: true, snapshot, events: [] }),
      inbox.accept({ streamId: 'unknown', sequence: 1, reset: false, snapshot, events: [{ sequence: 1 }] }),
      inbox.accept({ streamId: 'one', sequence: 1, reset: false, snapshot, events: [{ sequence: 1 }] }),
      inbox.accept({ streamId: 'new-reset', sequence: 0, reset: true, snapshot, events: [] })];
  });
  expect(outcomes).toEqual(['apply', 'gap', 'ignore', 'apply']);
});
