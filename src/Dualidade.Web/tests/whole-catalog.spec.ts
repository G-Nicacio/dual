import { test, expect } from '@playwright/test';
import { login, post } from './helpers';

// Diretriz de 27/12/2026: catálogo inteiro, papel, níveis altos, receita com posto exato e rebalanceamento, do formulário à ficha.
// Catálogo sintético: vinte famílias de quatro degraus e um talento preso ao Strahl.
const node = (id: string, cost: number, level: number, needs?: string, capability?: string) => ({ id, name: `Talento ${id}`, category: 'Fixture', cost, minimumLevel: level, prerequisites: needs ? [needs] : [],
  description: 'Texto arbitrado pelo mestre.', source: 'fixture', version: '1', verified: true, public: true, ...(capability && { typedPrerequisites: [{ kind: 1, sourceText: `Conhecer ${capability}`, source: 'fixture', capabilityName: capability }] }) });
const catalog = [...Array.from({ length: 20 }, (_, family) => [node(`X${family}A`, 1, 1), node(`X${family}B`, 1, 3, `X${family}A`), node(`X${family}C`, 2, 6, `X${family}B`), node(`X${family}D`, 3, 9, `X${family}C`)]).flat(), node('RSTRAHL', 1, 1, undefined, 'Strahl')];

