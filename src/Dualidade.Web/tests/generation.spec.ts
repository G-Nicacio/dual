import { test, expect, type Page, type Route } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import type { Mesa } from '../src/mesa';
import type { ProjectionPacket } from '../src/projection-stream';
import type { QuickPreview } from '../src/generationReview';

const id = '00000000-0000-4000-8000-000000000091';
const path = `/api/campaigns/${id}/generation/quick-preview`;
const seed = '18446744073709551615';
function preview(revision = 1): QuickPreview {
  return { campaignRevision: revision, seed, recipeVersion: 'fixture-only', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1', level: 1,
    potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [], masteryStatus: 'conventional_only',
    budget: { attributes: 120, skills: 18, masteries: 2, talents: 4 }, pending: ['talents', 'equipment', 'power_index', 'confirmation'],
    candidates: [0, 1, 2].map(slot => ({ slot, attributes: Array.from({ length: 6 }, (_, kind) => ({ kind, natural: 10, cost: 10, invested: 10, base: 20, modifier: 3 })),
      skills: [{ id: 'athletics', points: 2 }], masteries: [{ id: 'fixture', name: 'Fixture', rank: 1, purchasedPoints: 1, experience: 0 }],
      provisionalResources: { hpMaximum: 100 + slot * 10, currentHp: 100 + slot * 10, reserve: 1000 + slot * 100,
        currentEnergy: 1000 + slot * 100, protected: 500, limit: 200, control: .5, passivePool: 30 } })) };
}
// O servidor devolve os limites da receita junto da prévia; o formulário novo sempre manda o papel.
const echoed = <T extends object>(route: Route, answer: T) => { const { limits } = route.request().postDataJSON() as { limits?: object }; return { ...answer, ...(limits && { limits }) }; };
async function fixture(page: Page, master = true) {
  let view: Mesa = { id, name: 'Campanha sintética', isGameMaster: master, revision: master ? 1 : null,
    characters: [], entries: [], notifications: [], members: [], invites: [], talentCatalog: [], masteryRankCosts: null, masteryCatalog: [] };
  await page.route('**/api/auth/me', route => route.fulfill({ json: { id: 'fixture-user', displayName: 'Fixture', email: 'fixture@dualidade.test' } }));
  await page.route('**/api/auth/csrf', route => route.fulfill({ json: { token: 'fixture-token' } }));
  await page.route('**/api/campaigns', route => route.fulfill({ json: [{ id, name: view.name }] }));
  await page.route('**/hubs/campaigns/negotiate*', route => route.fulfill({ json: { negotiateVersion: 1, connectionId: 'fixture', connectionToken: 'fixture', availableTransports: [{ transport: 'WebSockets', transferFormats: ['Text'] }] } }));
  let send!: (packet: ProjectionPacket) => void;
  let revoke!: () => void;
  let reset!: () => void;
  let drop!: () => void;
  let subscriptions = 0; let sequence = 0;
  await page.routeWebSocket('**/hubs/campaigns*', socket => {
    const raw = (value: unknown) => socket.send(JSON.stringify(value) + '\u001e');
    send = packet => raw({ type: 1, target: 'SessionProjection', arguments: [packet] });
    drop = () => void socket.close();
    revoke = () => raw({ type: 1, target: 'AccessRevoked', arguments: [] });
    socket.onMessage(message => {
      for (const part of String(message).split('\u001e').filter(Boolean)) {
        const input = JSON.parse(part) as { protocol?: string; target?: string; invocationId?: string };
        if (input.protocol) { raw({}); continue; }
        if (input.target !== 'SubscribeStream') continue;
        subscriptions++; sequence = 0;
        const respond = () => { send({ streamId: `stream-${subscriptions}`, sequence: 0, reset: true, snapshot: view, events: [] }); raw({ type: 3, invocationId: input.invocationId }); };
        if (subscriptions === 1) respond(); else reset = respond;
      }
    });
  });
  let requests = 0; let writes = 0;
  await page.route(`**/api/campaigns/${id}/commands`, route => { writes++; return route.fulfill({ status: 500, json: {} }); });
  await page.route(`**${path}`, route => { requests++; return route.fulfill({ json: echoed(route, preview(view.revision ?? 1)) }); });
  await page.goto(`/#campaign/${id}`);
  await expect(page.getByRole('heading', { name: view.name, exact: true })).toBeVisible();
  return {
    open: async () => { await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click(); await expect(page.getByRole('region', { name: 'Gerador de NPCs', exact: true })).toBeVisible(); },
    update: (revision: number) => { view = { ...view, revision }; sequence++; send({ streamId: `stream-${subscriptions}`, sequence, reset: false, snapshot: view, events: [{ sequence, kind: 'projection_changed' }] }); },
    gap: () => { sequence += 2; send({ streamId: `stream-${subscriptions}`, sequence, reset: false, snapshot: view, events: [{ sequence, kind: 'projection_changed' }] }); },
    resume: () => reset(), drop: () => drop(), subscriptions: () => subscriptions, revoke: () => revoke(), requests: () => requests, writes: () => writes,
  };
}
const panel = (page: Page) => page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
const card = (page: Page, n: number) => page.getByRole('article', { name: `Candidato ${n}`, exact: true });
async function generate(page: Page) {
  await panel(page).getByLabel('Seed decimal').fill(seed);
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial', exact: true }).click();
  await expect(panel(page).getByText(`3 candidatos parciais gerados. Seed ${seed}.`, { exact: true })).toBeVisible();
}

