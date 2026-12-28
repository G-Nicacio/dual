import { test, expect, type Page } from '@playwright/test';
import process from 'node:process';
import { duel, talent } from './talent-fixture';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

const open = async (page: Page, id: string, tab: string) => { await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: tab, exact: true }).click(); };
const fits = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);

test('ações de campo: salto, área e golpe em objeto saem da tela de quem joga', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    const { id, view, command, owned, target } = await duel(gm, player, []);
    const catalog = (await view()).assets!.private!.catalog as unknown as Record<string, unknown> & { items: unknown[] };
    await command(19, { assetChange: { action: 0, reason: 'Fixture', catalog: { ...catalog, items: [...catalog.items, { id: 'grenade', version: '1', name: 'Granada sintética', kind: 3, source: 'Fixture', verified: true, visibility: 2, weightKg: 1, maximumIntegrity: 1, mechanics: { blast: { radius: 2, save: 1, dice: [{ count: 1, sides: 4 }], type: 0, form: 2 } } }] } } });
    await command(19, { assetChange: { action: 9, id: 'bomb', modelId: 'grenade', modelVersion: '1', characterId: owned, quantity: 2, position: 'cinto', reason: 'Fixture' } });
    await command(21, { arenaChange: { action: 0, reason: 'Fixture', definition: { id: 'field-map', version: '1', name: 'Mapa sintético', source: 'Fixture', bounds: { minimum: { x: -5, y: -5, z: 0 }, maximum: { x: 20, y: 20, z: 8 } }, settings: { resolution: .5 }, entities: [] } } });
    await command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: 'field-map', mapVersion: '1', encounterId: (await view()).encounters![0].id, profiles: [owned, target].map(characterId => ({ characterId, source: 'Fixture', body: { width: .5, depth: .5, height: 1.8 }, modes: [0], publicPosition: true })) } });

    const master = await gm.newPage(); await open(master, id, 'Arena'); await master.getByLabel('Motivo da alteração na arena').fill('Fixture'); await master.getByText('Preparar ou editar arena (mestre)', { exact: true }).click();
    await master.getByLabel('Nome do elemento').fill('Caixote'); await master.getByLabel('Centro Y').fill('2'); await master.getByLabel('Material, para poder ser golpeado').selectOption('madeira'); await master.getByLabel('Conhecido por todos').check();
    await master.getByRole('button', { name: 'Revisar elemento dinâmico' }).click(); await master.getByRole('button', { name: 'Confirmar arena' }).click();
    await expect.poll(async () => (await view()).arena!.entities[0]?.integrity).toBe(60);

    const page = await player.newPage(); await open(page, id, 'Arena'); await page.getByLabel('Destino X').fill('-1');
    await page.getByRole('button', { name: 'Revisar salto' }).click(); await page.getByRole('button', { name: 'Confirmar arena' }).click(); await expect.poll(async () => (await view()).encounters![0].participants.find(p => p.characterId === owned)!.position.x).toBe(-1);
    await page.getByLabel('Destino X').fill('-1'); await page.getByLabel('Destino Y').fill('9'); await page.getByRole('button', { name: 'Revisar salto' }).click(); await expect(page.getByRole('alert')).toContainText('salto');

    await page.getByRole('button', { name: 'Combate', exact: true }).click(); await page.getByText('Golpear objeto', { exact: true }).click(); await expect(page.getByRole('combobox', { name: /^Objeto/ })).toContainText('Caixote (60 de integridade)');
    await page.getByText('Ataque em área', { exact: true }).click(); const area = page.getByRole('form', { name: 'Ataque em área' });
    await expect(area.getByLabel('O que usar')).toContainText('Granada sintética (2), raio de 2 m'); await area.getByLabel('Coordenada X').fill('1');
    await area.getByRole('button', { name: 'Revisar ataque em área' }).click(); await expect(page.getByRole('dialog')).toContainText('principal'); await page.getByRole('button', { name: 'Confirmar ação' }).click();
    await expect.poll(async () => (await view()).encounters![0].events.map(e => e.kind)).toContain('blast'); expect((await view()).assets!.items.find(i => i.id === 'bomb')!.quantity).toBe(1);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await fits(page)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

