import { test, expect } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';
test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test('Economia: o mestre liga e abre um mercado, e o jogador compra vendo só o preço', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    await login(gm.request); const actor = await login(player.request, 'a@dualidade.test'), name = `Economia teste ${crypto.randomUUID()}`;
    const id = ((await (await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name })).json()) as { id: string }).id, path = `/api/campaigns/${id}`;
    const view = async (request = gm.request) => (await (await request.get(path)).json()) as Mesa;
    async function command(action: number, fields: Record<string, unknown> = {}) {
      const r = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
      expect(r.status(), await r.text()).toBe(200); return r.json() as Promise<{ createdId: string; inviteCode: string }>;
    }
    const invite = await command(9, { email: actor.email }); expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: invite.inviteCode })).status()).toBe(200);
    const buyer = (await command(0, { name: 'Compradora' })).createdId; await command(2, { targetId: buyer, userId: actor.id }); await command(0, { name: 'Outra pessoa' });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [{ id: 'sword', version: '1', name: 'Espada sintética', kind: 0, source: 'fixture', verified: true, weightKg: 1, price: 50000, maximumIntegrity: 1600, rarity: 4, weapon: { family: 'Lâminas longas', dice: [{ count: 1, sides: 10 }], allowedAttributes: [0], reachMetres: 1.5, hands: 1 } }] } } });

    const page = await gm.newPage(); await page.goto('/'); await page.getByRole('button', { name }).click(); await page.getByRole('button', { name: 'Economia', exact: true }).click();
    await page.getByLabel('Motivo para ligar a economia').fill('Começou'); await page.getByRole('button', { name: 'Ligar a economia' }).click(); await expect(page.getByText('Dia 0 da campanha. Modo manual')).toBeVisible();

    await page.getByText(/^Países \(7\)$/).click(); await page.getByLabel('Países: editar').selectOption({ label: 'País 1' }); const country = page.getByRole('form', { name: 'Cadastro de países' });
    await expect(country.getByLabel('População')).toHaveValue(''); await country.getByLabel('Nível de preços inicial').fill('1,2'); await country.getByLabel('Motivo').fill('Fixture'); await country.getByRole('button').click();
    await expect.poll(async () => (await view()).economy!.full!.configuration.countries[1]!.initialPriceLevel.amount).toBe(1.2); expect((await view()).economy!.full!.configuration.countries[1]!.population.state).toBe(0);

    await page.getByText(/^Produtos \(0\)$/).click(); const product = page.getByRole('form', { name: 'Cadastro de produtos' }); await product.getByLabel('Modelo do catálogo').selectOption({ label: 'Espada sintética' }); await product.getByRole('combobox', { name: 'Valor', exact: true }).selectOption({ label: 'Calculável' }); await product.getByLabel('Motivo').fill('Fixture'); await product.getByRole('button').click();
    await page.getByText(/^Mercados \(0\)$/).click(); const market = page.getByRole('form', { name: 'Cadastro de mercados' }); await market.getByLabel('Nome do mercado').fill('Loja do porto'); await market.getByLabel('País').selectOption({ label: 'País 1' }); await expect(page.getByText(/^Produtos \(1\)$/)).toBeVisible();
    await market.getByLabel('Produto').selectOption({ label: 'Espada sintética' }); await market.getByLabel('Canal').fill('loja'); await market.getByLabel('Legalidade').selectOption({ label: 'Legal' }); await market.getByLabel('Estoque', { exact: true }).fill('1'); await market.getByLabel('Fator legal').fill('1'); await market.getByLabel('Fator de transporte').fill('1,5');
    await market.getByLabel(/^Pressão/).fill('2'); await market.getByLabel('Elasticidade').fill('0'); await market.getByLabel('Aberto aos jogadores').check(); await market.getByLabel('Motivo').fill('Fixture'); await market.getByRole('button').click();
    await expect(page.getByRole('row', { name: /Espada sintética.*Em estoque.*180\.000 CR/ })).toBeVisible();

    const money = page.getByRole('article', { name: 'Finanças de Compradora' }); await money.getByText('Mexer no dinheiro de Compradora').click(); const adjust = money.getByRole('form', { name: 'Ajustar carteira de Compradora' });
    await adjust.getByLabel('Dinheiro físico').fill('30000'); await adjust.getByLabel('Saldo digital').fill('200000'); await adjust.getByLabel('Motivo').fill('Herança'); await adjust.getByRole('button').click(); await expect(money.getByText('200.000 CR', { exact: true })).toBeVisible();

    const mine = await player.newPage(); await mine.goto('/'); await mine.getByRole('button', { name }).click(); await mine.getByRole('button', { name: 'Economia', exact: true }).click();
    await expect(mine.getByRole('article', { name: 'Finanças de Outra pessoa' })).toHaveCount(0); await expect(mine.getByRole('article', { name: 'Economia do mestre' })).toHaveCount(0); expect((await view(player.request)).economy!.full).toBeNull();
    await mine.getByRole('button', { name: 'Ver preço da compra' }).click(); const deal = mine.getByRole('form', { name: 'Confirmar negócio' }); await expect(deal.getByRole('status')).toHaveText('Total: 180.000 CR.'); await expect(deal.getByText(/raridade/)).toHaveCount(0);
    await expect(deal.getByLabel('Paga em dinheiro físico')).toHaveValue('30000'); await deal.getByLabel('Motivo').fill('Queria muito'); await deal.getByRole('button', { name: 'Confirmar compra' }).click();
    await expect(mine.getByRole('row', { name: /Espada sintética.*Sem estoque/ })).toBeVisible(); await expect(mine.getByText('50.000 CR', { exact: true }).first()).toBeVisible();
    const after = await view(); expect(after.assets!.items.map(i => i.ownerCharacterId)).toEqual([buyer]); expect(after.economy!.people.find(p => p.characterId === buyer)).toMatchObject({ physical: 0, digital: 50000 });
    const width = await mine.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth); expect(width).toBeLessThanOrEqual(0);
    await page.screenshot({ path: '/tmp/w/eco-gm.png', fullPage: true }); await mine.screenshot({ path: '/tmp/w/eco-pl.png', fullPage: true });
  } finally { await gm.close(); await player.close(); }
});