test('gerador: rascunho com orçamento de maestria antigo permanece legível e somente leitura', async ({ page }) => {
  const f = await fixture(page); await f.open();
  const draftId = '00000000-0000-4000-8000-000000000192';
  const currentFixture = preview();
  const historical: QuickPreview = { ...currentFixture, masteryBudgetVersion: undefined,
    budget: { ...currentFixture.budget, masteries: 3 } }; // pre-C1 snapshot
  const review = [
    { slot: 0, favorite: true, selected: true, discarded: false, name: 'Nome histórico', description: 'Descrição histórica' },
    { slot: 1, favorite: false, selected: false, discarded: false, name: 'Outro nome', description: '' },
    { slot: 2, favorite: false, selected: false, discarded: true, name: '', description: '' },
  ];
  await page.route(`**/api/campaigns/${id}/generation/quick-drafts`, route => route.fulfill({ json: {
    currentCampaignRevision: 1, items: [{ draftId, draftRevision: 1, campaignRevision: 1, requiresRevalidation: true,
      staleReason: 'mastery_budget_version_changed', level: 1, seed, quantity: 3, selected: 1, favorites: 1, discarded: 1 }], next: null,
  } }));
  await page.route(`**/api/campaigns/${id}/generation/quick-drafts/${draftId}`, route => route.fulfill({ json: {
    draftId, draftRevision: 1, currentCampaignRevision: 1, requiresRevalidation: true,
    staleReason: 'mastery_budget_version_changed', preview: historical, review,
  } }));
  await panel(page).getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
  const item = page.getByRole('article', { name: `Rascunho ${draftId}` });
  await expect(item).toContainText('Versão histórica do orçamento de maestrias');
  await expect(item.getByRole('button', { name: 'Abrir rascunho listado' })).toBeEnabled();
  await expect(item.getByRole('button', { name: 'Revalidar e abrir rascunho' })).toHaveCount(0);
  await expect(item.getByText('Recuperar revisão como cópia', { exact: true })).toHaveCount(0);
  await item.getByRole('button', { name: 'Abrir rascunho listado' }).click();
  const staleBanner = panel(page).getByText(/Este rascunho usa uma versão antiga/);
  await expect(staleBanner).toContainText('somente para leitura');
  await expect(panel(page).getByLabel('Nome provisório do candidato 1')).toHaveValue('Nome histórico');
  await expect(card(page, 1).getByRole('checkbox')).toBeDisabled();
  await expect(card(page, 1).getByRole('button', { name: 'Remover favorito candidato 1' })).toBeDisabled();
  await expect(panel(page).getByLabel('Nome provisório do candidato 1')).toBeDisabled();
  expect(f.writes()).toBe(0);
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial' }).click();
  await expect(staleBanner).toHaveCount(0);
  await expect(card(page, 1).getByRole('checkbox')).toBeEnabled();
});

