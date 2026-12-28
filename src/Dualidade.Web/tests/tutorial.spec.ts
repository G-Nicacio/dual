import { test, expect } from '@playwright/test';
import { login, post } from './helpers';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test('tutorial: abre cada seção, mostra o trecho, não volta depois de visto e cabe no celular', async ({ browser }) => {
  const context = await browser.newContext(); const page = await context.newPage();
  try {
    await login(context.request);
    const created = await post(context.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Tutorial ${crypto.randomUUID()}` });
    const { id } = await created.json() as { id: string };
    const before = await (await context.request.get(`/api/campaigns/${id}`)).json() as { revision: number };
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Começar o tutorial' }).click();
    const guide = page.getByRole('region', { name: 'Tutorial', exact: true });
    await expect(guide.getByRole('heading', { name: 'Como o site funciona' })).toBeFocused();
    const next = guide.getByRole('button', { name: 'Próximo passo' }); const sections = page.getByRole('navigation', { name: 'Seções da campanha' });
    const tabs: (string | null)[] = [];
    // Todo trecho que o tutorial promete mostrar precisa existir, ou avisar o que falta antes dele.
    for (;;) {
      tabs.push(await sections.locator('[aria-current=page]').textContent());
      for (const show of await guide.getByRole('button', { name: /^Mostrar na tela/ }).all()) {
        const spot = (await show.getAttribute('aria-label'))!.replace('Mostrar na tela: ', '');
        const dependent = ['Ficha mecânica', 'Energy e saúde', 'Permissões desta ficha', 'Testes'].includes(spot);
        await expect(async () => {
          await show.click();
          if (dependent) await expect(guide.getByRole('status')).toHaveText(/primeiro|inicializada/);
          else await expect(page.locator('.tutorial-spot', { hasText: spot })).toBeInViewport({ timeout: 1500 });
        }).toPass({ timeout: 10_000 });
      }
      if (await next.count() === 0) break;
      await next.click();
    }
    expect([...new Set(tabs)]).toEqual(['Fichas', 'Administração', 'Inventário e catálogos', 'Fichas', 'Gerador de NPCs', 'Combate', 'Arena', 'Mesa', 'Tempo e descanso'].filter((tab, i, all) => all.indexOf(tab) === i));
    await guide.getByRole('button', { name: 'Concluir tutorial' }).click(); await expect(guide).toHaveCount(0);
    await page.reload(); await expect(sections).toBeVisible(); await expect(page.getByRole('button', { name: 'Começar o tutorial' })).toHaveCount(0);
    await page.setViewportSize({ width: 390, height: 844 });
    await sections.getByRole('button', { name: 'Tutorial' }).click(); await expect(guide).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await page.keyboard.press('Escape'); await expect(guide).toHaveCount(0);
    // Ler o tutorial não muda a campanha.
    expect((await (await context.request.get(`/api/campaigns/${id}`)).json() as { revision: number }).revision).toBe(before.revision);
  } finally { await context.close(); }
});

test('tutorial: o jogador recebe só os passos dele', async ({ browser }) => {
  const master = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(master.request); await login(player.request, 'a@dualidade.test');
    const available = await (await player.request.get('/api/campaigns')).json() as { id: string }[]; expect(available.length).toBeGreaterThan(0);
    const page = await player.newPage(); await page.goto(`/#campaign/${available[0].id}`);
    await page.getByRole('button', { name: 'Começar o tutorial' }).click();
    const guide = page.getByRole('region', { name: 'Tutorial', exact: true });
    await expect(guide).toContainText('Passo 1 de 6'); await expect(guide).not.toContainText('Conduzir');
    for (let i = 0; i < 5; i++) await guide.getByRole('button', { name: 'Próximo passo' }).click();
    await expect(guide.getByRole('button', { name: 'Concluir tutorial' })).toBeVisible();
  } finally { await master.close(); await player.close(); }
});