test('testes: o jogador rola perícia, lê motivações pelo talento e não vê o secreto do mestre', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    const { id, view, owned, target } = await duel(gm, player, [talent('negociar', [[170, null]])]);
    const master = await gm.newPage(); await open(master, id, 'Fichas'); await master.getByRole('button', { name: /Alvo/ }).first().click();
    await master.getByText('Dados reservados e concessões do mestre', { exact: true }).click(); await master.getByLabel(/^Motivações/).fill('Quer proteger a irmã.');
    const secrets = master.locator('form').filter({ has: master.getByLabel(/^Motivações/) }); await secrets.getByLabel('Motivo da concessão').fill('Fixture'); await secrets.getByRole('button').click(); await master.getByRole('button', { name: 'Confirmar ficha' }).click();
    await expect.poll(async () => (await view()).characters.find(c => c.id === target)!.sheet!.private!.secrets.motivations).toBe('Quer proteger a irmã.');

    const page = await player.newPage(); await open(page, id, 'Mesa'); const rolls = page.getByRole('list', { name: 'Últimos testes' });
    await page.getByRole('button', { name: 'Rolar teste' }).click(); await expect(rolls).toContainText('Duelista · Percepção: d20'); await expect(page.getByLabel('Dificuldade', { exact: true })).toHaveCount(0);
    await page.getByLabel('Tipo de teste').selectOption({ label: 'Ler motivações' }); await page.getByRole('button', { name: 'Ler motivações' }).click(); await expect(rolls).toContainText('Quer proteger a irmã.');

    await open(master, id, 'Mesa'); await master.getByLabel('Quem testa').selectOption(owned); await master.getByRole('combobox', { name: 'Contra' }).selectOption('number'); await master.getByLabel('Dificuldade', { exact: true }).fill('12'); await master.getByLabel('Teste secreto, só o mestre vê').check();
    await master.getByRole('button', { name: 'Rolar teste' }).click(); await expect(master.getByRole('list', { name: 'Últimos testes' })).toContainText('dificuldade 12'); await expect.poll(async () => (await view()).checks?.length).toBe(3);
    await page.reload(); await page.getByRole('button', { name: 'Mesa', exact: true }).click(); await expect(rolls.getByRole('listitem')).toHaveCount(2); await expect(rolls).not.toContainText('secreto');
    await page.setViewportSize({ width: 390, height: 844 }); expect(await fits(page)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

test('mestre autoriza todos os talentos de uma vez, registra aptidão e dá uma aula', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    const { id, view, command, owned } = await duel(gm, player, []);
    await command(15, { talentCatalog: [talent('pesado', [[55, 3], [56, .25]]), talent('manual', [[0, null]])], reason: 'Fixture' });
    const page = await gm.newPage(); await open(page, id, 'Administração'); await page.getByText('Revisões e autorização operacional de talentos', { exact: true }).click();
    const all = page.getByRole('form', { name: 'Autorizar todos os talentos' }); await all.getByLabel('Motivo da autorização geral').fill('Fixture'); await all.getByRole('button').click(); await page.getByRole('dialog').getByRole('button', { name: /^Confirmar/ }).click();
    await expect.poll(async () => (await view()).talentExecutorAuthorizations?.map(a => a.definition.id)).toEqual(['pesado']);

    await page.getByRole('button', { name: 'Fichas', exact: true }).click(); await page.getByRole('button', { name: /Duelista/ }).first().click(); await page.getByText('Aprendizagem e treinamento narrativo', { exact: true }).click();
    const aptitude = page.getByRole('form', { name: 'Aptidão de aprendizado' }); await aptitude.getByLabel('Motivo da aptidão').fill('Fixture'); await aptitude.getByRole('button').click(); await expect(aptitude.getByRole('listitem')).toContainText('Lâminas curtas: Convencional');
    await page.getByText(/^Registrar as aptidões que faltam/).click(); const batch = page.getByRole('form', { name: 'Aptidões em lote' }); await batch.getByRole('combobox', { name: 'Vox', exact: true }).selectOption({ label: 'Gênio' });
    await batch.getByLabel(/^Baixa/).fill('20'); await batch.getByLabel('Motivo do lote').fill('Fixture'); await batch.getByRole('button', { name: 'Registrar aptidões' }).click(); await expect(batch.getByRole('alert')).toContainText('somar 100%');
    await batch.getByRole('button', { name: 'Voltar à distribuição padrão' }).click(); await batch.getByRole('button', { name: 'Registrar aptidões' }).click(); await expect(aptitude).toContainText('Vox: Gênio'); await expect(batch).toHaveCount(0);
    const after = await view(); // Ficha sem origem racial registrada não recebe aptidão nas maestrias raciais.
    expect(after.masteryAptitudes?.map(a => a.definition.id).sort()).toEqual(after.masteryCatalog.map(m => m.id).filter(id => !id.startsWith('racial-')).sort());
    const lesson = page.getByRole('form', { name: 'Aula de maestria' }); await lesson.getByLabel('Base em pontos percentuais').fill('10'); await lesson.getByLabel('Motivo da aula').fill('Fixture'); await lesson.getByRole('button').click();
    await expect(page.getByRole('region', { name: 'Prévia das maestrias' })).toContainText('progresso'); await page.getByRole('button', { name: 'Confirmar ficha' }).click();
    await expect.poll(async () => (await view()).characters.find(c => c.id === owned)!.sheet!.masteries.some(m => (m.learningPercent ?? 0) > 0 || m.rank > 0)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

test('ritual: o jogador propõe, o mestre confere, a Energy sai em etapas e o erro fica com o mestre', async ({ browser }) => {
  const gm = await browser.newContext(), player = await browser.newContext();
  try {
    const { id, view, command, owned } = await duel(gm, player, [talent('preparo', [[172, .25]]), talent('economia', [[173, .15]])]);
    await command(20, { combatChange: { action: 16, encounterId: (await view()).encounters![0].id, reason: 'Fixture' } }); await command(18, { targetId: owned, resourceChange: { action: 15, balance: 40, reason: 'Fixture' } });
    const master = await gm.newPage(); await open(master, id, 'Rituais');
    const rite = { id: 'rito', name: 'Rito sintético', translation: '', description: 'Fixture', preparationMinutes: 60, executionMinutes: 30, energy: 40, essentials: ['Âncora'], auxiliaries: ['Espelho'], substitutes: [], source: 'Fixture', limits: '' };
    await master.getByLabel('Conteúdo dos rituais').fill(JSON.stringify([rite])); await master.getByRole('button', { name: 'Importar rituais' }).click();
    const teach = master.getByRole('form', { name: 'Ensinar ritual' }); await teach.getByLabel('Personagem').selectOption(owned); await teach.getByRole('button', { name: 'Aplicar' }).click(); await expect(master.getByRole('article', { name: 'Grimório' })).toContainText('Rito sintético');

    const page = await player.newPage(); await open(page, id, 'Rituais'); await page.getByRole('button', { name: 'Pedir conferência do mestre' }).click(); const mine = page.getByRole('article', { name: 'Ritual Rito sintético' });
    await expect(mine).toContainText('45 min de preparo, 30 min de execução, 34 de Energy'); await expect(mine).toContainText('Esperando o mestre conferir'); await expect(mine.getByRole('button', { name: 'Investir Energy' })).toHaveCount(0);
    const review = master.getByRole('form', { name: 'Conferir Rito sintético' }); await review.getByLabel(/^Erro no preparo/).fill('Símbolo invertido'); await review.getByRole('button').click();
    await expect(mine).toContainText('Pronto para executar'); await expect(mine).not.toContainText('invertido');
    const invest = page.getByRole('form', { name: 'Investir em Rito sintético' }); await invest.getByLabel('Energy a investir agora').fill('10'); await invest.getByRole('button').click(); await expect(mine).toContainText('Investido: 10 de 34'); await invest.getByRole('button').click(); await expect(mine).toContainText('Investido: 34 de 34');
    const finish = master.getByRole('form', { name: 'Concluir Rito sintético' }); await finish.getByLabel('O que aconteceu').fill('O portal abriu.'); await finish.getByRole('button').click(); await expect(master.getByRole('alert')).toContainText('Há um erro no preparo');
    await review.getByLabel(/^Erro no preparo/).fill(''); await review.getByRole('button').click(); await expect(master.getByRole('article', { name: 'Ritual Rito sintético' })).not.toContainText('invertido'); await finish.getByLabel('O que aconteceu').fill('O portal abriu.'); await finish.getByRole('button').click();
    await page.getByText('Rituais encerrados (1)').click(); await expect(page.getByRole('region', { name: 'Rituais' })).toContainText('O portal abriu.'); expect((await view()).characters.find(c => c.id === owned)!.sheet!.currentEnergy).toBe(6);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await fits(page)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});
