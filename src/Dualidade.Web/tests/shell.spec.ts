import { test, expect } from '@playwright/test';
const initial = { revision: 0, time: { seconds: 0 }, lastRoll: null };
test.beforeEach(async ({ page }) => {
  await page.route('**/api/auth/me', route => route.fulfill({ json: { id: 'test', displayName: 'Fixture', email: 'fixture@dualidade.test' } }));
  await page.route('**/api/auth/csrf', route => route.fulfill({ json: { token: 'fixture-token' } }));
  await page.route('**/api/campaigns', route => route.fulfill({ json: [] }));
});
test('confirmação por teclado, cancelamento sem comando e projeção', async ({ page }) => {
  let calls = 0;
  await page.route('**/api/foundation', route => route.fulfill({ json: initial }));
  await page.route('**/api/foundation/commands', route => {
    calls++;
    return route.fulfill({ json: { ...initial, revision: 1, lastRoll: { sides: 20, value: 13 } } });
  });
  await page.goto('/#diagnostic');
  await expect(page.getByText('Nenhuma rolagem registrada nesta sala.')).toBeVisible();
  await page.getByRole('button', { name: 'Preparar rolagem' }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Cancelar' })).toBeFocused();
  await page.keyboard.press('Escape');
  expect(calls).toBe(0);
  await expect(page.getByRole('button', { name: 'Preparar rolagem' })).toBeFocused();
  await page.keyboard.press('Enter');
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await expect(page.getByText('Revisão da sala: 1')).toBeVisible();
  expect(calls).toBe(1);
  await page.getByRole('button', { name: 'Tema escuro' }).click();
  await expect(page.getByRole('button', { name: 'Tema claro' })).toHaveAttribute('aria-pressed', 'false');
});

test('falha de rede mantém chave para repetição e não perde a confirmação', async ({ page }) => {
  const keys: string[] = [];
  await page.route('**/api/foundation', route => route.fulfill({ json: initial }));
  await page.route('**/api/foundation/commands', route => {
    keys.push((route.request().postDataJSON() as { commandId: string }).commandId);
    return keys.length === 1 ? route.abort('failed') : route.fulfill({ json: { ...initial, revision: 1, lastRoll: { sides: 20, value: 7 } } });
  });
  await page.goto('/#diagnostic');
  await page.getByRole('button', { name: 'Preparar rolagem' }).click();
  await page.getByRole('button', { name: 'Confirmar rolagem' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await page.getByRole('button', { name: 'Confirmar rolagem' }).click();
  await expect(page.getByText('Revisão da sala: 1')).toBeVisible();
  expect(keys[0]).toBe(keys[1]);
});

test('loading, erro recuperável e layout móvel', async ({ page }) => {
  let release: () => void = () => {};
  const wait = new Promise<void>(resolve => { release = resolve; });
  await page.route('**/api/foundation', async route => {
    await wait;
    return route.fulfill({ status: 503, json: { error: 'service_unavailable' } });
  });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/#diagnostic');
  await expect(page.getByRole('status')).toHaveText('Conectando à sala…');
  release();
  await expect(page.getByRole('alert')).toContainText('indisponível');
  await expect(page.getByRole('button', { name: 'Tentar novamente' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

test('bundle: falha de módulo de diagnóstico não derruba a navegação', async ({ page }) => {
  await page.route(/\/src\/Foundation\.tsx(?:\?|$)/, route => route.abort('failed'));
  await page.goto('/');
  await page.getByRole('button', { name: 'Diagnóstico local' }).click();
  await expect(page.getByRole('alert')).toContainText('Não foi possível abrir diagnóstico.');
  await expect(page.getByRole('button', { name: 'Recarregar página' })).toBeVisible();
  await page.getByRole('button', { name: 'Voltar às campanhas' }).click();
  await expect(page.getByRole('button', { name: 'Diagnóstico local' })).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