test('gerador real: papel, nível 7 com o catálogo inteiro, receita com posto exato e rebalanceamento de postos e talentos', async ({ browser }) => {
  test.setTimeout(120_000);
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const created = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA catálogo inteiro ${crypto.randomUUID()}` });
    const path = `/api/campaigns/${(await created.json() as { id: string }).id}`;
    type Npc = { name: string; sheet: { level: number; masteries: { groupId: string; rank: number; purchasedPoints: number }[]; talents: { definitionId: string }[]; history: { action: string }[]; private: { racialKnowledge?: number[] } } };
    const view = async () => await (await gm.request.get(path)).json() as { revision: number; characters: Npc[] };
    const npc = async (name: string) => (await view()).characters.find(item => item.name === name)!;
    const imported = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 15, talentCatalog: catalog, reason: 'Fixture' });
    expect(imported.status(), await imported.text()).toBe(200);
    const page = await gm.newPage(), panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    page.setDefaultTimeout(8000);
    const open = async () => { await page.goto(`/#campaign/${path.split('/').at(-1)}`); await page.reload(); await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click(); };
    const generate = async (name: string, level: number) => {
      await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
      
      await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true })).toBeVisible();
      await panel.getByLabel('Selecionar candidato 1 para revisão').check();
      await panel.getByText('Identidade descritiva manual', { exact: true }).first().click(); await panel.getByLabel('Nome provisório do candidato 1').fill(name);
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click(); await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
      if (level > 4) {
        await panel.getByLabel('Nome da Inata', { exact: true }).fill('Inata QA'); await panel.getByLabel('Conceito da Inata', { exact: true }).fill('Conceito QA');
        await panel.getByLabel('Reafirmo o plano de Primeiro Eco do candidato 1').check();
      }
      await panel.getByRole('button', { name: `Preparar fichas integrais N${level}` }).click();
      const sheet = panel.getByRole('article', { name: 'Ficha integral 1', exact: true }); await expect(sheet).toBeVisible(); await sheet.getByText('Como os talentos foram escolhidos', { exact: true }).click();
      await expect(sheet).toContainText(/81 talentos no catálogo, \d+ possíveis para este candidato\. Todos os possíveis foram avaliados/);
      await panel.getByRole('button', { name: 'Explicar as fichas' }).click(); await expect(panel.getByRole('list', { name: 'Talentos da ficha' })).toContainText('Escolhido pela avaliação do catálogo inteiro');
      page.once('dialog', dialog => dialog.accept()); await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click(); await expect.poll(async () => !!await npc(name)).toBe(true);
    };

    // Demônio puro de nível 7: só o Primeiro Eco Sobrenatural passa do teto 6.
    await open();
    await expect(panel.getByText(/Limites oficiais: até 20 candidatos por prévia; estimativa por amostra com 400, ou 100/)).toBeVisible();
    await panel.getByRole('combobox', { name: 'Origem e estágio', exact: true }).selectOption('pure-demon');
    await expect(panel.getByLabel('Nível', { exact: true })).toHaveAttribute('max', '6');
    await panel.getByRole('combobox', { name: 'Condição excepcional', exact: true }).selectOption('echo-supernatural');
    await expect(panel.getByLabel('Nível', { exact: true })).toHaveAttribute('max', '10');
    await panel.getByLabel('Nível', { exact: true }).fill('7'); await panel.getByLabel('Quantidade', { exact: true }).fill('1');
    await panel.getByLabel('Momento do Primeiro Eco do candidato 1').fill('Momento QA'); await panel.getByLabel('Fonte do Primeiro Eco do candidato 1').fill('Fonte QA');
    await panel.getByRole('combobox', { name: 'Papel do NPC', exact: true }).selectOption({ label: 'Artilharia' });
    await panel.getByRole('combobox', { name: 'Montar a ficha para funcionar bem', exact: true }).selectOption('100');
    await generate('Artilheiro QA', 7);
    await expect(panel.getByText('Papel: Artilharia', { exact: true })).toBeVisible();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true })).toContainText(/Conhece .*Strahl no posto \d \(central\).*Strahl: (dá para ativar|só com sacrifício vital)/);
    const demon = await npc('Artilheiro QA'), beam = demon.sheet.masteries.find(item => item.groupId === 'racial-strahl')!.rank;
    expect(demon.sheet.level).toBe(7); expect(beam).toBeGreaterThan(0); expect(demon.sheet.private.racialKnowledge).toContain(0);

    // O posto racial comprado também volta: de artilheiro para tanque, Strahl perde e a regeneração, intrínseca, recebe.
    await page.getByRole('button', { name: 'Fichas', exact: true }).click(); await page.getByRole('button', { name: /Artilheiro QA/ }).first().click();
    await page.getByText('Rebalancear pontos do NPC', { exact: true }).click(); await page.getByLabel('Redistribuir postos de maestria comprados').check();
    await page.getByRole('combobox', { name: 'Papel do NPC no rebalanceamento' }).selectOption({ label: 'Tanque' }); await page.getByRole('button', { name: 'Sugerir rebalanceamento' }).click();
    const racial = page.getByRole('region', { name: 'Rebalanceamento sugerido' });
    await expect(racial).toContainText('Maestria Strahl'); await expect(racial).toContainText('Maestria Regeneração'); expect(await npc('Artilheiro QA')).toEqual(demon);

    // O que ele já conhece fica pronto para a luta: revisão, preço de Energy e o rascunho do encontro. Nada muda na ficha.
    await page.getByText('Identidade racial (reservada)', { exact: true }).click();
    const ready = page.getByRole('form', { name: 'Preparar capacidades raciais para o combate' });
    await ready.getByLabel('Motivo da preparação').fill('Vai lutar'); await ready.getByRole('button', { name: 'Preparar para o combate' }).click();
    await expect.poll(async () => JSON.stringify(await view())).toContain('racial-strahl-ativar');
    expect((await npc('Artilheiro QA')).sheet.masteries).toEqual(demon.sheet.masteries);
    await page.getByRole('button', { name: 'Combate', exact: true }).click(); await page.getByText('Preparar encontro (mestre)', { exact: true }).click();
    await page.getByText('Modo avançado', { exact: true }).click();
    await page.getByRole('button', { name: 'Listar fichas inicializadas no rascunho' }).click();
    const drafted = JSON.parse(await page.getByLabel('Perfis aprovados (JSON)').inputValue()) as { attacks: { strahl?: { id: string } }[]; regeneration?: { id: string } }[];
    expect(drafted[0]!.attacks[0]!.strahl!.id).toBe('racial-strahl'); expect(drafted[0]!.regeneration!.id).toBe('racial-regeneration');

    // A ficha vira receita: posto racial exato e faixa de uma convencional.
    await open(); await panel.getByRole('combobox', { name: 'Origem e estágio', exact: true }).selectOption('pure-demon');
    await panel.getByText('Receita a partir de um personagem', { exact: true }).click(); await panel.getByRole('combobox', { name: 'Personagem', exact: true }).selectOption({ label: 'Artilheiro QA' });
    await panel.getByText('Maestrias', { exact: true }).first().click();
    await panel.getByRole('combobox', { name: /^Strahl: posto/ }).selectOption('fix');
    await panel.getByRole('combobox', { name: /^Arcos/ }).selectOption('range');
    await panel.getByRole('combobox', { name: /^Posto mínimo de Arcos/ }).selectOption('1'); await panel.getByRole('combobox', { name: /^Posto máximo de Arcos/ }).selectOption('1');
    await panel.getByRole('button', { name: 'Levar a ficha para o formulário' }).click(); await expect(panel.getByText(/Formulário preenchido com a ficha de “Artilheiro QA”/)).toBeVisible();
    await panel.getByLabel('Nível', { exact: true }).fill('6'); await panel.getByLabel('Quantidade', { exact: true }).fill('2'); await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(new RegExp(`Limites pedidos: .*Arcos exatamente 1.*Strahl exatamente ${beam}`))).toBeVisible();
    // Sem orçamento, o pedido é recusado: nenhum posto desce em silêncio.
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    for (const name of ['Arcos', 'Escudos']) for (const side of ['Mínimo', 'Máximo']) await panel.getByLabel(`${side} de ${name}`, { exact: true }).fill('5');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click(); await expect(panel.getByText(/Os postos de maestria pedidos não cabem/)).toBeVisible();

    // Humano de nível 4: devolve postos e talentos comprados e escolhe de novo.
    await open(); await panel.getByLabel('Nível', { exact: true }).fill('4'); await panel.getByLabel('Quantidade', { exact: true }).fill('1');
    await panel.getByRole('combobox', { name: 'Papel do NPC', exact: true }).selectOption({ label: 'Tanque' }); await panel.getByRole('combobox', { name: 'Montar a ficha para funcionar bem', exact: true }).selectOption('100');
    await generate('Guarda QA', 4);
    const before = await npc('Guarda QA'), root = catalog.find(item => item.id.endsWith('B') && before.sheet.talents.some(own => own.definitionId === item.id))!.prerequisites[0];
    await page.getByRole('button', { name: 'Fichas', exact: true }).click(); await page.getByRole('button', { name: /Guarda QA/ }).first().click();
    await page.getByText('Rebalancear pontos do NPC', { exact: true }).click();
    await page.getByLabel('Redistribuir postos de maestria comprados').check(); await page.getByLabel('Trocar talentos comprados').check();
    await page.getByRole('combobox', { name: 'Papel do NPC no rebalanceamento' }).selectOption({ label: 'Artilharia' }); await page.getByLabel('Manter a ficha parecida, em %').fill('0');
    await page.getByRole('combobox', { name: `Talento ${root}`, exact: true }).selectOption('drop');
    await page.getByRole('button', { name: 'Sugerir rebalanceamento' }).click();
    const found = page.getByRole('region', { name: 'Rebalanceamento sugerido' });
    await expect(found.getByRole('list', { name: 'Troca de talentos' })).toContainText(new RegExp(`Sai Talento ${root}, e com ele Talento ${root.replace(/A$/, 'B')}`));
    expect(await npc('Guarda QA')).toEqual(before);
    await found.getByLabel('Motivo do rebalanceamento').fill('Virou atirador'); await found.getByRole('button', { name: 'Prévia do rebalanceamento' }).click(); await page.getByRole('button', { name: 'Confirmar ficha' }).click();
    await expect.poll(async () => (await npc('Guarda QA')).sheet.history.at(-1)?.action).toBe('AdministrativeRebalance');
    const after = await npc('Guarda QA'), bought = (item: Npc) => item.sheet.masteries.reduce((sum, row) => sum + row.purchasedPoints, 0);
    expect(bought(after)).toBe(bought(before)); expect(after.sheet.masteries).not.toEqual(before.sheet.masteries);
    expect(after.sheet.talents.some(own => own.definitionId === root)).toBe(false);
  } finally { await gm.close(); }
});