test('gerador: teclado, seleção oculta, identidade, descarte e exportação parcial', async ({ page }) => {
  const f = await fixture(page); await f.open();
  await panel(page).getByLabel('Seed decimal').fill(seed);
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial' }).focus(); await page.keyboard.press('Enter');
  await expect(card(page, 1)).toBeVisible();
  await card(page, 1).getByText('Identidade descritiva manual', { exact: true }).click();
  await card(page, 1).getByLabel('Nome provisório do candidato 1').fill('Capitão');
  const favorite = card(page, 1).getByRole('button', { name: 'Favoritar candidato 1' });
  await expect(favorite).toHaveAttribute('aria-pressed', 'false');
  await favorite.focus(); await page.keyboard.press('Space');
  await expect(card(page, 1).getByRole('button', { name: 'Remover favorito candidato 1' })).toHaveAttribute('aria-pressed', 'true');
  await card(page, 1).getByRole('checkbox').check(); await card(page, 2).getByRole('checkbox').check();
  await panel(page).getByLabel('Filtrar candidatos').selectOption('favorites');
  await expect(card(page, 2)).toHaveCount(0);
  await expect(panel(page).getByText('1 visíveis de 3 · 2 selecionados · 1 favoritos · 0 descartados')).toBeVisible();
  await panel(page).getByLabel('Filtrar candidatos').selectOption('active');
  await card(page, 2).getByRole('button', { name: 'Descartar', exact: true }).click();
  const downloading = page.waitForEvent('download'); await panel(page).getByRole('button', { name: 'Exportar seleção JSON' }).click();
  const download = await downloading; const file = await download.path(); expect(file).not.toBeNull();
  const data = JSON.parse(await readFile(file!, 'utf8'));
  expect(data.canonical).toBe(false); expect(data.seed).toBe(seed); expect(data.candidates.map((c: { slot: number }) => c.slot)).toEqual([0]);
  expect(data.manualIdentity).toEqual([{ slot: 0, name: 'Capitão', description: '', provenance: 'manual' }]);
  await panel(page).getByLabel('Filtrar candidatos').selectOption('discarded'); await card(page, 2).getByRole('button', { name: 'Restaurar' }).click();
  await panel(page).getByLabel('Filtrar candidatos').selectOption('active'); await expect(card(page, 2).getByRole('checkbox')).not.toBeChecked();
  expect(f.requests()).toBe(1); expect(f.writes()).toBe(0);
});

test('gerador: feedback de espera, falha recuperável, bloqueio duplicado e validação local', async ({ page }) => {
  const f = await fixture(page); await f.open(); let calls = 0;
  let release!: () => void; const wait = new Promise<void>(resolve => { release = resolve; });
  await page.route(`**${path}`, async route => {
    calls++;
    if (calls === 1) { await wait; return route.abort('failed'); }
    expect(route.request().postDataJSON()).toMatchObject({ expectedRevision: 1, seed });
    return route.fulfill({ json: echoed(route, preview()) });
  });
  await panel(page).getByLabel('Seed decimal').fill(seed);
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial' }).click();
  await expect(panel(page).getByRole('status')).toHaveText('Gerando prévia parcial. Aguarde a resposta do motor.');
  await expect(panel(page).getByRole('button', { name: 'Gerando…' })).toBeDisabled();
  await expect(panel(page).getByLabel('Seed decimal')).toBeDisabled();
  const generationForm = panel(page).getByRole('form', { name: 'Gerar prévia de NPCs', exact: true });
  await expect(panel(page).getByRole('form', { name: 'Reabrir rascunho privado', exact: true })).toBeVisible();
  await expect(generationForm).toHaveCount(1);
  await generationForm.evaluate(form => form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true })));
  release(); await expect(panel(page).getByRole('alert')).toContainText('Tente novamente');
  await expect(panel(page).getByLabel('Seed decimal')).toHaveValue(seed);
  await generate(page); expect(calls).toBe(2);
  await card(page, 1).getByRole('checkbox').check();
  await panel(page).getByText('Opções avançadas de atributos', { exact: true }).click();
  const specialization = panel(page).getByRole('combobox', { name: 'Especialização', exact: true });
  await specialization.selectOption('75');
  await expect(specialization).toHaveValue('75');
  const primary2 = panel(page).getByRole('combobox', { name: 'Primário 2', exact: true });
  await primary2.selectOption('0');
  await expect(primary2).toHaveValue('0');
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial' }).click();
  await expect(panel(page).getByRole('alert')).toContainText('quatro atributos distintos');
  await expect(card(page, 1).getByRole('checkbox')).toBeChecked(); expect(calls).toBe(2); expect(f.writes()).toBe(0);
});

