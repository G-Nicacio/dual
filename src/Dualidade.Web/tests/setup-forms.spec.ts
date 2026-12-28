import { test, expect } from '@playwright/test';
import process from 'node:process';
import { login, post } from './helpers';
import type { Mesa } from '../src/mesa';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

test('formulários: encontro e arena nascem sem ninguém escrever JSON', async ({ browser }) => {
  const gm = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  try {
    await login(gm.request);
    const { id } = await (await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Formulários ${crypto.randomUUID()}` })).json() as { id: string }; const path = `/api/campaigns/${id}`;
    const view = async () => (await (await gm.request.get(path)).json()) as Mesa;
    async function command(action: number, fields: Record<string, unknown> = {}) {
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...fields });
      expect(result.status(), await result.text()).toBe(200); return result.json() as Promise<{ createdId: string }>;
    }
    const archer = (await command(0, { name: 'Arqueira' })).createdId, brute = (await command(0, { name: 'Bruto' })).createdId; await command(0, { name: 'Figurante' });
    for (const targetId of [archer, brute]) {
      await command(14, { targetId, sheetChange: { action: 0 } });
      await command(14, { targetId, sheetChange: { action: 2, secrets: { energyStock: 100000 }, reason: 'Fixture' } });
      await command(14, { targetId, sheetChange: { action: 12, currentHp: 70, currentEnergy: 1000, reason: 'Fixture' } });
      await command(18, { targetId, resourceChange: { action: 0, configuration: { controlOverride: 1 }, reason: 'Fixture' } });
    }
    const model = (key: string, name: string, kind: number, more: Record<string, unknown>) => ({ id: key, version: '1', name, kind, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 100, ...more });
    const weapon = (family: string, allowedAttributes: number[]) => ({ family, dice: [{ count: 1, sides: 6 }], allowedAttributes, reachMetres: 20, hands: 1 });
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { items: [model('bow', 'Arco de teste', 0, { weapon: weapon('bows', [1, 3]) }), model('sword', 'Espada guardada', 0, { weapon: weapon('long-blades', [0]) }), model('arrow', 'Flechas', 4, {}),
      model('coat', 'Couro de teste', 2, { defense: { category: 'light', passiveBonus: 0, blockBonus: 0, parryBonus: 0, mitigationFraction: 0 } })] } } });
    for (const [modelId, quantity, position] of [['bow', 1, 'mão'], ['sword', 1, 'mochila'], ['arrow', 12, 'mochila'], ['coat', 1, 'corpo']] as const) {
      await command(19, { assetChange: { action: 9, id: `copy-${modelId}`, modelId, modelVersion: '1', characterId: archer, quantity, reason: 'Fixture' } });
      await command(19, { assetChange: { action: 10, id: `copy-${modelId}`, position, reason: 'Fixture' } });
    }

    const page = await gm.newPage(); await page.goto(`/#campaign/${id}`); const sections = page.getByRole('navigation', { name: 'Seções da campanha' });
    await sections.getByRole('button', { name: 'Combate', exact: true }).click(); await page.getByText('Preparar encontro (mestre)', { exact: true }).click();
    const form = page.locator('form').filter({ has: page.getByLabel('Nome do encontro', { exact: true }) }), alert = form.locator('..').getByRole('alert'), review = form.getByRole('button', { name: 'Revisar encontro' });
    await expect(form.getByText('Fora da lista por falta de Energy e saúde na ficha: Figurante.')).toBeVisible();
    await form.getByLabel('Nome do encontro', { exact: true }).fill('Emboscada'); await form.getByLabel('Fonte e decisões do mestre', { exact: true }).fill('Cena montada na mesa');
    await form.getByLabel('Arqueira', { exact: true }).check(); await review.click(); await expect(alert).toContainText('pelo menos dois');
    await form.getByLabel('Bruto', { exact: true }).check();
    const first = form.getByRole('group', { name: 'Arqueira', exact: true }), second = form.getByRole('group', { name: 'Bruto', exact: true });
    // O que está em uso já vem marcado; o que está na mochila fica de fora.
    await expect(first.getByLabel('Armadura', { exact: true })).toHaveValue('copy-coat'); await expect(first.getByLabel('Munição', { exact: true })).toHaveValue('copy-arrow'); await expect(first.getByText('Espada guardada')).toHaveCount(0);
    await first.getByLabel('Time', { exact: true }).fill('Grupo'); await first.getByLabel('Atributo do ataque', { exact: true }).selectOption('3');
    await second.getByLabel('Posição X (m)', { exact: true }).fill('6'); await second.getByRole('button', { name: 'Adicionar golpe sem arma' }).click();
    await second.getByLabel('Nome do ataque', { exact: true }).fill('Soco');
    for (const [who, group] of [['Arqueira', first], ['Bruto', second]] as const) { await expect(group.getByLabel('Por que luta com pontos sobrando')).toBeVisible(); await review.click(); await expect(alert).toContainText(who === 'Arqueira' ? 'Arqueira ainda tem pontos' : 'Complete o ataque “Soco” de Bruto');
      if (group === second) { await group.getByLabel('Quantidade de dados').fill('1'); await group.getByLabel('Lados do dado').fill('4'); } await group.getByLabel('Por que luta com pontos sobrando').fill('Ficha de teste'); }
    await review.click(); await expect(alert).toContainText('Confira as posições'); await form.getByLabel('Conferi as posições de todo mundo').check();
    await page.screenshot({ path: test.info().outputPath('combate.png'), fullPage: true });
    await review.click(); await page.getByRole('dialog', { name: 'Confirmar encontro?' }).getByRole('button', { name: 'Criar encontro' }).click();
    await expect.poll(async () => (await view()).encounters?.length ?? 0).toBe(1);
    const encounter = (await view()).encounters![0]; const profile = (who: string) => encounter.profiles.find(p => p.characterId === who)! as unknown as { attacks: { name: string; attribute: number }[] };
    expect(encounter.participants.find(p => p.characterId === brute)!.position).toEqual({ x: 6, y: 0, z: 0 });
    expect(profile(archer).attacks.map(a => a.name)).toEqual(['Arco de teste']); expect(profile(brute).attacks.map(a => a.name)).toEqual(['Soco']);

    await sections.getByRole('button', { name: 'Arena', exact: true }).click(); await page.getByText('Preparar ou editar arena (mestre)', { exact: true }).click();
    const arena = page.getByRole('region', { name: 'Arena tática' }); await expect(arena.getByText('Salve um mapa antes de colocar os personagens.')).toBeVisible();
    await arena.getByRole('button', { name: 'Criar mapa novo' }).click(); await arena.getByLabel('Nome do mapa').fill('Beco'); await arena.getByLabel('Largura (m)', { exact: true }).fill('24');
    await arena.getByRole('button', { name: 'Adicionar parede' }).click(); const wall = arena.getByRole('group', { name: 'Parede', exact: true }); await wall.getByLabel('Centro Y').fill('5'); await wall.getByLabel('Material, para poder ser golpeado').selectOption('pedra');
    await arena.getByRole('button', { name: 'Adicionar terreno difícil' }).click(); await arena.getByRole('group', { name: 'Terreno difícil' }).getByLabel('Centro Y').fill('-6');
    await page.screenshot({ path: test.info().outputPath('mapa.png'), fullPage: true });
    await arena.getByRole('button', { name: 'Revisar mapa' }).click(); await expect(arena.getByRole('alert')).toContainText('Escreva o motivo');
    await arena.getByLabel('Motivo da alteração na arena').fill('Cena do beco'); await arena.getByRole('button', { name: 'Revisar mapa' }).click(); await page.getByRole('button', { name: 'Confirmar arena' }).click();
    const token = arena.getByRole('group', { name: 'Arqueira', exact: true }); await token.getByLabel('Escalar').check(); await token.getByLabel('Todo mundo sabe onde está').check();
    await page.screenshot({ path: test.info().outputPath('personagens.png'), fullPage: true });
    await arena.getByRole('button', { name: 'Revisar abertura da arena' }).click(); await page.getByRole('button', { name: 'Confirmar arena' }).click();
    await expect(arena.getByRole('heading', { name: 'Beco', exact: true })).toBeVisible();
    const opened = (await view()).arena!; expect(opened.tokens).toHaveLength(2); expect(opened.entities.map(e => e.name).sort()).toEqual(['Parede', 'Terreno difícil']);
    expect(opened.bounds!.maximum.x - opened.bounds!.minimum.x).toBe(24); expect(opened.profiles.find(p => p.characterId === archer)!.modes).toEqual([0, 2]); expect(opened.definitions![0].source).toBe('Cena do beco');
    // Mudar um mapa salvo grava a versão seguinte, sem tocar na anterior.
    await arena.getByRole('button', { name: 'Mudar Beco · 1' }).click(); await arena.getByRole('group', { name: 'Parede', exact: true }).getByRole('button', { name: 'Tirar Parede' }).click();
    await arena.getByRole('button', { name: 'Revisar mapa' }).click(); await page.getByRole('button', { name: 'Confirmar arena' }).click();
    await expect.poll(async () => (await view()).arena!.definitions!.map(d => `${d.version}:${d.entities.length}`)).toEqual(['1:2', '2:1']);

    // O encontro montado pelo formulário joga de verdade: a flecha sai da aljava.
    await command(20, { combatChange: { action: 1, reason: 'Fixture', physicalRolls: [archer, brute].sort().map(who => ({ sides: 20, value: who === archer ? 20 : 1 })) } });
    expect((await view()).encounters![0].activeCharacterId).toBe(archer);
    // Muitas campanhas de nome comprido rolam; não se espremem uma por cima da outra.
    for (let i = 0; i < 12; i++) await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `Campanha de nome bem comprido ${crypto.randomUUID()}` });
    await page.reload(); await expect.poll(() => page.locator('.campaigns button').count()).toBeGreaterThan(12);
    expect(await page.locator('.campaigns button').evaluateAll(all => all.every((b, i) => i === 0 || b.getBoundingClientRect().top >= all[i - 1].getBoundingClientRect().bottom && b.scrollHeight <= b.clientHeight + 1))).toBe(true);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});