test('gerador: revisão nova e lacuna preservam o trabalho; conferência libera salvar; revogação remove tudo', async ({ page }) => {
  const f = await fixture(page); await f.open(); await generate(page);
  await card(page, 1).getByRole('checkbox').check(); await card(page, 1).getByText('Identidade descritiva manual', { exact: true }).click(); await card(page, 1).getByLabel(/^Nome provis/).fill('Capitã Vera');
  f.update(2);
  await expect(panel(page).getByText('A mesa mudou desde esta prévia.', { exact: false })).toBeVisible();
  await expect(card(page, 1).getByRole('checkbox')).toBeChecked(); await expect(card(page, 1).getByLabel(/^Nome provis/)).toHaveValue('Capitã Vera');
  await panel(page).getByRole('button', { name: 'Salvar rascunho privado' }).click();
  await expect(panel(page).getByRole('alert')).toContainText('A mesa mudou'); // nunca salva contra a revisão antiga
  await panel(page).getByRole('button', { name: 'Conferir na mesa atual' }).click();
  await expect(panel(page).getByText('Prévia conferida na mesa atual.', { exact: false })).toBeVisible();
  await expect(panel(page).getByRole('button', { name: 'Conferir na mesa atual' })).toHaveCount(0);
  await expect(card(page, 1).getByLabel(/^Nome provis/)).toHaveValue('Capitã Vera');
  f.gap(); await expect.poll(f.subscriptions).toBe(2);
  await expect(panel(page)).toHaveCount(0); f.resume(); // oculta enquanto desatualizada, volta como estava
  await expect(card(page, 1).getByLabel(/^Nome provis/)).toHaveValue('Capitã Vera'); await expect(card(page, 1).getByRole('checkbox')).toBeChecked();
  f.revoke(); await expect(page.locator('section.generation-panel')).toHaveCount(0);
  await expect(page.getByRole('alert')).toContainText('Não encontramos este recurso.'); expect(f.writes()).toBe(0);
});

test('sessão expirada durante a queda apaga a visão guardada e volta ao login', async ({ page }) => {
  const f = await fixture(page); await f.open(); await generate(page);
  await page.route('**/hubs/campaigns/negotiate*', route => route.fulfill({ status: 401, body: '' }));
  f.gap(); await expect.poll(f.subscriptions).toBe(2); f.drop();
  await page.getByRole('button', { name: 'Reconectar', exact: true }).click({ timeout: 60_000 });
  await expect(page.locator('section.generation-panel')).toHaveCount(0); await expect(page.getByLabel(/senha/i)).toBeVisible();
});

test('gerador: candidatos diferentes na mesa nova não herdam nomes', async ({ page }) => {
  const f = await fixture(page); await f.open(); await generate(page);
  await card(page, 1).getByText('Identidade descritiva manual', { exact: true }).click(); await card(page, 1).getByLabel(/^Nome provis/).fill('Capitã Vera'); f.update(2);
  const other = preview(2); other.candidates[0].skills[0].points = 1;
  await page.route(`**${path}`, route => route.fulfill({ json: echoed(route, other) }));
  await panel(page).getByRole('button', { name: 'Conferir na mesa atual' }).click();
  await expect(panel(page).getByRole('alert')).toContainText('candidatos diferentes');
  await expect(card(page, 1).getByLabel(/^Nome provis/)).toHaveValue('Capitã Vera');
  await expect(panel(page).getByRole('button', { name: 'Conferir na mesa atual' })).toBeVisible();
});

test('gerador: resposta obsoleta rejeitada e jogador não vê a aba', async ({ page, browser }) => {
  const f = await fixture(page); await f.open();
  await page.route(`**${path}`, route => route.fulfill({ json: echoed(route, preview(0)) }));
  await panel(page).getByRole('button', { name: 'Gerar prévia parcial' }).click();
  await expect(panel(page).getByRole('alert')).toContainText('A campanha mudou'); await expect(card(page, 1)).toHaveCount(0);
  expect(f.writes()).toBe(0);
  const player = await browser.newPage();
  try {
    const other = await fixture(player, false);
    await expect(player.getByRole('button', { name: 'Gerador de NPCs', exact: true })).toHaveCount(0);
    await expect(panel(player)).toHaveCount(0); expect(other.requests()).toBe(0); expect(other.writes()).toBe(0);
  } finally { await player.close(); }
});

test('gerador: lado a lado inclui o oculto pelo filtro, mostra o desconhecido e cabe na tela estreita', async ({ page }) => {
  const f = await fixture(page);
  await page.route(`**${path}`, route => { const answer = preview(); answer.candidates[0].masteries = null; return route.fulfill({ json: echoed(route, answer) }); });
  await f.open(); await generate(page);
  await card(page, 1).getByText('Identidade descritiva manual', { exact: true }).click();
  await card(page, 1).getByLabel('Nome provisório do candidato 1').fill('X'.repeat(120));
  await panel(page).getByRole('button', { name: 'Selecionar ativos visíveis' }).click();
  await panel(page).getByLabel('Filtrar candidatos').selectOption('favorites');
  await panel(page).getByText('Comparar selecionados lado a lado', { exact: true }).click();
  const defined = panel(page).getByRole('region', { name: 'Selecionados: definido nesta prévia' });
  await expect(defined.getByRole('columnheader')).toHaveText(['Propriedade', `Candidato 1 · ${'X'.repeat(120)}`, 'Candidato 2', 'Candidato 3']);
  await expect(defined.getByRole('row', { name: 'Maestria Arcos desconhecido 0 0', exact: true })).toBeVisible();
  await expect(panel(page).getByRole('region', { name: 'Selecionados: projeção preliminar' }).getByRole('row', { name: 'HP máximo 100 110 120', exact: true })).toBeVisible();
  const groups = panel(page).getByRole('region', { name: 'Comparação de selecionados' }).getByLabel(/^Métrica/).locator('optgroup');
  await expect(groups.nth(0)).toHaveAttribute('label', 'Definido nesta prévia'); await expect(groups.nth(0).locator('option')).toHaveText(['Potencial', 'Estoque verdadeiro de Energy']);
  await expect(groups.nth(1)).toHaveAttribute('label', 'Projeção preliminar'); await expect(groups.nth(1).locator('option')).toHaveCount(10);
  await page.setViewportSize({ width: 390, height: 844 });
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(f.writes()).toBe(0);
});

test('gerador: layout desktop e móvel, tema, tabelas acessíveis e estatísticas', async ({ page }, info) => {
  const f = await fixture(page); await f.open(); await generate(page);
  await panel(page).getByRole('button', { name: 'Selecionar ativos visíveis' }).click();
  const stats = panel(page).getByRole('region', { name: 'Estatísticas da população' });
  await expect(stats.getByRole('status')).toHaveText('3/3 observações disponíveis · 0 indisponíveis.');
  await expect(stats.getByText('3/3 pares completos. r = 1', { exact: true })).toBeVisible();
  await stats.getByLabel('Intervalos do histograma').selectOption('8');
  await expect(stats.getByRole('region', { name: 'Frequências do histograma' }).locator('tbody tr')).toHaveCount(8);
  await card(page, 1).getByText('Identidade descritiva manual', { exact: true }).click();
  await card(page, 1).getByLabel('Nome provisório do candidato 1').fill('X'.repeat(120));
  await page.setViewportSize({ width: 1440, height: 1000 });
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: info.outputPath('gerador-desktop.png'), fullPage: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('button', { name: 'Tema escuro' }).click();
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  const table = card(page, 1).getByRole('region', { name: 'Tabela de atributos' });
  await table.focus(); await expect(table).toBeFocused();
  await page.screenshot({ path: info.outputPath('gerador-mobile.png'), fullPage: true });
  expect(f.writes()).toBe(0);
});
