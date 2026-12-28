import { test, expect, type BrowserContext } from '@playwright/test';
import process from 'node:process';
import { readFile } from 'node:fs/promises';
import { login, post } from './helpers';
import { matchesComposite, type CompositeRequest, type CompositeResult } from '../src/composite';
import type { QuickPreview } from '../src/generationReview';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL descartável.');

test('gerador real: mestre, replay, leitura sem gravação e sigilo', async ({ browser }) => {
  // Percurso longo: passa dos 20 segundos com a máquina livre, perto demais do limite padrão.
  test.setTimeout(60_000);
  const gm = await browser.newContext();
  const player = await browser.newContext();
  const outsider = await browser.newContext();
  try {
    await login(gm.request);
    const actor = await login(player.request, 'a@dualidade.test');
    await login(outsider.request, 'b@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA gerador ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json() as { id: string }).id;
    const path = `/api/campaigns/${id}`;
    const view = async () => {
      const response = await gm.request.get(path);
      expect(response.status()).toBe(200);
      return response.json() as Promise<{ revision: number; characters: unknown[] }>;
    };
    const invite = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 9, email: actor.email });
    expect(invite.status()).toBe(200);
    const inviteCode = (await invite.json() as { inviteCode: string }).inviteCode;
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode })).status()).toBe(200);
    const before = await view();
    const endpoint = `${path}/generation/quick-preview`;
    const recipe = { expectedRevision: before.revision, seed: '18446744073709551615', quantity: 3, level: 4, potential: 1, energyStock: 10000, variability: .25, variabilityOverrides: { skills: 1 } };
    const response = await post(gm.request, endpoint, recipe);
    expect(response.status()).toBe(200);
    const first = await response.json() as QuickPreview;
    expect(first.seed).toBe(recipe.seed);
    expect(first.candidates).toHaveLength(3);
    expect(first.pending).toContain('confirmation');
    for (const row of first.candidates) {
      expect(row.attributes.reduce((sum, a) => sum + a.cost + a.invested, 0)).toBe(first.budget.attributes);
      expect(row.skills.reduce((sum, s) => sum + s.points, 0)).toBe(first.budget.skills);
      expect(row.provisionalResources.hpMaximum).toBe(row.provisionalResources.currentHp);
    }
    const replay = await post(gm.request, endpoint, { ...recipe, quantity: 5 });
    expect(replay.status()).toBe(200);
    expect((await replay.json() as QuickPreview).candidates.slice(0, 3)).toEqual(first.candidates);
    const stale = await post(gm.request, endpoint, { ...recipe, expectedRevision: -1 });
    expect(stale.status()).toBe(409);
    for (const context of [player, outsider]) {
      const denied = await post(context.request, endpoint, { ...recipe, expectedRevision: -1, seed: 'invalid' });
      expect(denied.status()).toBe(404);
      expect(await denied.json()).toEqual({ error: 'not_found' });
    }
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4');
    await panel.getByLabel('Seed decimal').fill(recipe.seed);
    await panel.getByLabel('Faixa de estoque').selectOption('fixed');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(`3 candidatos parciais gerados. Seed ${recipe.seed}.`)).toBeVisible();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true })).toBeVisible();
    await panel.getByRole('button', { name: 'Favoritar candidato 1', exact: true }).click();
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByText('Identidade descritiva manual', { exact: true }).first().click();
    await panel.getByLabel('Nome provisório do candidato 1').fill('NPC privado');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const readiness = `${path}/generation/quick-drafts/${draftId}/confirmation-readiness`;
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Confirmação bloqueada.', { exact: true })).toBeVisible();
    await expect(panel.getByText('Candidato 1 · 16 pontos de talento pendentes')).toBeVisible();
    await panel.getByLabel('Nome provisório do candidato 1').fill('Alteração local');
    await expect(panel.getByText('Confirmação bloqueada.', { exact: true })).toHaveCount(0);
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('A revisão local difere da salva.', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Desfazer alteração local' }).click();
    await expect(panel.getByLabel('Nome provisório do candidato 1')).toHaveValue('NPC privado');
    for (const context of [player, outsider]) {
      const denied = await post(context.request, readiness, { expectedDraftRevision: -1, expectedCampaignRevision: -1, review: [] });
      expect(denied.status()).toBe(404);
      expect(await denied.json()).toEqual({ error: 'not_found' });
    }
    expect(await view()).toEqual(before);
    for (const context of [player, outsider]) {
      const deniedCopy = await context.request.get(`${path}/generation/quick-drafts/${draftId}/revisions/1/copy-preview?expectedCampaignRevision=${before.revision}`);
      expect(deniedCopy.status()).toBe(404);
      expect(await deniedCopy.json()).toEqual({ error: 'not_found' });
      const deniedList = await context.request.get(`${path}/generation/quick-drafts`);
      expect(deniedList.status()).toBe(404);
      expect(await deniedList.json()).toEqual({ error: 'not_found' });
      const denied = await context.request.get(`${path}/generation/quick-drafts/${draftId}`);
      expect(denied.status()).toBe(404);
      expect(await denied.json()).toEqual({ error: 'not_found' });
      const deniedSave = await post(context.request, `${path}/generation/quick-drafts`, {
        draftId, expectedDraftRevision: 1, recipeVersion: first.recipeVersion, algorithmVersion: first.algorithmVersion,
        recipe, review: first.candidates.map(row => ({ slot: row.slot, favorite: false, selected: false, discarded: false })),
      });
      expect(deniedSave.status()).toBe(404);
    }
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
    await expect(listed.getByText('Nível 4 · 3 candidatos · revisão 1', { exact: true })).toBeVisible();
    await expect(listed.getByText(`Seed ${recipe.seed} · 1 selecionados · 1 favoritos · 0 descartados`, { exact: true })).toBeVisible();
    await listed.getByRole('button', { name: 'Abrir rascunho listado', exact: true }).click();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true }).getByRole('heading')).toHaveText('Candidato 1 — NPC privado');
    await expect(panel.getByLabel('Selecionar candidato 1 para revisão')).toBeChecked();
    await expect(panel.getByRole('button', { name: 'Remover favorito candidato 1', exact: true })).toBeVisible();
    const playerPage = await player.newPage();
    await playerPage.goto(`/#campaign/${id}`);
    await expect(playerPage.getByRole('button', { name: 'Mesa', exact: true })).toBeVisible();
    await expect(playerPage.getByRole('button', { name: 'Gerador de NPCs', exact: true })).toHaveCount(0);
    const after = await view();
    expect(after.revision).toBe(before.revision);
    expect(after.characters).toEqual(before.characters);
    const renamed = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: after.revision, action: 11, name: 'QA revalidação' });
    expect(renamed.status()).toBe(200);
    const renamedView = await view();
    for (const context of [player, outsider]) {
      const denied = await post(context.request, `${path}/generation/quick-drafts/${draftId}/revalidate`, {
        expectedDraftRevision: 1, expectedCampaignRevision: renamedView.revision,
      });
      expect(denied.status()).toBe(404);
    }
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.', { exact: true })).toBeVisible();
    const openHistorical = listed.getByRole('button', { name: 'Abrir rascunho listado', exact: true });
    await expect(openHistorical).toBeEnabled();
    const campaignBeforeReadOnly = await view();
    const draftBeforeReadOnlyResponse = await gm.request.get(`${path}/generation/quick-drafts/${draftId}`);
    expect(draftBeforeReadOnlyResponse.status()).toBe(200);
    const draftBeforeReadOnly = await draftBeforeReadOnlyResponse.json();
    expect(draftBeforeReadOnly.requiresRevalidation).toBe(true);
    await openHistorical.click();
    await expect(panel.getByText('Rascunho histórico em modo somente leitura até revalidação explícita.', { exact: true })).toBeVisible();
    await expect(panel.getByLabel('Nome provisório do candidato 1')).toBeDisabled();
    await expect(panel.getByLabel('Selecionar candidato 1 para revisão')).toBeDisabled();
    const historicalCandidate = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await expect(historicalCandidate.getByRole('button', { name: 'Remover favorito candidato 1', exact: true })).toBeDisabled();
    await expect(historicalCandidate.getByRole('button', { name: 'Descartar', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Salvar rascunho privado', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Verificar pendências de confirmação', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Preparar fichas integrais N4', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Duplicar como novo rascunho', exact: true })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true })).toHaveCount(0);
    expect(await view()).toEqual(campaignBeforeReadOnly);
    const draftAfterReadOnlyResponse = await gm.request.get(`${path}/generation/quick-drafts/${draftId}`);
    expect(draftAfterReadOnlyResponse.status()).toBe(200);
    expect(await draftAfterReadOnlyResponse.json()).toEqual(draftBeforeReadOnly);
    await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true }).getByRole('heading')).toHaveText('Candidato 1 — NPC privado');
    await expect(panel.getByLabel('Selecionar candidato 1 para revisão')).toBeChecked();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    await expect(listed.getByText('Nível 4 · 3 candidatos · revisão 2', { exact: true })).toBeVisible();
    expect(await view()).toEqual(renamedView);
    await listed.getByText('Recuperar revisão como cópia', { exact: true }).click();
    await listed.getByLabel('Revisão de origem').fill('1');
    await listed.getByRole('button', { name: 'Abrir revisão como cópia' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveCount(0);
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true }).getByRole('heading')).toHaveText('Candidato 1 — NPC privado');
    await expect(panel.getByLabel('Selecionar candidato 1 para revisão')).toBeChecked();
    const untouched = await gm.request.get(`${path}/generation/quick-drafts/${draftId}`);
    expect(untouched.status()).toBe(200);
    expect((await untouched.json()).draftRevision).toBe(2);
    await listed.getByRole('button', { name: 'Abrir rascunho listado', exact: true }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await panel.getByLabel('Seed de regeneração').fill('27');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect(panel.getByText('Regeneração concluída em nova prévia local.', { exact: false })).toBeVisible();
    await expect(panel.getByText(`Candidato 1 · seed de perícias ${recipe.seed} · seed de maestrias 27`)).toBeVisible();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true }).getByRole('heading')).toHaveText('Candidato 1 — NPC privado');
    await panel.getByRole('button', { name: 'Desfazer alteração local' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await expect(panel.getByText('Revisão salva: 2.', { exact: false })).toBeVisible();
    await expect(panel.getByText(`Candidato 1 · seed de perícias ${recipe.seed} · seed de maestrias 27`)).toHaveCount(0);
    await panel.getByRole('button', { name: 'Refazer alteração local' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveCount(0);
    await expect(panel.getByText(`Candidato 1 · seed de perícias ${recipe.seed} · seed de maestrias 27`)).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Desfazer alteração local' })).toBeDisabled();
    await expect(panel.getByRole('button', { name: 'Refazer alteração local' })).toBeDisabled();
    const branchId = await panel.getByLabel('ID para reabrir').inputValue();
    expect(branchId).not.toBe(draftId);
    const branch = await gm.request.get(`${path}/generation/quick-drafts/${branchId}`);
    expect(branch.status()).toBe(200);
    const branchPreview = (await branch.json()).preview as QuickPreview;
    expect(branchPreview.seedOverrides).toEqual([{ slot: 0, skillsSeed: null, masteriesSeed: '27' }]);
    expect(branchPreview.candidates.slice(1)).toEqual(first.candidates.slice(1));
    expect(branchPreview.candidates[0].attributes).toEqual(first.candidates[0].attributes);
    expect(branchPreview.candidates[0].skills).toEqual(first.candidates[0].skills);
    await panel.getByLabel('Regenerar também atributos investidos (destravar atributos)').check();
    await panel.getByLabel('Preservar investimento de FOR', { exact: true }).check();
    await panel.getByLabel('Seed de regeneração').fill('28');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect(panel.getByText('Regeneração concluída em nova prévia local.', { exact: false })).toBeVisible();
    await expect(panel.getByText(`Candidato 1 · seed de perícias ${recipe.seed} · seed de maestrias 28 · seed de atributos 28`)).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const attributeBranchId = await panel.getByLabel('ID para reabrir').inputValue();
    expect(attributeBranchId).not.toBe(branchId);
    const attributeBranch = await gm.request.get(`${path}/generation/quick-drafts/${attributeBranchId}`);
    expect(attributeBranch.status()).toBe(200);
    const attributePreview = (await attributeBranch.json()).preview as QuickPreview;
    const strength = branchPreview.candidates[0].attributes.find(a => a.kind === 0)!;
    expect(attributePreview.seedOverrides).toEqual([{ slot: 0, skillsSeed: null, masteriesSeed: '28', attributesSeed: '28', attributePins: [{ kind: 0, invested: strength.invested, origin: 1 }] }]);
    expect(attributePreview.candidates[0].attributes.find(a => a.kind === 0)).toEqual(strength);
    expect(attributePreview.candidates.slice(1)).toEqual(first.candidates.slice(1));
    expect(attributePreview.candidates[0].skills).toEqual(first.candidates[0].skills);
    expect(attributePreview.candidates[0].attributes.map(a => [a.kind, a.natural, a.cost])).toEqual(first.candidates[0].attributes.map(a => [a.kind, a.natural, a.cost]));
    expect(attributePreview.candidates[0].attributes.reduce((total, a) => total + a.cost + a.invested, 0)).toBe(attributePreview.budget.attributes);
    await panel.getByLabel('Regenerar também atributos investidos (destravar atributos)').uncheck();
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByText('Travas individuais de perícias', { exact: true }).click();
    await panel.getByLabel('Preservar perícia Atletismo', { exact: true }).check();
    await panel.getByText('Travas individuais de maestrias', { exact: true }).click();
    await panel.getByLabel('Preservar maestria Escudos', { exact: true }).check();
    await panel.getByLabel('Seed de regeneração').fill('29');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect(panel.getByText('Regeneração concluída em nova prévia local.', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const pinnedId = await panel.getByLabel('ID para reabrir').inputValue();
    expect(pinnedId).not.toBe(attributeBranchId);
    const pinnedResponse = await gm.request.get(`${path}/generation/quick-drafts/${pinnedId}`);
    expect(pinnedResponse.status()).toBe(200);
    const pinned = (await pinnedResponse.json()).preview as QuickPreview;
    const skill = attributePreview.candidates[0].skills.find(s => s.id === 'athletics')!;
    const shield = attributePreview.candidates[0].masteries?.find(m => m.id === 'shields');
    expect(pinned.seedOverrides).toEqual([{ slot: 0, skillsSeed: '29', masteriesSeed: '29', attributesSeed: '28', attributePins: [{ kind: 0, invested: strength.invested, origin: 1 }], skillPins: [{ id: 'athletics', points: skill.points, origin: 1 }], masteryPins: [{ id: 'shields', rank: shield?.rank ?? 0, origin: 1 }] }]);
    expect(pinned.candidates[0].skills.find(s => s.id === 'athletics')).toEqual(skill);
    expect(pinned.candidates[0].masteries?.find(m => m.id === 'shields')).toEqual(shield);
    expect(pinned.candidates[0].attributes).toEqual(attributePreview.candidates[0].attributes);
    expect(pinned.candidates.slice(1)).toEqual(first.candidates.slice(1));
    expect(pinned.candidates[0].skills.reduce((sum, s) => sum + s.points, 0)).toBe(pinned.budget.skills);
    expect(pinned.candidates[0].masteries!.reduce((sum, m) => sum + m.purchasedPoints, 0)).toBe(pinned.budget.masteries);
    expect(await view()).toEqual(renamedView);
    await panel.getByText('Alternativa assistida de desbloqueio', { exact: true }).click();
    await panel.getByLabel('Trava a testar').selectOption('mastery:shields');
    await panel.getByRole('button', { name: 'Avaliar alternativa sem aplicar' }).click();
    await expect(panel.getByText('Alternativa avaliada. A revisão original ainda não mudou.', { exact: true })).toBeVisible();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(pinnedId);
    await panel.getByRole('button', { name: 'Descartar alternativa' }).click();
    await expect(panel.getByRole('button', { name: 'Aceitar desbloqueio e alternativa' })).toHaveCount(0);
    await panel.getByRole('button', { name: 'Avaliar alternativa sem aplicar' }).click();
    await expect(panel.getByRole('button', { name: 'Aceitar desbloqueio e alternativa' })).toBeVisible();
    await panel.getByRole('button', { name: 'Aceitar desbloqueio e alternativa' }).click();
    await expect(panel.getByText('Alternativa assistida aceita em nova prévia local.', { exact: false })).toBeVisible();
    await expect(panel.getByLabel('ID para reabrir')).toHaveCount(0);
    const originalAfterAssisted = await gm.request.get(`${path}/generation/quick-drafts/${pinnedId}`);
    expect(originalAfterAssisted.status()).toBe(200);
    expect((await originalAfterAssisted.json()).preview).toEqual(pinned);
    expect(await view()).toEqual(renamedView);
    await panel.getByText('Transferência manual de pontos', { exact: true }).click();
    await panel.getByLabel('Candidato para edição manual').selectOption('0');
    const sourceSkill = pinned.candidates[0].skills.find(s => s.points > 0)!;
    const targetSkill = pinned.candidates[0].skills.find(s => s.id !== sourceSkill.id && s.points < 10)!;
    await panel.getByLabel('Retirar pontos de').selectOption(sourceSkill.id);
    await panel.getByLabel('Transferir pontos para').selectOption(targetSkill.id);
    await panel.getByRole('button', { name: 'Aplicar transferência em nova prévia' }).click();
    await expect(panel.getByText('Transferência manual aplicada em nova prévia local.', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const manualId = await panel.getByLabel('ID para reabrir').inputValue();
    expect(manualId).not.toBe(pinnedId);
    const manualResponse = await gm.request.get(`${path}/generation/quick-drafts/${manualId}`);
    expect(manualResponse.status()).toBe(200);
    const manual = (await manualResponse.json()).preview as QuickPreview;
    // Assisted preview used the same skill seed and pins as the preceding strict preview.
    expect(manual.candidates[0].skills.find(s => s.id === sourceSkill.id)?.points).toBe(sourceSkill.points - 1);
    expect(manual.candidates[0].skills.find(s => s.id === targetSkill.id)?.points).toBe(targetSkill.points + 1);
    expect(manual.candidates[0].skills.reduce((sum,s) => sum+s.points,0)).toBe(manual.budget.skills);
    expect(manual.candidates.slice(1)).toEqual(first.candidates.slice(1));
    // D09-191: a origem sobrevive ao rascunho salvo e aparece em cada valor.
    expect(manual.seedOverrides![0].skillPins!.filter(p => p.origin === 2).map(p => p.id).sort()).toEqual([sourceSkill.id, targetSkill.id].sort());
    const provenance = panel.getByRole('article', { name: 'Candidato 1', exact: true }); await provenance.getByText(/^Perícias \(/).click();
    await expect(provenance.getByRole('listitem').filter({ hasText: ': ' }).filter({ hasText: ' · manual' })).toHaveCount(2);
    await expect(provenance.getByRole('row', { name: /^FOR/ })).toContainText('preservada'); await expect(provenance.getByRole('row', { name: /^VEL/ })).toContainText('automática');
    await provenance.getByText('De onde vem cada valor', { exact: true }).click(); await expect(provenance.getByText('Rascunhos antigos não guardavam', { exact: false })).toBeVisible();
    expect(await view()).toEqual(renamedView);
    const templateDownload = page.waitForEvent('download');
    await panel.getByRole('button', { name: 'Exportar template da receita' }).click();
    const templateFile = await templateDownload;
    expect(templateFile.suggestedFilename()).toBe('dualidade-template-receita.json');
    const templatePath = await templateFile.path();
    expect(templatePath).not.toBeNull();
    const templateText = await readFile(templatePath!, 'utf8');
    const template = JSON.parse(templateText);
    expect(template).toMatchObject({ format: 'dualidade.quick-template.v1', recipeVersion: first.recipeVersion, level: first.level });
    expect(template).not.toHaveProperty('seedOverrides');
    expect(template).not.toHaveProperty('candidates');
    await panel.getByText('Templates portáteis de receita', { exact: true }).click();
    await panel.getByLabel('JSON do template').fill('{}');
    await expect(panel.getByRole('button', { name: 'Gerar nova prévia pelo template' })).toBeDisabled();
    await panel.getByLabel('JSON do template').fill(templateText);
    await panel.getByLabel('Seed do template').fill('30');
    await panel.getByLabel('Quantidade do template').fill('2');
    await panel.getByRole('button', { name: 'Gerar nova prévia pelo template' }).click();
    await expect(panel.getByText('2 candidatos parciais gerados. Seed 30.', { exact: true })).toBeVisible();
    await expect(panel.getByLabel('ID para reabrir')).toHaveCount(0);
    expect(await view()).toEqual(renamedView);
    const zeroRecipe = { ...recipe, expectedRevision: renamedView.revision, variability: 0, quantity: 2 };
    const zeroResponse = await post(gm.request, endpoint, zeroRecipe);
    expect(zeroResponse.status()).toBe(200);
    const zero = await zeroResponse.json() as QuickPreview;
    const sourceAttribute = zero.candidates[0].attributes.find(a => a.invested > 0)!;
    const targetAttribute = zero.candidates[0].attributes.find(a => a.kind !== sourceAttribute.kind)!;
    const pins = zero.candidates[0].attributes.map(a => ({ kind: a.kind,
      invested: a.invested + (a.kind === sourceAttribute.kind ? -1 : a.kind === targetAttribute.kind ? 1 : 0) }));
    const exactResponse = await post(gm.request, endpoint, { ...zeroRecipe, seedOverrides: [{ slot: 0, attributesSeed: zero.seed, attributePins: pins }] });
    expect(exactResponse.status()).toBe(200);
    const exact = await exactResponse.json() as QuickPreview;
    expect(exact.candidates[0].attributes.map(a => ({ kind: a.kind, invested: a.invested }))).toEqual(pins);
    expect(exact.candidates[0].masteries).toEqual(zero.candidates[0].masteries);
    expect(exact.candidates[1]).toEqual(zero.candidates[1]);
    await panel.getByText('Prioridades de perícias e maestrias', { exact: true }).click();
    await panel.getByLabel('Priorizar perícia Furtividade', { exact: true }).check();
    await panel.getByLabel('Priorizar maestria Artes Marciais', { exact: true }).check();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText('Perícias prioritárias: Furtividade', { exact: true })).toBeVisible();
    await expect(panel.getByText('Maestrias prioritárias: Artes Marciais', { exact: true })).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    const weightedId = await panel.getByLabel('ID para reabrir').inputValue();
    const weighted = await gm.request.get(`${path}/generation/quick-drafts/${weightedId}`);
    expect(weighted.status()).toBe(200);
    expect((await weighted.json()).preview).toMatchObject({ skillPriorities: ['stealth'], masteryPriorities: ['martial-arts'] });

    // D09-047 e D09-055: limites recolhidos por padrão, cumpridos por todos e guardados no rascunho.
    await expect(panel.getByLabel('Máximo de VEL', { exact: true })).toBeHidden();
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Mínimo de VEL', { exact: true }).fill('3');
    await panel.getByLabel('Máximo de VEL', { exact: true }).fill('2');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByRole('alert')).toContainText('Confira os limites');
    await panel.getByLabel('Mínimo de VEL', { exact: true }).fill('');
    await panel.getByLabel('Máximo de Furtividade', { exact: true }).fill('1');
    await panel.getByLabel('Excluir perícia Medicina', { exact: true }).check();
    await panel.getByLabel('Peso de Intuição', { exact: true }).fill('3');
    await panel.getByLabel('Peso de VON', { exact: true }).fill('4');
    const limitsPanel = panel.locator('.generation-limits').first().locator('..');
    await limitsPanel.screenshot({ path: '../../.tools/generation-limits.png' });
    // No celular: nada passa da largura, nenhum controle some e nenhum nome fica cortado.
    const desktop = page.viewportSize()!;
    for (const width of [761, 760, 390, 320]) {
      await page.setViewportSize({ width, height: 844 });
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      expect(await limitsPanel.locator('.generation-limits').evaluateAll(groups => groups.flatMap(group => [...group.querySelectorAll('span, input, label')]
        .filter(item => { const box = item.getBoundingClientRect(), outer = group.getBoundingClientRect();
          return box.width < 12 || box.left < outer.left - 1 || box.right > outer.right + 1 || item.scrollWidth > item.clientWidth + 1 && item.tagName === 'SPAN'; })
        .map(item => item.getAttribute('aria-label') ?? item.textContent)))).toEqual([]);
      await limitsPanel.screenshot({ path: `../../.tools/generation-limits-${width}.png` });
    }
    await page.setViewportSize(desktop);
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText('Limites pedidos: VEL até 2 · VON peso 4 · Intuição peso 3 · Medicina excluída · Furtividade até 1', { exact: true })).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    const limitedId = await panel.getByLabel('ID para reabrir').inputValue();
    const limited = (await (await gm.request.get(`${path}/generation/quick-drafts/${limitedId}`)).json()).preview;
    expect(limited.limits).toEqual({ role: 0, attributes: [{ kind: 1, maximum: 2 }, { kind: 5, weight: 4 }], skills: [{ id: 'insight', weight: 3 }, { id: 'medicine', excluded: true }, { id: 'stealth', maximum: 1 }] });
    for (const row of limited.candidates) {
      expect(row.attributes.find((item: { kind: number }) => item.kind === 1).base).toBeLessThanOrEqual(2);
      expect(row.skills.find((item: { id: string }) => item.id === 'medicine')?.points ?? 0).toBe(0);
      expect(row.skills.find((item: { id: string }) => item.id === 'stealth')?.points ?? 0).toBeLessThanOrEqual(1);
    }
    for (const name of ['FOR', 'VEL', 'CON', 'PRE', 'INT', 'VON']) await panel.getByLabel(`Máximo de ${name}`, { exact: true }).fill('1');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByRole('alert')).toContainText('Os limites pedidos não fecham com o orçamento');

    // D09-188: qual limite não coube, sem gerar e sem escolher culpado.
    await panel.getByRole('button', { name: 'Conferir limites sem gerar' }).click();
    const verdict = panel.getByRole('region', { name: 'Conferência dos limites' });
    await expect(verdict.getByRole('listitem')).toHaveText(['Atributos: não cabem. Retirar só um destes, qualquer um, resolve o grupo: máximo de FOR, máximo de VEL, máximo de CON, máximo de PRE, máximo de INT, máximo de VON.']);
    await verdict.screenshot({ path: '../../.tools/generation-limits-check.png' });
    await panel.getByLabel('Máximo de FOR', { exact: true }).fill('');
    await expect(verdict).toHaveCount(0);
    await panel.getByRole('button', { name: 'Conferir limites sem gerar' }).click();
    await expect(verdict.getByText('os limites cabem.')).toBeVisible();
    const checkUrl = `${path}/generation/quick-limits-check`;
    for (const context of [player, outsider]) expect((await post(context.request, checkUrl, { expectedRevision: renamedView.revision, seed: '1', quantity: 1, level: 1, potential: 1, energyStock: 10000, variability: .25, limits: { attributes: [{ kind: 0, minimum: 1 }] } })).status()).toBe(404);

    // Usar um template inicial mexe só no formulário: o que o mestre travou no candidato reaberto continua travado.
    // Fica por último porque o template troca as escolhas do formulário usadas acima.
    await panel.getByLabel('ID do rascunho salvo').fill(pinnedId);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const locks = panel.getByText(/^Travas aplicadas ao candidato 1: .*Escudos \(rank/); await expect(locks).toBeVisible();
    const lockText = await locks.textContent();
    await panel.getByText('Templates iniciais (15)', { exact: true }).click();
    await panel.getByRole('button', { name: 'Usar Duelista no formulário', exact: true }).click();
    await expect(panel.getByText('Formulário preenchido com o template inicial Duelista, versão 2.')).toBeVisible();
    await expect(locks).toHaveText(lockText!);

    expect(await view()).toEqual(renamedView);
  } finally {
    await Promise.all([gm.close(), player.close(), outsider.close()]);
  }
});


for (const { level, origin, relic } of [{ level: 1 }, { level: 2 }, { level: 3 }, { level: 3, relic: true }, { level: 3, origin: 'hybrid-demonic-acceptance-empty', relic: true }, { level: 4 }, { level: 2, origin: 'hybrid-demonic-unawareness' }, { level: 4, origin: 'hybrid-divine-unawareness' }, { level: 2, origin: 'hybrid-demonic-unawareness', relic: true }, { level: 4, origin: 'hybrid-divine-unawareness', relic: true }, { level: 2, origin: 'hybrid-divine-coexistence' }, { level: 2, origin: 'hybrid-demonic-acceptance-empty' }, { level: 2, origin: 'hybrid-divine-assimilation-empty' }, { level: 2, origin: 'pure-demon' }, { level: 2, origin: 'pure-goddess' }, { level: 5, origin: 'pure-goddess' }, { level: 6, origin: 'pure-demon' }, { level: 5, relic: true }, { level: 6, origin: 'hybrid-divine-unawareness', relic: true }]) {
  test(`gerador real: catálogo N${level} e confirmação canônica pela interface${origin ? ` (${origin})` : ''}${relic ? ' (Relíquia inicial)' : ''}`, async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA starter ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json() as { id: string }).id;
    const path = `/api/campaigns/${id}`;
    const view = async () => (await (await gm.request.get(path)).json()) as { revision: number; characters: { name: string; campaignVisible: boolean; sheet: { spent: { talents: number } } }[] };
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const before = await view();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(before.revision + 1);
    const assisted = level === 2 && !origin;
    if (level === 1 || assisted) {
      const imported = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { action: 0, reason: 'Fixture de equipamento', catalog: { items: [{ id: 'qa-pack', version: '1', name: 'Ferramenta QA', kind: 5,
          source: 'Fixture', verified: true, visibility: 0, weightKg: 1, maximumIntegrity: 20, rarity: 0, interaction: '', description: '' },
          { id: 'qa-sword', version: '1', name: 'Espada QA', kind: 0, source: 'Fixture', verified: true, visibility: 0, weightKg: 1,
            maximumIntegrity: 20, rarity: 0, interaction: '', description: '', weapon: { family: 'swords', dice: [{ count: 1, sides: 6 }],
              allowedAttributes: [0], reachMetres: 1, hands: 1, requirements: '', effects: '' } }] } } });
      expect(imported.status(), await imported.text()).toBe(200);
    }
    if (level === 1) {
      const imported = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { action: 0, reason: 'Fixture de aprendizado', catalog: { manifestations: [{ id: 'qa-initial-vox', version: '1', name: 'Vox inicial QA',
          publicDescription: 'Fixture', mechanics: 'Fixture', source: 'Fixture', category: 0, verified: true, manualOnly: true, visibility: 2, voxGrade: 0,
          origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'vox', eligible: true }, activation: { kind: 0, actionCost: 'main', recitation: 'Fixture' }, targeting: {}, duration: {}, effects: [] }] } } });
      expect(imported.status(), await imported.text()).toBe(200);
    }
    if (relic) {
      for (const assetChange of [
        { action: 1, soul: { id: 'qa-relic-soul', name: 'Alma QA' } },
        { action: 2, technique: { id: 'qa-relic-tech', name: 'Técnica QA', concept: 'Fixture', description: '', limitations: '' } },
        { action: 3, techniqueId: 'qa-relic-tech', soulId: 'qa-relic-soul' },
        { action: 4, relic: { id: 'qa-relic', name: 'Relíquia QA', originalSoulId: 'qa-relic-soul', personality: '', history: '', innerWorld: '', form: 'Original', integrity: 30, maximumIntegrity: 100 } },
      ]) {
        const added = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
          assetChange: { ...assetChange, reason: 'Fixture de Relíquia' } });
        expect(added.status(), await added.text()).toBe(200);
      }
    }
    // Explicit refresh avoids depending on SSE timing for this fixture.
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    if (origin) await panel.getByLabel('Origem e estágio').selectOption(origin);
    const highRelic = !!relic && level > 4;
    await panel.getByLabel('Nível', { exact: true }).fill(String(level));
    if (highRelic) {
      await panel.getByLabel('Quantidade', { exact: true }).fill('1');
      await panel.getByLabel('Seed decimal', { exact: true }).fill('42');
      await panel.getByRole('combobox', { name: 'Relíquia existente do candidato 1', exact: true }).selectOption('qa-relic');
      await panel.getByLabel('Forma personalizada do candidato 1').fill('Forma QA');
      await panel.getByLabel('Fonte do consentimento do candidato 1').fill('Consentimento narrativo QA');
      await panel.getByLabel('Atesto o consentimento da Relíquia do candidato 1').check();
    }
    if (level === 4) {
      await panel.getByText('Genética probabilística (opcional)', { exact: true }).click();
      await panel.getByLabel('Potenciais e pesos (potencial;peso por linha)').fill('2;1\n0,5;1');
      await panel.getByLabel('Estoque mínimo do sorteio').fill('500');
      await panel.getByLabel('Estoque máximo do sorteio').fill('1500'); await panel.getByLabel('Valor mais comum do sorteio').fill('');
    }
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true })).toBeVisible();
    if (level === 4) await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true }).getByText(/Potencial .*Estoque verdadeiro.*Orçamento de atributos/)).toBeVisible();
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByText('Identidade descritiva manual', { exact: true }).first().click();
    await panel.getByLabel('Nome provisório do candidato 1').fill('NPC starter QA');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    const wounded = level === 3 && !origin && !relic;
    if (wounded) {
      // D09-116 e D09-117: déficit só com número e fonte do mestre; reabrir devolve o que foi escrito.
      const card = panel.getByRole('article', { name: 'Candidato 1', exact: true });
      await card.getByText('Estado inicial (opcional)', { exact: true }).click();
      await card.getByLabel('Déficit de HP do candidato 1', { exact: true }).fill('2,5');
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByRole('alert')).toContainText('Candidato 1: confira o estado inicial');
      await card.getByLabel('Fonte do déficit de HP do candidato 1', { exact: true }).fill('Emboscada QA');
      await card.getByLabel('Déficit de Energy do candidato 1', { exact: true }).fill('10');
      await card.getByLabel('Fonte do déficit de Energy do candidato 1', { exact: true }).fill('Marcha QA');
      await card.getByText('Estado inicial (opcional)', { exact: true }).locator('..').screenshot({ path: '../../.tools/generation-initial-state.png' });
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByText(/Rascunho salvo · revisão 2/)).toBeVisible();
      const draftId = await panel.getByLabel('ID para reabrir').inputValue();
      expect((await (await gm.request.get(`${path}/generation/quick-drafts/${draftId}`)).json()).review[0].initialState)
        .toEqual({ hp: { amount: 2.5, source: 'Emboscada QA' }, energy: { amount: 10, source: 'Marcha QA' } });
      await panel.getByLabel('ID do rascunho salvo').fill(draftId);
      await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`/generation/quick-drafts/${draftId}`) && response.request().method() === 'GET'),
        panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click(),
      ]);
      await expect(card.getByLabel('Déficit de HP do candidato 1', { exact: true })).toHaveValue('2,5');
      await expect(card.getByLabel('Fonte do déficit de Energy do candidato 1', { exact: true })).toHaveValue('Marcha QA');
    }
    if (origin || highRelic) {
      const draftId = await panel.getByLabel('ID para reabrir').inputValue();
      const saved = await gm.request.get(`${path}/generation/quick-drafts/${draftId}`);
      expect(saved.status()).toBe(200);
      const savedPreview = (await saved.json()).preview;
      expect(savedPreview.originPreset).toBe(origin);
      if (highRelic) {
        expect(savedPreview.relicPlans).toEqual([expect.objectContaining({ choice: { slot: 0, relicId: 'qa-relic', personalizedForm: 'Forma QA', consent: true, source: 'Consentimento narrativo QA' }, cap: 6 })]);
        expect((await (await gm.request.get(path)).json()).assets.relics[0].bondId).toBeNull();
        await panel.getByLabel('ID do rascunho salvo').fill(draftId);
        await Promise.all([
          page.waitForResponse(response => response.url().endsWith(`/generation/quick-drafts/${draftId}`) && response.request().method() === 'GET'),
          panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click(),
        ]);
        await expect(panel.getByText('Relíquia planejada: Relíquia QA · Sobrenatural · Cap 6')).toBeVisible();
        await expect(panel.getByRole('button', { name: 'Exportar template da receita' })).toBeDisabled();
        await expect(panel.getByRole('button', { name: 'Duplicar como novo rascunho' })).toBeDisabled();
      }
    }
    if (level === 1 || assisted) {
      await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
      if (assisted) await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).check();
      // A nested select contributes option text to the implicit label locator;
      // the accessible combobox name is stable and identifies the intended control.
      const model = panel.getByRole('combobox', { name: 'Modelo inicial', exact: true });
      const value = JSON.stringify(['qa-pack', '1']);
      await expect(model).toBeVisible();
      await model.selectOption({ value }, { timeout: 5000 });
      await expect(model).toHaveValue(value);
      const add = panel.getByRole('button', { name: 'Adicionar equipamento inicial' });
      await expect(add).toBeEnabled();
      await add.click();
      await expect(panel.getByRole('button', { name: 'Remover equipamento 1', exact: true })).toBeVisible();
      if (assisted) {
        await model.selectOption({ value: JSON.stringify(['qa-sword', '1']) });
        await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
        await add.click();
        await expect(panel.getByRole('button', { name: 'Remover equipamento 2', exact: true })).toBeVisible();
      }
    }
    if (level === 1) {
      await panel.getByText('Conhecimento inicial de Vox (opcional)', { exact: true }).click();
      await panel.getByRole('checkbox', { name: 'Propor Vox individuais', exact: true }).check();
      await panel.getByRole('combobox', { name: 'Máximo de novos Vox por NPC', exact: true }).selectOption('1');
      await panel.getByRole('combobox', { name: 'Política de seleção de Vox', exact: true }).selectOption('only-payable');
      const vox = panel.getByRole('combobox', { name: 'Vox inicial', exact: true });
      await vox.selectOption({ value: JSON.stringify(['qa-initial-vox', '1']) });
      await panel.getByRole('button', { name: 'Adicionar conhecimento inicial', exact: true }).click();
      await expect(panel.getByRole('button', { name: 'Remover Vox qa-initial-vox', exact: true })).toBeVisible();
    }
    if (origin?.endsWith('-unawareness')) await expect(panel.getByText('Conhecimento inicial de Vox (opcional)', { exact: true })).toHaveCount(0);
    const acceptance = origin?.endsWith('-acceptance-empty') || origin?.endsWith('-assimilation-empty');
    if (acceptance) {
      await panel.getByText('Capacidades de Aceitação (opcional)', { exact: true }).click();
      await panel.getByLabel('Nome da capacidade').fill('Capacidade QA');
      await panel.getByLabel('Fonte da capacidade').fill('Fixture narrativa');
      await panel.getByLabel('Custo fixo de referência').fill('500');
      await panel.getByRole('button', { name: 'Adicionar capacidade narrativa' }).click();
      await expect(panel.getByRole('button', { name: 'Remover capacidade 1' })).toBeVisible();
    }
    const pure = origin === 'pure-demon' || origin === 'pure-goddess';
    if (pure) {
      const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${level}` });
      await expect(prepare).toBeDisabled();
      await panel.getByLabel('Nome da Inata', { exact: true }).fill('Inata narrativa QA');
      await panel.getByLabel('Conceito da Inata', { exact: true }).fill('Conceito privado QA');
      await expect(prepare).toBeEnabled();
      if (origin === 'pure-demon') await expect(panel.getByText('Conhecimento inicial de Vox (opcional)', { exact: true })).toHaveCount(0);
    }
    if (highRelic) {
      const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${level}` });
      await expect(prepare).toBeDisabled();
      await panel.getByLabel('Reafirmo o plano de Relíquia do candidato 1').check();
      await expect(prepare).toBeEnabled();
    } else if (relic) {
      await panel.getByText('Vínculo inicial de Relíquia (opcional)', { exact: true }).click();
      await panel.getByRole('combobox', { name: 'Relíquia existente' }).selectOption('qa-relic');
      const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${level}` });
      await expect(prepare).toBeDisabled();
      await panel.getByLabel('Forma personalizada').fill('Forma QA');
      await panel.getByLabel('Fonte do consentimento').fill('Consentimento narrativo QA');
      await panel.getByLabel('Atesto o consentimento da Relíquia para este portador').check();
      await expect(prepare).toBeEnabled();
    }
    const [prepared] = await Promise.all([
      page.waitForResponse(response => response.url().includes(`${path}/generation/quick-drafts/`)
        && response.url().endsWith('/starter-preview') && response.request().method() === 'POST', { timeout: 10000 }),
      panel.getByRole('button', { name: `Preparar fichas integrais N${level}` }).click(),
    ]);
    expect(prepared.status(), await prepared.text()).toBe(200);
    const full = panel.getByRole('article', { name: 'Ficha integral 1', exact: true });
    await expect(full.getByRole('listitem')).toHaveCount(4 * level + (level === 1 ? 1 : 0));
    if (wounded) {
      await expect(full.getByText('Déficit inicial de HP: 2,5 abaixo do máximo · Fonte: Emboscada QA', { exact: true })).toBeVisible();
      await expect(full.getByText('Déficit inicial de Energy: 10 abaixo da reserva · Fonte: Marcha QA', { exact: true })).toBeVisible();
      await full.screenshot({ path: '../../.tools/generation-initial-full.png' });
    }
    if (relic) {
      expect((await prepared.json()).candidates[0].initialRelic).toMatchObject({ name: 'Relíquia QA', cap: 6, choice: { relicId: 'qa-relic', consent: true } });
      await expect(full.getByText('Relíquia QA · Sobrenatural · Cap 6')).toBeVisible();
      const unchanged = await (await gm.request.get(path)).json();
      expect(unchanged.assets.relics[0].bondId).toBeNull();
    }
    if (pure) {
      expect((await prepared.json()).candidates[0].initialInnate).toMatchObject({ slot: 0, name: 'Inata narrativa QA', concept: 'Conceito privado QA' });
      await expect(full.getByText('Inata narrativa privada', { exact: true })).toBeVisible();
    }
    if (acceptance) {
      expect((await prepared.json()).candidates[0].initialAcceptanceCapacities).toEqual([
        { name: 'Capacidade QA', source: 'Fixture narrativa', fixedReferenceCost: 500, variableReference: false }
      ]);
      await expect(full.getByText(/Capacidade QA · Custo de referência 500/)).toBeVisible();
    }
    if (level === 1) {
      expect((await prepared.json()).candidates[0].equipment).toMatchObject({ weightKg: 1, handsUsed: 0,
        items: [{ modelId: 'qa-pack', version: '1', quantity: 1, integrity: 20 }] });
      await expect(full.getByText(/Ferramenta QA/)).toBeVisible();
      expect((await prepared.json()).candidates[0].vox).toMatchObject({ learningSlots: 5,
        learned: [{ pin: { id: 'qa-initial-vox', version: '1' }, grade: 0, payment: { status: 'payable', cost: 0 } }],
        assisted: { maximumNew: 1, eligible: 1, intelligenceExcluded: [], policy: 'only-payable', initiallyPayable: 1, paymentBlocked: 0, paymentUnknown: 0 } });
      await expect(full.getByText(/Vox inicial QA/)).toBeVisible();
      await expect(full.getByText(/Pagamento inicial comprovado · Custo 0/)).toBeVisible();
    }
    if (assisted) {
      const plan = (await prepared.json()).candidates[0].equipment;
      expect(plan.items).toEqual(expect.arrayContaining([expect.objectContaining({ modelId: 'qa-pack' })]));
      expect(plan.weightKg).toBeLessThanOrEqual(plan.comfortableKg);
      expect(plan.handsUsed).toBeLessThanOrEqual(1);
    }
    if (level === 4) {
      const actual = (await prepared.json()).candidates[0];
      expect([.5, 2]).toContain(actual.genetics.potential);
      expect(actual.genetics.energyStock).toBeGreaterThanOrEqual(500);
      expect(actual.genetics.energyStock).toBeLessThanOrEqual(1500);
      expect(actual.spent.attributes).toBe(actual.genetics.attributeBudget);
      await expect(full.getByText(/Potencial .*Estoque verdadeiro.*Orçamento de atributos/)).toBeVisible();
      expect(actual.talents).toHaveLength(16);
    }
    if (level === 6 && pure) {
      await expect(full.getByText(/Reflexo Defensivo/)).toBeVisible();
      await expect(full.getByText(/Corredor/)).toBeVisible();
      await expect(full.getByText(/Recuperação Psicológica/)).toBeVisible();
      await expect(full.getByText(/Decifrador/)).toBeVisible();
    }
    expect((await view()).characters).toHaveLength(0);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(1);
    expect((await view()).characters[0]).toMatchObject({ name: 'NPC starter QA', campaignVisible: false, sheet: { spent: { talents: 4 * level } } });
    if (wounded) {
      const ready = (await prepared.json()).candidates[0];
      const { sheet } = (await view()).characters[0] as unknown as { sheet: { currentHp: number; currentEnergy: number } };
      expect([sheet.currentHp, sheet.currentEnergy]).toEqual([ready.hp, ready.energy]);
    }
    if (relic) {
      const after = await (await gm.request.get(path)).json();
      expect(after.assets.relics[0]).toMatchObject({ id: 'qa-relic', bearerId: after.characters[0].id, consent: true, release: false });
      expect(after.assets.private.ownership).toEqual([{ techniqueId: 'qa-relic-tech', soulId: 'qa-relic-soul' }]);
      expect(after.assets.definitions).toHaveLength(0);
      expect(after.assets.instances).toHaveLength(0);
    }
    if (pure) {
      const after = await (await gm.request.get(path)).json();
      expect(after.assets.techniques).toHaveLength(1);
      expect(after.assets.techniques[0]).toMatchObject({ name: 'Inata narrativa QA', concept: 'Conceito privado QA' });
      expect(after.assets.definitions).toHaveLength(0);
    }
    if (level === 1) {
      expect((await view()).characters[0].sheet).toMatchObject({ vox: { slots: 5, learned: [{ id: 'qa-initial-vox', version: '1' }] } });
    }
    if (level === 1 || assisted) {
      const after = await (await gm.request.get(path)).json();
      const plan = (await prepared.json()).candidates[0].equipment;
      expect(after.assets.items).toHaveLength(plan.items.length);
      expect(after.assets.items.map((item: { modelId: string }) => item.modelId).sort()).toEqual(plan.items.map((item: { modelId: string }) => item.modelId).sort());
      expect(after.assets.items.find((item: { modelId: string }) => item.modelId === 'qa-pack')).toMatchObject({ modelId: 'qa-pack', modelVersion: '1', ownerCharacterId: after.characters[0].id,
        position: 'mochila', exactIntegrity: 20, quantity: 1 });
    }
  } finally { await gm.close(); }
});
}

// D09-192: versões de um só candidato lado a lado. Comparar não muda nada; escolher é sempre um clique do mestre.
test('gerador real: alternativas do mesmo candidato são comparadas sem ranking e só mudam ao escolher', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA alternativas ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const before = await (await gm.request.get(path)).json();
    const page = await gm.newPage();
    const answers: QuickPreview[] = [];
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(/^3 candidatos parciais gerados/)).toBeVisible();
    await expect.poll(() => answers.length).toBe(1);
    const [first] = answers.splice(0);
    await panel.getByText('Identidade descritiva manual', { exact: true }).first().click();
    await panel.getByLabel('Nome provisório do candidato 1').fill('NPC privado');
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByText('Travas individuais de perícias', { exact: true }).click();
    await panel.getByLabel('Preservar perícia Atletismo', { exact: true }).check();
    const kept = first.candidates[0].skills.find(s => s.id === 'athletics')!;

    // D09-155: os primeiros de uma métrica viram a seleção; ninguém é aprovado nem sai da lista.
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    const byHp = first.candidates.map(row => ({ slot: row.slot, hp: row.provisionalResources.hpMaximum })).sort((a, b) => a.hp - b.hp || a.slot - b.slot);
    await panel.getByRole('combobox', { name: 'Ordem', exact: true }).selectOption('lowest');
    await panel.getByLabel('Quantos selecionar').fill('0');
    await expect(panel.getByRole('button', { name: 'Selecionar por métrica' })).toBeDisabled();
    await panel.getByLabel('Quantos selecionar').fill('2');
    await panel.getByRole('button', { name: 'Selecionar por métrica' }).click();
    await expect(panel.getByText(`Seleção trocada por menor HP máximo preliminar: candidatos ${byHp[0].slot + 1}, ${byHp[1].slot + 1}.`, { exact: false })).toContainText('Nada foi aprovado ou descartado.');
    for (const { slot } of byHp) await expect(panel.getByLabel(`Selecionar candidato ${slot + 1} para revisão`)).toBeChecked({ checked: slot !== byHp[2].slot });
    await panel.getByLabel('Quantos selecionar').fill('5');
    await panel.getByRole('button', { name: 'Selecionar por métrica' }).click();
    await expect(panel.getByText('Pedidos 5, selecionados 3: não há mais ativos com essa medida.', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Limpar toda a seleção' }).click();

    // Nenhum candidato está selecionado: a comparação só depende do escolhido aqui.
    await panel.getByText('Comparar alternativas do mesmo candidato', { exact: true }).click();
    await expect(panel.getByRole('button', { name: 'Comparar sem aplicar' })).toBeDisabled();
    await panel.getByLabel('Candidato a comparar').selectOption('0');
    await panel.getByLabel('Quantas alternativas').selectOption('3');
    await panel.getByLabel('Seed de regeneração').fill('41');
    await panel.getByRole('button', { name: 'Comparar sem aplicar' }).click();
    const comparison = panel.getByRole('region', { name: 'Alternativas do mesmo candidato', exact: true });
    await expect(comparison.getByRole('status')).toHaveText('3 alternativas do candidato 1. A versão atual ainda não mudou.');
    await expect.poll(() => answers.length).toBe(3);
    expect(answers.map(answer => answer.seedOverrides![0].skillsSeed)).toEqual(['41', '42', '43']);
    for (const answer of answers) {
      expect(answer.candidates[0].genetics).toEqual(first.candidates[0].genetics);
      expect(answer.candidates[0].attributes).toEqual(first.candidates[0].attributes);
      expect(answer.candidates[0].skills.find(s => s.id === 'athletics')).toEqual(kept);
      expect(answer.candidates.slice(1)).toEqual(first.candidates.slice(1));
    }
    await expect(comparison.getByRole('columnheader')).toHaveText(['Propriedade', 'Atual', 'Alternativa 1 (seed 41)', 'Alternativa 2 (seed 42)', 'Alternativa 3 (seed 43)']);
    await expect(comparison.getByRole('rowheader', { name: 'Perícia Atletismo', exact: true })).toHaveCount(0);
    await comparison.getByLabel('Mostrar também o que não muda').check();
    await expect(comparison.getByRole('row', { name: /^Perícia Atletismo/ }).getByRole('cell')).toHaveText(Array(4).fill(String(kept.points)));
    await comparison.getByLabel('Mostrar também o que não muda').uncheck();
    await expect(comparison.getByRole('cell', { name: 'desconhecido' })).toHaveCount(0);
    await comparison.screenshot({ path: '../../.tools/generation-alternatives.png' });
    const desktop = page.viewportSize()!;
    for (const width of [390, 320]) {
      await page.setViewportSize({ width, height: 844 });
      await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
      await comparison.screenshot({ path: `../../.tools/generation-alternatives-${width}.png` });
    }
    await page.setViewportSize(desktop);

    // Mudar o que se compara derruba a proposta; manter a atual não cria revisão para desfazer.
    const undo = panel.getByRole('button', { name: 'Desfazer alteração local' });
    await panel.getByLabel('Seed de regeneração').fill('42');
    await expect(comparison).toHaveCount(0);
    await panel.getByLabel('Seed de regeneração').fill('41');
    await comparison.getByRole('button', { name: 'Manter a versão atual' }).click();
    await expect(comparison).toHaveCount(0);
    answers.length = 0;
    await panel.getByRole('button', { name: 'Comparar sem aplicar' }).click();
    await comparison.getByRole('button', { name: 'Ficar com a alternativa 2' }).click();
    await expect(panel.getByText('Alternativa 2 aplicada ao candidato 1 em nova prévia local.', { exact: false })).toBeVisible();
    await expect(panel.getByLabel('Nome provisório do candidato 1')).toHaveValue('NPC privado');
    await expect(undo).toBeEnabled();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const saved = await (await gm.request.get(`${path}/generation/quick-drafts/${await panel.getByLabel('ID para reabrir').inputValue()}`)).json();
    await expect.poll(() => answers.length).toBe(3);
    expect(saved.preview).toEqual(answers[1]);
    expect(saved.review[0].name).toBe('NPC privado');
    expect(await (await gm.request.get(path)).json()).toEqual(before);
  } finally { await gm.close(); }
});

// D09-188: a transferência recusada mostra o limite e o valor fixado, sem mudar nenhum dos dois.
test('gerador real: probabilidade pedida, efetiva e observada aparece ao mestre sem gravar nada', async ({ browser }) => {
  const gm = await browser.newContext();
  const player = await browser.newContext();
  const outsider = await browser.newContext();
  try {
    await login(gm.request);
    const actor = await login(player.request, 'a@dualidade.test');
    await login(outsider.request, 'b@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA probabilidades ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const view = async () => await (await gm.request.get(path)).json() as { revision: number };
    const invite = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 9, email: actor.email });
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: (await invite.json() as { inviteCode: string }).inviteCode })).status()).toBe(200);
    const before = await view();
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('1');
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Peso de Intuição', { exact: true }).fill('3');
    await panel.getByLabel('Peso de Furtividade', { exact: true }).fill('4');
    await panel.getByLabel('Excluir perícia Medicina', { exact: true }).check();

    // D09-188, D09-193 e QA-01: pedida, efetiva e observada, sem gerar nem gravar.
    await panel.getByText('Genética probabilística (opcional)', { exact: true }).click();
    await panel.getByLabel('Potenciais e pesos (potencial;peso por linha)').fill('0,5;7\n1;2\n2;1');
    const level = 1;
    const oddsUrl = `${path}/generation/quick-odds`;
    const ask = (minimum: number) => ({ expectedRevision: before.revision, seed: '1', quantity: 1, level, potential: 1, energyStock: 10000, variability: .25,
      genetics: { potentialChoices: [{ potential: .5, weight: 7 }, { potential: 1, weight: 2 }, { potential: 2, weight: 1 }] }, limits: { attributes: [{ kind: 0, minimum }] } });
    expect((await post(player.request, oddsUrl, ask(1))).status()).toBe(404);
    expect((await post(outsider.request, oddsUrl, ask(1))).status()).toBe(404);
    let floor = 0;
    for (let low = 1, high = 100000; low <= high;) {
      const middle = Math.floor((low + high) / 2);
      const { potentials } = await (await post(gm.request, oddsUrl, ask(middle))).json() as { potentials: { status: number }[] };
      if (potentials[0].status === 1 && potentials[1].status === 0) { floor = middle; break; }
      if (potentials[0].status === 0) low = middle + 1; else high = middle - 1;
    }
    expect(floor).toBeGreaterThan(0);
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill(String(floor));
    await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click();
    const forecast = panel.getByRole('region', { name: 'Probabilidades antes de gerar' });
    await expect(forecast.getByRole('row', { name: '0,5 7 · 70% excluído pelos limites', exact: true })).toBeVisible();
    await expect(forecast.getByRole('row', { name: '1 2 · 20% 2 · 66,67%', exact: true })).toBeVisible();
    await expect(forecast.getByText(/a geração inteira é recusada/)).toBeVisible();
    await forecast.screenshot({ path: '../../.tools/generation-odds-before.png' });
    // O estoque sorteado aparece em separado, com a contagem exata da faixa.
    await panel.getByLabel('Estoque mínimo do sorteio').fill('500');
    await panel.getByLabel('Estoque máximo do sorteio').fill('1500'); await panel.getByLabel('Valor mais comum do sorteio').fill('');
    await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click();
    const stock = forecast.getByRole('region', { name: 'Probabilidades do estoque' });
    await expect(stock.getByRole('row', { name: '500 a 750 251 · 25,07% 25,07%', exact: true })).toBeVisible();
    await expect(stock.getByRole('row', { name: '1.251 a 1.500 250 · 24,98% 24,98%', exact: true })).toBeVisible();
    await expect(forecast.getByText(/nenhum limite desta receita o restringe/)).toBeVisible();
    await expect(forecast.getByRole('row', { name: '0,5 7 · 70% excluído pelos limites', exact: true })).toBeVisible();
    await forecast.screenshot({ path: '../../.tools/generation-odds-stock-before.png' });
    // Perícias: o peso aparece separado da chance final, e o que não tem conta exata é dito.
    const skills = forecast.getByRole('region', { name: 'Probabilidades das perícias' });
    await expect(skills.locator('tbody tr')).toHaveCount(16);
    await expect(skills.getByRole('row', { name: 'Atletismo 1 · 5% 60,28% menos de 0,01% (10) 0,9', exact: true })).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Intuição 3 · 15% 94,64% menos de 0,01% (10) 2,7', exact: true })).toBeVisible();
    await expect(forecast.getByText(/O peso não é a chance final/)).toBeVisible();
    await expect(forecast.getByText(/Não há chance calculada para os atributos/)).toBeVisible();
    // O que não tem fórmula é estimado por amostra, com margem, sem gerar o lote.
    const estimate = forecast.getByRole('region', { name: 'Estimativa por amostra' }); await estimate.getByRole('button', { name: 'Estimar por amostra' }).click();
    await expect(estimate.getByRole('status')).toContainText(/na amostra|couberam na receita/, { timeout: 20_000 }); await expect(estimate.getByRole('region', { name: 'Maestrias na amostra' }).getByRole('row')).toHaveCount(11);
    await expect(estimate.getByRole('region', { name: 'Atributos na amostra' }).getByRole('row')).toHaveCount(7);
    await expect(forecast.getByText(/não use como estimativa da chance/)).toHaveCount(0);
    await forecast.screenshot({ path: '../../.tools/generation-odds-skills-before.png' });
    // Mudar a receita apaga a conta antiga.
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('');
    await expect(forecast).toHaveCount(0);
    await panel.getByLabel('Quantidade', { exact: true }).fill('20');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const population = panel.getByRole('region', { name: 'Probabilidades da população' });
    await population.getByRole('button', { name: 'Comparar probabilidades' }).click();
    await expect(population.getByRole('columnheader', { name: 'Observada (de 20 sorteados)' })).toHaveCount(2);
    for (const name of ['Probabilidades do Potencial', 'Probabilidades do estoque']) {
      const observed = await population.getByRole('region', { name }).locator('tbody tr td:last-child').allTextContents();
      expect(observed.reduce((sum, text) => sum + Number(text.split(' ')[0]), 0)).toBe(20);
    }
    await expect(population.getByRole('columnheader', { name: 'Observada com 1 ou mais (de 20)' })).toBeVisible();
    await expect(population.getByRole('note').getByText(/não use como estimativa da chance/)).toBeVisible();
    await expect(population.getByRole('region', { name: 'Probabilidades das perícias' }).locator('tbody tr td:last-child').filter({ hasText: 'sem dado' })).toHaveCount(0);
    await population.screenshot({ path: '../../.tools/generation-odds-population.png' });
    expect(await view()).toEqual(before);
  } finally {
    await Promise.all([gm.close(), player.close(), outsider.close()]);
  }
});

test('gerador real: mínimos no orçamento inteiro não têm sorteio, e regenerado não é amostra neutra', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA perícias ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json() as { id: string }).id;
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('1');
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    // N1 tem 18 pontos. Genética fixa: a conta das perícias aparece mesmo assim.
    await panel.getByLabel('Mínimo de Atletismo', { exact: true }).fill('10');
    await panel.getByLabel('Mínimo de Furtividade', { exact: true }).fill('7');
    const ask = panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' });
    const forecast = panel.getByRole('region', { name: 'Probabilidades antes de gerar' });
    const skills = forecast.getByRole('region', { name: 'Probabilidades das perícias' });
    await ask.click();
    await expect(forecast.getByText(/^1 ponto é sorteado por ficha/)).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Atletismo 1 · já no máximo 100% 100% (10) 10', exact: true })).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Furtividade 1 · 6,67% 100% 0% (10) 7,07', exact: true })).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Intuição 1 · 6,67% 6,67% 0% (10) 0,07', exact: true })).toBeVisible();
    await panel.getByLabel('Mínimo de Furtividade', { exact: true }).fill('8');
    await ask.click();
    await expect(forecast.getByText(/Nenhum ponto de perícia é sorteado/)).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Atletismo 1 · sem sorteio 100% 100% (10) 10', exact: true })).toBeVisible();
    await expect(skills.getByRole('row', { name: 'Intuição 1 · sem sorteio 0% 0% (10) 0', exact: true })).toBeVisible();
    await forecast.screenshot({ path: '../../.tools/generation-odds-skills-spent.png' });

    await panel.getByLabel('Mínimo de Furtividade', { exact: true }).fill('');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(/^3 candidatos parciais gerados/)).toBeVisible();
    const population = panel.getByRole('region', { name: 'Probabilidades da população' });
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByLabel('Seed de regeneração').fill('27');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect(panel.getByText('Regeneração concluída em nova prévia local.', { exact: false })).toBeVisible();
    await population.getByRole('button', { name: 'Comparar probabilidades' }).click();
    await expect(population.getByRole('note')).toContainText('Aqui, 1 de 3 candidatos passaram por isso.');
    await population.screenshot({ path: '../../.tools/generation-odds-chosen.png' });
  } finally {
    await gm.close();
  }
});

test('gerador real: transferência que esbarra num limite é explicada sem alterar valor, trava ou limite', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA conflito ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const before = await (await gm.request.get(path)).json();
    const page = await gm.newPage();
    const answers: QuickPreview[] = [];
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4');
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Máximo de Furtividade', { exact: true }).fill('1');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(/^3 candidatos parciais gerados/)).toBeVisible();
    // A tela pode atualizar antes de o ouvinte terminar de ler a mesma resposta.
    await expect.poll(() => answers.length).toBe(1);
    const skills = answers[0].candidates[0].skills;
    const stealth = skills.find(s => s.id === 'stealth')!.points;
    const source = skills.filter(s => s.id !== 'stealth').sort((a, b) => b.points - a.points)[0];
    await panel.getByText('Transferência manual de pontos', { exact: true }).click();
    await panel.getByLabel('Candidato para edição manual').selectOption('0');
    await panel.getByLabel('Retirar pontos de').selectOption(source.id);
    await panel.getByLabel('Transferir pontos para').selectOption('stealth');
    await panel.getByLabel('Pontos a transferir').fill(String(2 - stealth));
    const apply = panel.getByRole('button', { name: 'Aplicar transferência em nova prévia' });
    await apply.click();
    await expect(panel.getByRole('alert')).toContainText('contradizem um valor fixado');
    const conflict = panel.getByRole('region', { name: 'Conflito da transferência com os limites' });
    await expect(conflict.getByRole('listitem')).toHaveText(['Furtividade: máximo 1, e o valor fixado é 2.']);
    await conflict.screenshot({ path: '../../.tools/generation-transfer-conflict.png' });
    // Nada mudou: mesma prévia, nada para desfazer. Trocar o pedido apaga a explicação.
    expect(answers).toHaveLength(1);
    await expect(panel.getByRole('button', { name: 'Desfazer alteração local' })).toBeDisabled();
    await expect(panel.getByText('Limites pedidos: Furtividade até 1', { exact: true })).toBeVisible();
    const other = skills.find(s => s.id !== 'stealth' && s.id !== source.id && s.points < 10)!;
    await panel.getByLabel('Transferir pontos para').selectOption(other.id);
    await expect(conflict).toHaveCount(0);
    await panel.getByLabel('Pontos a transferir').fill('1');
    await apply.click();
    await expect(panel.getByText('Transferência manual aplicada em nova prévia local.', { exact: false })).toBeVisible();
    await expect(conflict).toHaveCount(0);
    expect(await (await gm.request.get(path)).json()).toEqual(before);
  } finally { await gm.close(); }
});

test('gerador real: atributo extraordinário é do mestre, sobrevive ao rascunho e chega só àquele NPC', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA natural ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const page = await gm.newPage();
    const answers: QuickPreview[] = [];
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await (await gm.request.get(path)).json()).revision).toBeGreaterThan(0);
    // A própria tela pede para recarregar depois da instalação.
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(/^3 candidatos parciais gerados/)).toBeVisible();
    const card = panel.getByRole('article', { name: 'Candidato 2', exact: true });
    await card.getByText('Atributo natural extraordinário (opcional)', { exact: true }).click();
    const kind = card.getByLabel('Atributo extraordinário do candidato 2'), value = card.getByLabel('Valor natural do candidato 2');
    const cost = card.getByLabel('Custo no orçamento do candidato 2'), source = card.getByLabel('Fonte da concessão ao candidato 2');
    const apply = card.getByRole('button', { name: 'Atribuir ao candidato 2' });
    // Nada vem preenchido e nada falta sem aviso: sem custo escrito, não envia.
    for (const field of [kind, value, cost, source]) await expect(field).toHaveValue('');
    await kind.selectOption({ label: 'VON' }); await value.fill('777'); await source.fill('Decisão de QA');
    await expect(apply).toBeDisabled();
    // Custo que não cabe é recusado pelo servidor e a prévia fica como estava.
    await cost.fill('1000');
    await apply.click();
    await expect(panel.getByRole('alert')).toContainText('não cabe no orçamento');
    await expect.poll(() => answers.length).toBe(1);
    await cost.fill('0');
    await apply.click();
    await expect(panel.getByText('Atributos extraordinários do candidato 2 atualizados', { exact: false })).toBeVisible();
    await expect(card.getByRole('cell', { name: '777 (extraordinário)' })).toBeVisible();
    await expect(card.getByText('VON natural 777 · Custo 0 · Fonte: Decisão de QA', { exact: false })).toBeVisible();
    await expect(panel.getByText('(extraordinário)', { exact: false })).toHaveCount(1);
    await expect.poll(() => answers.length).toBe(2);
    expect(answers[1].candidates[0]).toEqual(answers[0].candidates[0]);
    expect(answers[1].candidates[2]).toEqual(answers[0].candidates[2]);
    await card.screenshot({ path: '../../.tools/generation-natural-grant.png' });
    // Desfazer e refazer tratam a concessão como qualquer edição local.
    await panel.getByRole('button', { name: 'Desfazer alteração local' }).click();
    await expect(panel.getByText('(extraordinário)', { exact: false })).toHaveCount(0);
    await panel.getByRole('button', { name: 'Refazer alteração local' }).click();
    // Relíquia inicial do mesmo NPC é oferecida: uma concessão não impede a outra.
    await card.getByLabel('Selecionar candidato 2 para revisão').check();
    await panel.getByText('Vínculo inicial de Relíquia (opcional)', { exact: true }).click();
    await expect(panel.getByRole('group', { name: 'Relíquia do candidato 2' })).toBeVisible();
    await card.getByText('Identidade descritiva manual', { exact: true }).click();
    await card.getByLabel('Nome provisório do candidato 2').fill('NPC extraordinário QA');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.')).toBeVisible();
    // Cópia seria outro indivíduo com a mesma concessão: não é oferecida, e a rota a recusa.
    await expect(panel.getByRole('button', { name: 'Duplicar como novo rascunho' })).toBeDisabled();
    const { revision } = await (await gm.request.get(path)).json();
    const copy = await gm.request.get(`${path}/generation/quick-drafts/${await panel.getByLabel('ID para reabrir').inputValue()}/revisions/1/copy-preview?expectedCampaignRevision=${revision}`);
    expect(await copy.json()).toEqual({ error: 'generation_natural_copy_requires_new_grant' });
    await panel.getByRole('button', { name: 'Preparar fichas integrais N1' }).click();
    const full = panel.getByRole('article', { name: 'Ficha integral 2', exact: true });
    await expect(full.getByText('VON natural 777 · Custo 0 · Fonte: Decisão de QA')).toBeVisible();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true }).click();
    await expect(panel.getByText('1 NPCs privados criados na campanha.')).toBeVisible();
    const view = await (await gm.request.get(path)).json();
    const npc = view.characters.find((c: { name: string }) => c.name === 'NPC extraordinário QA');
    expect(npc.campaignVisible).toBe(false);
    expect(JSON.stringify(npc)).toContain('777');
    expect(JSON.stringify(view)).not.toContain('Decisão de QA');

    // A fonte volta na ficha criada, só para o mestre e só como registro.
    const url = `${path}/characters/${npc.id}/initial-naturals`;
    const actor = await login(player.request, 'a@dualidade.test');
    const command = async (action: number, data: object) => {
      const { revision: expectedRevision } = await (await gm.request.get(path)).json();
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision, action, ...data });
      expect(result.status(), await result.text()).toBe(200);
      return await result.json() as { inviteCode: string };
    };
    expect((await player.request.get(url)).status()).toBe(404);
    const { inviteCode } = await command(9, { email: actor.email });
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode })).status()).toBe(200);
    await command(2, { targetId: npc.id, userId: actor.id });
    const denied = await player.request.get(url);
    expect(denied.status()).toBe(403); expect(await denied.json()).toEqual({ error: 'forbidden' });
    expect(await (await player.request.get(path)).text()).not.toContain('Decisão de QA');
    const open = async () => {
      await page.goto(`/#campaign/${path.split('/').at(-1)}/character/${npc.id}`); await page.reload();
      const title = page.getByText('Atributo extraordinário concedido na criação do NPC', { exact: true });
      await title.click();
      return title.locator('xpath=ancestor::details');
    };
    const origin = await open();
    await expect(origin.getByText('VON natural 777 · Custo 0 · Fonte: Decisão de QA (hoje, a ficha tem natural 777 e custo 0)', { exact: true })).toBeVisible();
    await origin.screenshot({ path: '../../.tools/generation-natural-origin.png' });
    await page.route(`**${url}`, route => route.fulfill({ json: { record: null } }));
    await expect((await open()).getByText('Sem registro de atributo extraordinário na criação desta ficha.', { exact: true })).toBeVisible();
    await page.unroute(`**${url}`);
    await page.route(`**${url}`, route => route.fulfill({ status: 409, json: { error: 'generation_initial_natural_unreadable' } }));
    await expect((await open()).getByRole('alert')).toContainText('existe, mas não pôde ser lido');
  } finally { await gm.close(); await player.close(); }
});

test('gerador real: nível sorteado segue os pesos do mestre, da prévia à ficha criada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA nível ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const read = async () => await (await gm.request.get(path)).json() as { revision: number; characters: unknown[] };
    const page = await gm.newPage();
    const answers: QuickPreview[] = [];
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await read()).revision).toBeGreaterThan(0);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();

    await panel.getByText('Nível sorteado (opcional)', { exact: true }).click();
    const weights = panel.getByLabel('Níveis e pesos (nível;peso por linha)');
    // Nenhum peso vem sugerido, e o que está fora do formato não é enviado nem ajustado.
    await expect(weights).toHaveValue(''); await expect(weights).not.toHaveAttribute('placeholder');
    await panel.getByLabel('Quantidade', { exact: true }).fill('6');
    const generate = panel.getByRole('button', { name: 'Gerar prévia parcial' });
    for (const wrong of ['5;1', '1;0', '1;1\n1;2', '1']) {
      await weights.fill(wrong); await generate.click();
      await expect(panel.getByRole('alert')).toContainText('Confira o sorteio de nível');
    }
    await weights.fill('4;1\n1;2\n2;1');
    await weights.locator('xpath=ancestor::details').screenshot({ path: '../../.tools/generation-level-form.png' });
    const ask = panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' });
    await ask.click();
    const asked = panel.getByRole('region', { name: 'Probabilidades do nível' });
    await expect(asked.getByRole('row', { name: '1 2 · 50% 2 · 50%', exact: true })).toBeVisible();
    await expect(asked.getByRole('row', { name: '4 1 · 25% 1 · 25%', exact: true })).toBeVisible();
    await expect(panel.getByText('cada nível tem outro número de pontos de perícia', { exact: false })).toBeVisible();
    expect(answers).toHaveLength(0);

    await generate.click();
    await expect(panel.getByText(/^6 candidatos parciais gerados/)).toBeVisible();
    await expect(panel.getByText('Nível sorteado (N1 peso 2, N2 peso 1, N4 peso 1)', { exact: false })).toBeVisible();
    await expect.poll(() => answers.length).toBe(1);
    const drawn = answers[0].candidates.map(row => row.level!);
    expect(new Set(drawn).size).toBeGreaterThan(1);
    for (const [slot, level] of drawn.entries())
      await expect(panel.getByRole('article', { name: `Candidato ${slot + 1}`, exact: true }).getByText(`Nível ${level} (sorteado)`, { exact: false })).toBeVisible();
    await expect(panel.getByText('Atributo natural extraordinário (opcional)', { exact: true })).toHaveCount(0);
    await panel.getByRole('article', { name: 'Candidato 1', exact: true }).screenshot({ path: '../../.tools/generation-level-card.png' });
    const population = panel.getByRole('region', { name: 'Probabilidades da população' });
    await population.getByRole('button', { name: 'Comparar probabilidades' }).click();
    await expect(population.getByRole('columnheader', { name: 'Observada (de 6 sorteados)' })).toHaveCount(2);
    await population.screenshot({ path: '../../.tools/generation-level-odds.png' });

    // Regenerar um candidato não muda o nível de ninguém.
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByLabel('Seed de regeneração').fill('27');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect(panel.getByText('Regeneração concluída em nova prévia local.', { exact: false })).toBeVisible();
    await expect.poll(() => answers.length).toBe(2);
    expect(answers[1].candidates.map(row => [row.level, row.budget])).toEqual(answers[0].candidates.map(row => [row.level, row.budget]));

    await panel.getByLabel('Selecionar candidato 2 para revisão').check();
    for (const slot of [1, 2]) {
      const card = panel.getByRole('article', { name: `Candidato ${slot}`, exact: true });
      await card.getByText('Identidade descritiva manual', { exact: true }).click();
      await card.getByLabel(`Nome provisório do candidato ${slot}`).fill(`NPC sorteado ${slot}`);
    }
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.')).toBeVisible();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos' }).click();
    await expect(panel.getByRole('heading', { name: 'Nível sorteado · 6 candidatos · revisão 1' })).toBeVisible();
    await expect(panel.getByRole('heading', { name: 'Confirmação integral com nível sorteado' })).toBeVisible();
    await panel.getByRole('button', { name: 'Preparar fichas integrais', exact: true }).click();
    for (const slot of [1, 2])
      await expect(panel.getByRole('article', { name: `Ficha integral ${slot}`, exact: true }).getByText(`Nível ${drawn[slot - 1]}, sorteado`, { exact: true })).toBeVisible();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true }).click();
    await expect(panel.getByText('2 NPCs privados criados na campanha.')).toBeVisible();
    const { characters } = await (await gm.request.get(path)).json() as { characters: { name: string; sheet: { level: number } }[] };
    expect([1, 2].map(slot => characters.find(item => item.name === `NPC sorteado ${slot}`)!.sheet.level)).toEqual(drawn.slice(0, 2));
  } finally { await gm.close(); }
});

// D09-117: a fonte declarada na criação volta na ficha, só para o mestre, sem virar estado atual.
test('gerador real: selecionados lado a lado separam o definido da projeção e olhar não muda nada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA comparação ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const read = async () => await (await gm.request.get(path)).json();
    const page = await gm.newPage();
    const answers: QuickPreview[] = [], writes: string[] = [];
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await read()).revision).toBeGreaterThan(0);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByText('Nível sorteado (opcional)', { exact: true }).click();
    await panel.getByLabel('Níveis e pesos (nível;peso por linha)').fill('4;1\n1;2\n2;1');
    await panel.getByLabel('Quantidade', { exact: true }).fill('7');
    await panel.getByLabel('Faixa de estoque').selectOption('fixed');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect.poll(() => answers.length).toBe(1);
    const drawn = answers[0].candidates.map(row => row.level!);
    const other = drawn.findIndex(level => level !== drawn[0]);
    expect(other).toBeGreaterThan(0);
    const pick = (slot: number) => panel.getByLabel(`Selecionar candidato ${slot + 1} para revisão`);

    // Travas do candidato 1: Atletismo fica preservado na versão regenerada.
    await pick(0).check();
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByText('Travas individuais de perícias', { exact: true }).click();
    await panel.getByLabel('Preservar perícia Atletismo').check();
    await panel.getByLabel('Seed de regeneração').fill('27');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect.poll(() => answers.length).toBe(2);

    const before = await read();
    page.on('request', request => { if (request.method() !== 'GET') writes.push(request.url()); });
    const region = panel.getByRole('region', { name: 'Comparação de selecionados' });
    await region.getByText('Comparar selecionados lado a lado', { exact: true }).click();
    for (let slot = 0; slot < 7; slot++) await pick(slot).setChecked(slot === 0);
    await expect(region.getByText('Selecione de 2 a 6 candidatos para comparar. Selecionados agora: 1.', { exact: true })).toBeVisible();
    for (let slot = 0; slot < 7; slot++) await pick(slot).check();
    await expect(region.getByText('Selecione de 2 a 6 candidatos para comparar. Selecionados agora: 7.', { exact: true })).toBeVisible();
    for (let slot = 0; slot < 7; slot++) await pick(slot).setChecked(slot === 0 || slot === other);

    const [a, b] = [answers[1].candidates[0], answers[1].candidates[other]];
    const n = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
    const defined = region.getByRole('region', { name: 'Selecionados: definido nesta prévia' });
    const projection = region.getByRole('region', { name: 'Selecionados: projeção preliminar' });
    await expect(defined.getByRole('columnheader')).toHaveText(['Propriedade', 'Candidato 1', `Candidato ${other + 1}`]);
    await expect(defined.getByRole('row', { name: `Nível ${a.level} (sorteado) ${b.level} (sorteado)`, exact: true })).toBeVisible();
    const points = (row: typeof a) => row.skills.find(skill => skill.id === 'athletics')!.points;
    await expect(defined.getByRole('row', { name: `Perícia Atletismo ${points(a)} (preservada) ${points(b)}`, exact: true })).toBeVisible();
    // Estoque igual só aparece ao pedir, e nunca na tabela da projeção.
    await expect(defined.getByRole('row', { name: /^Estoque verdadeiro/ })).toHaveCount(0);
    await region.getByLabel('Mostrar também o que é igual em todos').check();
    const stock = n(answers[1].energyStock);
    await expect(defined.getByRole('row', { name: `Estoque verdadeiro de Energy ${stock} ${stock}`, exact: true })).toBeVisible();
    await expect(defined.getByRole('row', { name: /HP|Vazão| base|acessível/ })).toHaveCount(0);
    await expect(projection.getByRole('row', { name: /Estoque|natural|Perícia|Nível/ })).toHaveCount(0);
    await expect(projection.getByRole('row', { name: `HP máximo ${n(a.provisionalResources.hpMaximum)} ${n(b.provisionalResources.hpMaximum)}`, exact: true })).toBeVisible();
    await expect(projection.getByRole('row', { name: `Energy acessível (reserva) ${n(a.provisionalResources.reserve)} ${n(b.provisionalResources.reserve)}`, exact: true })).toBeVisible();
    await region.getByLabel('Mostrar também o que é igual em todos').uncheck();
    await region.locator('details').screenshot({ path: '../../.tools/generation-comparison.png' });

    // Olhar não pediu nada ao servidor nem mexeu na seleção, na prévia ou na campanha.
    for (let slot = 0; slot < 7; slot++) await expect(pick(slot)).toBeChecked({ checked: slot === 0 || slot === other });
    expect(writes).toEqual([]); expect(answers).toHaveLength(2);
    expect(await read()).toEqual(before);
  } finally { await gm.close(); }
});

test('gerador real: cada valor diz como foi definido, sem chamar de sorteio o que foi calculado', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(gm.request); await login(player.request, 'a@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA explicação ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const read = async () => await (await gm.request.get(path)).json();
    const before = await read();
    const page = await gm.newPage();
    const asked: unknown[] = [], answers: QuickPreview[] = [];
    page.on('request', request => { if (request.url().endsWith('/generation/quick-explanation')) asked.push(request.postDataJSON()); });
    page.on('response', async response => { if (response.url().endsWith('/generation/quick-preview') && response.ok()) answers.push(await response.json()); });
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('20'); await panel.getByLabel('Máximo de FOR', { exact: true }).fill('20');
    await panel.getByLabel('Peso de Furtividade', { exact: true }).fill('4');
    await panel.getByLabel('Excluir perícia Medicina', { exact: true }).check();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect.poll(() => answers.length).toBe(1);

    const section = panel.getByRole('region', { name: 'Como cada valor foi definido' });
    const explain = section.getByRole('button', { name: 'Explicar os valores' });
    await explain.click();
    const table = (n: number) => section.getByRole('region', { name: `Valores do candidato ${n}`, exact: true });
    const n = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 4 });
    const row = answers[0].candidates[0];
    const stealth = row.skills.find(skill => skill.id === 'stealth')!.points;
    await expect(table(1).locator('tbody tr')).toHaveCount(41);
    for (const name of [`Potencial ${n(answers[0].potential)} Fixo na receita o próprio valor`,
      'Investimento FOR 10 Calculado, sem sorteio mínimo 20 (natural mais investido) · máximo 20 (natural mais investido)',
      `Investimento VON ${row.attributes[5].invested} Pesos sorteados nenhum`,
      `Perícia Furtividade ${stealth} Sorteado peso 4`, 'Perícia Medicina 0 Calculado, sem sorteio excluída', 'VON natural 10 Calculado, sem sorteio natural convencional 10'])
      await expect(table(1).getByRole('row', { name, exact: true })).toBeVisible();
    // Maestria em branco herda a variabilidade geral, então já sai com pesos sorteados.
    await expect(table(1).getByRole('row', { name: /^Maestria .* Pesos sorteados nenhum$/ })).toHaveCount(10);
    await section.screenshot({ path: '../../.tools/generation-explanation.png' });
    await section.getByLabel('Candidato explicado').selectOption({ label: 'Candidato 2' });
    await expect(table(2)).toBeVisible(); await expect(table(1)).toHaveCount(0);

    // Prévia nova apaga a explicação antiga. O valor travado vira preservado.
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByLabel('Regenerar também perícias (destravar perícias)').check();
    await panel.getByText('Travas individuais de perícias', { exact: true }).click();
    await panel.getByLabel('Preservar perícia Furtividade').check();
    await panel.getByLabel('Seed de regeneração').fill('27');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect.poll(() => answers.length).toBe(2);
    await expect(section.getByRole('table')).toHaveCount(0);
    await explain.click();
    await expect(table(1).getByRole('row', { name: `Perícia Furtividade ${stealth} Preservado peso 4`, exact: true })).toBeVisible();
    await expect(table(1).getByRole('row', { name: /^Maestria .* Pesos sorteados nenhum$/ })).toHaveCount(10);
    await section.getByLabel('Candidato explicado').selectOption({ label: 'Candidato 2' });
    await expect(table(2).getByRole('row', { name: /^Maestria .* Pesos sorteados nenhum$/ })).toHaveCount(10);

    expect((await post(player.request, `${path}/generation/quick-explanation`, asked[0] as object)).status()).toBe(404);
    // Resposta de outra prévia não é mostrada.
    await page.route('**/generation/quick-explanation', async route => { const answer = await (await route.fetch()).json(); answer.candidates[0].facts[4].value += 1; await route.fulfill({ json: answer }); });
    await panel.getByLabel('Seed de regeneração').fill('28');
    await panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click();
    await expect.poll(() => answers.length).toBe(3);
    await explain.click();
    await expect(panel.getByRole('alert')).toContainText('nada foi explicado'); await expect(section.getByRole('table')).toHaveCount(0);
    expect(await read()).toEqual(before);
  } finally { await gm.close(); await player.close(); }
});

test('gerador real: fonte do déficit inicial aparece na ficha só para o mestre', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(gm.request);
    const actor = await login(player.request, 'a@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA origem ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const read = async () => await (await gm.request.get(path)).json() as { revision: number; characters: { id: string; name: string }[] };
    const command = async (action: number, data: object) => {
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await read()).revision, action, ...data });
      expect(result.status(), await result.text()).toBe(200);
      return await result.json() as { inviteCode: string };
    };
    const { inviteCode } = await command(9, { email: actor.email });
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode })).status()).toBe(200);
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const installed = (await read()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await read()).revision).toBe(installed + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    for (const slot of [1, 2]) {
      const card = panel.getByRole('article', { name: `Candidato ${slot}`, exact: true });
      await panel.getByLabel(`Selecionar candidato ${slot} para revisão`).check();
      await card.getByText('Identidade descritiva manual', { exact: true }).click();
      await card.getByLabel(`Nome provisório do candidato ${slot}`).fill(`NPC origem ${slot}`);
    }
    const card = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await card.getByText('Estado inicial (opcional)', { exact: true }).click();
    await card.getByLabel('Déficit de HP do candidato 1', { exact: true }).fill('2,5');
    await card.getByLabel('Fonte do déficit de HP do candidato 1', { exact: true }).fill('Emboscada QA');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    await panel.getByRole('button', { name: /^Preparar fichas integrais/ }).click();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true }).click();
    await expect(panel.getByText('2 NPCs privados criados na campanha.')).toBeVisible();
    const [hurt, whole] = await Promise.all([1, 2].map(async slot => (await read()).characters.find(item => item.name === `NPC origem ${slot}`)!.id));
    const url = (character: string) => `${path}/characters/${character}/initial-deficits`;

    // O jogador passa a controlar o ferido: vê a ficha, nunca a fonte.
    await command(2, { targetId: hurt, userId: actor.id });
    for (const character of [hurt, whole, crypto.randomUUID()]) {
      const denied = await player.request.get(url(character));
      expect(denied.status()).toBe(403); expect(await denied.json()).toEqual({ error: 'forbidden' });
    }
    expect((await gm.request.get(url(crypto.randomUUID()))).status()).toBe(404);
    expect(await (await player.request.get(path)).text()).not.toContain('Emboscada QA');
    const view = await player.newPage();
    await view.goto(`/#campaign/${id}/character/${hurt}`);
    await expect(view.getByRole('region', { name: 'Energy e saúde' })).toBeVisible();
    await expect(view.getByText('Déficit declarado na criação do NPC')).toHaveCount(0);

    const open = async (character: string) => {
      await page.goto(`/#campaign/${id}/character/${character}`); await page.reload();
      await page.getByText('Déficit declarado na criação do NPC', { exact: true }).click();
      return page.getByText('Déficit declarado na criação do NPC', { exact: true }).locator('xpath=ancestor::details');
    };
    const revision = (await read()).revision;
    let origin = await open(hurt);
    await expect(origin.getByText('HP: 2,5 abaixo do máximo · Fonte: Emboscada QA', { exact: true })).toBeVisible();
    await expect(origin.getByText('Hoje, a ficha tem 2,5 de déficit de HP sem origem atribuída.', { exact: true })).toBeVisible();
    await expect(origin.getByText('Energy:', { exact: false })).toHaveCount(0);
    await origin.screenshot({ path: '../../.tools/generation-deficit-origin.png' });
    expect((await read()).revision).toBe(revision);
    await expect((await open(whole)).getByText('Sem registro de déficit inicial para esta ficha.', { exact: true })).toBeVisible();

    // Atribuir origem hoje não reescreve o registro, que continua lá depois de recarregar.
    await command(18, { targetId: hurt, resourceChange: { action: 6, health: { action: 3, amount: 2.5, kind: 0, origin: 'Origem de hoje' }, reason: 'QA' } });
    origin = await open(hurt);
    await expect(origin.getByText('HP: 2,5 abaixo do máximo · Fonte: Emboscada QA', { exact: true })).toBeVisible();
    await expect(origin.getByText('Hoje, a ficha tem 0 de déficit de HP sem origem atribuída.', { exact: true })).toBeVisible();

    // Falha na consulta é dita como falha, nunca como falta de registro.
    await page.route(`**${url(hurt)}`, route => route.fulfill({ status: 409, json: { error: 'generation_initial_deficit_unreadable' } }));
    origin = await open(hurt);
    await expect(origin.getByRole('alert')).toContainText('existe, mas não pôde ser lido');
    await expect(origin.getByText('Sem registro', { exact: false })).toHaveCount(0);
  } finally { await gm.close(); await player.close(); }
});

test('gerador real: lote N5 de Relíquias preserva confirmação parcial e isola plano alterado', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA lote Relíquias ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json()).id}`;
    const view = async () => {
      const response = await gm.request.get(path);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const changeAsset = async (assetChange: object) => {
      const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { ...assetChange, reason: 'Fixture de lote de Relíquias' } });
      expect(response.status(), await response.text()).toBe(200);
    };
    const relic = (suffix: string) => ({ id: `relic-${suffix}`, name: `Relíquia ${suffix}`, originalSoulId: `soul-${suffix}`, personality: '', history: '', innerWorld: '', form: 'Original', integrity: 30, maximumIntegrity: 100 });
    for (const suffix of ['a', 'b', 'c']) {
      await changeAsset({ action: 1, soul: { id: `soul-${suffix}`, name: `Alma ${suffix}` } });
      await changeAsset({ action: 2, technique: { id: `tech-${suffix}`, name: `Técnica ${suffix}`, concept: 'Fixture', description: '', limitations: '' } });
      await changeAsset({ action: 3, techniqueId: `tech-${suffix}`, soulId: `soul-${suffix}` });
      await changeAsset({ action: 4, relic: relic(suffix) });
    }
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByLabel('Nível', { exact: true }).fill('5');
    await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    await panel.getByLabel('Seed decimal', { exact: true }).fill('42');
    const suffixes = ['a', 'b', 'c'];
    for (const [slot, suffix] of suffixes.entries()) {
      const number = slot + 1;
      await panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true }).selectOption(`relic-${suffix}`);
      await panel.getByLabel(`Forma personalizada do candidato ${number}`).fill(`Forma ${suffix}`);
      await panel.getByLabel(`Fonte do consentimento do candidato ${number}`).fill('Consentimento QA');
      await panel.getByLabel(`Atesto o consentimento da Relíquia do candidato ${number}`).check();
    }
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = (number: number) => panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
    const select = (number: number) => panel.getByLabel(`Selecionar candidato ${number} para revisão`);
    const reaffirm = (number: number) => panel.getByLabel(`Reafirmo o plano de Relíquia do candidato ${number}`);
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N5' });
    for (const [slot, suffix] of suffixes.entries()) {
      await expect(candidate(slot + 1)).toBeVisible();
      await candidate(slot + 1).getByText('Identidade descritiva manual', { exact: true }).click();
      await panel.getByLabel(`Nome provisório do candidato ${slot + 1}`).fill(`NPC ${suffix.toUpperCase()}`);
    }
    const save = async (revision: number) => {
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByText(`Rascunho salvo · revisão ${revision}.`, { exact: false })).toBeVisible();
    };
    await select(1).check();
    await save(1);
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const readDraft = async () => {
      const response = await gm.request.get(draftPath);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const historical = await readDraft();
    expect(historical.preview.relicPlans).toHaveLength(3);
    expect((await view()).revision).toBe(before.revision);
    const prepareOnly = async (number: number, suffix: string) => {
      await reaffirm(number).check();
      await expect(prepare).toBeEnabled();
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'),
        prepare.click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const report = await response.json();
      expect(report.candidates).toHaveLength(1);
      expect(report.candidates[0]).toMatchObject({ slot: number - 1, initialRelic: { choice: { relicId: `relic-${suffix}` } } });
      await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
    };
    const confirm = async () => {
      page.once('dialog', dialog => dialog.accept());
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'),
        panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      expect((await response.json()).characters).toHaveLength(1);
    };
    await prepareOnly(1, 'a');
    const beforeA = await view();
    expect(beforeA.characters).toHaveLength(0);
    expect(beforeA.assets.relics.every((r: { bondId: string | null }) => r.bondId === null)).toBe(true);
    await confirm();
    const afterA = await view();
    expect(afterA.characters).toHaveLength(1);
    expect(afterA.characters[0].name).toBe('NPC A');
    expect(afterA.assets.relics.find((r: { id: string }) => r.id === 'relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    await changeAsset({ action: 4, relic: { ...relic('b'), name: 'Relíquia b alterada' } });
    const changed = await view();
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
    await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.')).toBeVisible();
    await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await expect(candidate(2).getByText('Histórico inválido para confirmação: A Relíquia diverge do plano salvo.')).toBeVisible();
    await expect(candidate(1).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    await expect(candidate(3).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    const refreshed = await readDraft();
    expect(refreshed.draftRevision).toBe(2);
    expect(refreshed.preview.candidates).toEqual(historical.preview.candidates);
    expect(refreshed.preview.relicPlans).toEqual(historical.preview.relicPlans);
    expect(refreshed.preview.relicFailures).toEqual([{ slot: 1, error: 'generation_quick_draft_content_changed' }]);
    await expect(select(1)).toBeChecked();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Candidato já confirmado neste rascunho; desmarque-o para continuar.', { exact: true })).toBeVisible();
    await select(1).uncheck();
    await select(2).check();
    await select(3).check();
    await save(3);
    await expect(reaffirm(2)).toBeDisabled();
    await reaffirm(3).check();
    await expect(prepare).toBeDisabled();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Candidato 2 · 20 pontos de talento pendentes', { exact: true })).toBeVisible();
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).characters).toEqual(changed.characters);
    await select(2).uncheck();
    await save(4);
    await prepareOnly(3, 'c');
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).assets.relics).toEqual(changed.assets.relics);
    await confirm();
    const final = await view();
    expect(final.characters.map((ch: { name: string }) => ch.name).sort()).toEqual(['NPC A', 'NPC C']);
    expect(final.characters.find((ch: { name: string }) => ch.name === 'NPC A')).toMatchObject({ id: afterA.characters[0].id, sheet: afterA.characters[0].sheet });
    const bound = (id: string) => final.assets.relics.find((r: { id: string }) => r.id === id);
    expect(bound('relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    expect(bound('relic-b')).toMatchObject({ name: 'Relíquia b alterada', bondId: null });
    expect(bound('relic-c')).toMatchObject({ bearerId: final.characters.find((ch: { name: string }) => ch.name === 'NPC C').id, consent: true });
    expect(final.assets.private.ownership).toEqual(before.assets.private.ownership);
    expect((await readDraft()).draftId).toBe(draftId);
  } finally { await gm.close(); }
});


for (const level of [1, 6]) {
test(`gerador real: lote N${level} de Profanos preserva confirmação parcial e isola plano alterado`, async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA lote Profanos ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json()).id}`;
    const view = async () => {
      const response = await gm.request.get(path);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const changeAsset = async (assetChange: object) => {
      const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { ...assetChange, reason: 'Fixture de lote de Profanos' } });
      expect(response.status(), await response.text()).toBe(200);
    };
    const relic = (suffix: string) => ({ id: `relic-${suffix}`, name: `Relíquia ${suffix}`, originalSoulId: `soul-${suffix}`, personality: '', history: '', innerWorld: '', form: 'Original', integrity: 30, maximumIntegrity: 100 });
    for (const suffix of ['a', 'b', 'c']) {
      await changeAsset({ action: 1, soul: { id: `soul-${suffix}`, name: `Alma ${suffix}` } });
      await changeAsset({ action: 2, technique: { id: `tech-${suffix}`, name: `Técnica ${suffix}`, concept: 'Fixture', description: '', limitations: '' } });
      await changeAsset({ action: 3, techniqueId: `tech-${suffix}`, soulId: `soul-${suffix}` });
      await changeAsset({ action: 4, relic: relic(suffix) });
    }
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const origin = panel.getByRole('combobox', { name: 'Origem e estágio', exact: true });
    await test.step('Selecionar origem autoral de Profano', async () => {
      await origin.selectOption('profane-authored', { timeout: 5000 });
      await expect(origin).toHaveValue('profane-authored');
      await expect(panel.getByRole('group', { name: 'Planos autorais de Profanos N1–N6', exact: true })).toBeVisible();
    });
    await panel.getByLabel('Nível', { exact: true }).fill(String(level));
    await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    await panel.getByLabel('Seed decimal', { exact: true }).fill('42');
    const suffixes = ['a', 'b', 'c'];
    for (const [slot, suffix] of suffixes.entries()) {
      const number = slot + 1;
      await panel.getByLabel(`Fonte da transformação do candidato ${number}`).fill(`Transformação ${suffix}`);
      await panel.getByLabel(`Nome da Inata do candidato ${number}`).fill(`Inata ${suffix}`);
      await panel.getByLabel(`Conceito da Inata do candidato ${number}`).fill(`Conceito ${suffix}`);
      await panel.getByLabel(`Descrição da Inata do candidato ${number}`).fill(`Descrição ${suffix}`);
      await panel.getByLabel(`Limitações da Inata do candidato ${number}`).fill(`Limitação ${suffix}`);
      await panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true }).selectOption(`relic-${suffix}`);
      await panel.getByLabel(`Forma personalizada do candidato ${number}`).fill(`Forma ${suffix}`);
      await panel.getByLabel(`Fonte do consentimento do candidato ${number}`).fill('Consentimento QA');
      await panel.getByLabel(`Atesto o consentimento da Relíquia do candidato ${number}`).check();
    }
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = (number: number) => panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
    const select = (number: number) => panel.getByLabel(`Selecionar candidato ${number} para revisão`);
    const reaffirm = (number: number) => panel.getByLabel(`Reafirmo o plano de Profano do candidato ${number}`);
    const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${level}` });
    for (const [slot, suffix] of suffixes.entries()) {
      await expect(candidate(slot + 1)).toBeVisible();
      await candidate(slot + 1).getByText('Identidade descritiva manual', { exact: true }).click();
      await panel.getByLabel(`Nome provisório do candidato ${slot + 1}`).fill(`NPC ${suffix.toUpperCase()}`);
    }
    const save = async (revision: number) => {
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByText(`Rascunho salvo · revisão ${revision}.`, { exact: false })).toBeVisible();
    };
    await select(1).check();
    await save(1);
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const readDraft = async () => {
      const response = await gm.request.get(draftPath);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const historical = await readDraft();
    expect(historical.preview.profanePlans).toHaveLength(3);
    expect((await view()).revision).toBe(before.revision);
    const prepareOnly = async (number: number, suffix: string) => {
      await expect(prepare).toBeDisabled();
      await reaffirm(number).check();
      await expect(prepare).toBeEnabled();
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'),
        prepare.click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const report = await response.json();
      expect(report.candidates).toHaveLength(1);
      expect(report.candidates[0]).toMatchObject({ slot: number - 1, initialProfane: { choice: { transformationSource: `Transformação ${suffix}`, innate: { name: `Inata ${suffix}`, concept: `Conceito ${suffix}`, description: `Descrição ${suffix}`, limitations: `Limitação ${suffix}` }, relic: { relicId: `relic-${suffix}` } } } });
      await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
    };
    const confirm = async () => {
      page.once('dialog', dialog => dialog.accept());
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'),
        panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      expect((await response.json()).characters).toHaveLength(1);
    };
    await prepareOnly(1, 'a');
    const beforeA = await view();
    expect(beforeA.characters).toHaveLength(0);
    expect(beforeA.assets.relics.every((r: { bondId: string | null }) => r.bondId === null)).toBe(true);
    expect(beforeA.assets.private.ownership).toEqual(before.assets.private.ownership);
    await confirm();
    const afterA = await view();
    expect(afterA.characters).toHaveLength(1);
    expect(afterA.characters[0].name).toBe('NPC A');
    expect(afterA.assets.relics.find((r: { id: string }) => r.id === 'relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    await changeAsset({ action: 4, relic: { ...relic('b'), name: 'Relíquia b alterada' } });
    const changed = await view();
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
    await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.')).toBeVisible();
    await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await expect(candidate(2).getByText('Histórico inválido para confirmação: A Relíquia diverge do plano salvo.')).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Exportar template da receita' })).toBeDisabled();
    await expect(candidate(1).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    await expect(candidate(3).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    const refreshed = await readDraft();
    expect(refreshed.draftRevision).toBe(2);
    expect(refreshed.preview.candidates).toEqual(historical.preview.candidates);
    expect(refreshed.preview.profanePlans).toEqual(historical.preview.profanePlans);
    expect(refreshed.preview.relicFailures).toEqual([{ slot: 1, error: 'generation_quick_draft_content_changed' }]);
    await expect(select(1)).toBeChecked();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Candidato já confirmado neste rascunho; desmarque-o para continuar.', { exact: true })).toBeVisible();
    await select(1).uncheck();
    await select(2).check();
    await select(3).check();
    await save(3);
    await expect(reaffirm(2)).toBeDisabled();
    await reaffirm(3).check();
    await expect(prepare).toBeDisabled();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText(`Candidato 2 · ${4 * level} pontos de talento pendentes`, { exact: true })).toBeVisible();
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).characters).toEqual(changed.characters);
    await select(2).uncheck();
    await save(4);
    await prepareOnly(3, 'c');
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).assets.relics).toEqual(changed.assets.relics);
    expect((await view()).assets.private.ownership).toEqual(changed.assets.private.ownership);
    await confirm();
    const final = await view();
    expect(final.characters.map((ch: { name: string }) => ch.name).sort()).toEqual(['NPC A', 'NPC C']);
    expect(final.characters.find((ch: { name: string }) => ch.name === 'NPC A')).toMatchObject({ id: afterA.characters[0].id, sheet: afterA.characters[0].sheet });
    const bound = (id: string) => final.assets.relics.find((r: { id: string }) => r.id === id);
    expect(bound('relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    expect(bound('relic-b')).toMatchObject({ name: 'Relíquia b alterada', bondId: null });
    expect(bound('relic-c')).toMatchObject({ bearerId: final.characters.find((ch: { name: string }) => ch.name === 'NPC C').id, consent: true });
    expect(final.assets.private.ownership).toEqual(expect.arrayContaining(before.assets.private.ownership));
    expect(final.assets.private.ownership).toHaveLength(5);
    expect(final.assets.techniques.map((t: { name: string }) => t.name).sort()).toEqual(['Inata a', 'Inata c', 'Técnica a', 'Técnica b', 'Técnica c']);
    expect(final.assets.definitions).toHaveLength(0);
    expect(final.assets.instances).toHaveLength(0);
    for (const suffix of ['a', 'c']) {
      const character = final.characters.find((ch: { name: string }) => ch.name === `NPC ${suffix.toUpperCase()}`);
      const id = character.id.replaceAll('-', '');
      expect(final.assets.private.ownership).toContainEqual({ techniqueId: `g09-innate-${id}`, soulId: `g09-soul-${id}` });
      expect(character.sheet.spent.talents).toBe(4 * level);
    }
    expect((await readDraft()).draftId).toBe(draftId);
  } finally { await gm.close(); }
});

}


const avatarLevel = 6;
test(`gerador real: lote N${avatarLevel} de Avatares híbridos preserva confirmação parcial e isola plano alterado`, async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA lote Avatares ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json()).id}`;
    const view = async () => {
      const response = await gm.request.get(path);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const changeAsset = async (assetChange: object) => {
      const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { ...assetChange, reason: 'Fixture de lote de Avatares' } });
      expect(response.status(), await response.text()).toBe(200);
    };
    const relic = (suffix: string) => ({ id: `relic-${suffix}`, name: `Relíquia ${suffix}`, originalSoulId: `soul-${suffix}`, personality: '', history: '', innerWorld: '', form: 'Original', integrity: 30, maximumIntegrity: 100 });
    for (const suffix of ['a', 'b', 'c']) {
      await changeAsset({ action: 1, soul: { id: `soul-${suffix}`, name: `Alma ${suffix}` } });
      await changeAsset({ action: 2, technique: { id: `tech-${suffix}`, name: `Técnica ${suffix}`, concept: 'Fixture', description: '', limitations: '' } });
      await changeAsset({ action: 3, techniqueId: `tech-${suffix}`, soulId: `soul-${suffix}` });
      await changeAsset({ action: 4, relic: relic(suffix) });
    }
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const origin = panel.getByRole('combobox', { name: 'Origem e estágio', exact: true });
    await origin.selectOption('hybrid-divine-unawareness', { timeout: 5000 });
    const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
    await mode.selectOption('supernatural', { timeout: 5000 });
    await expect(mode).toHaveValue('supernatural');
    await expect(panel.getByRole('group', { name: 'Aquisição autoral de Avatar N1–N10', exact: true })).toBeVisible();
    await panel.getByLabel('Nível', { exact: true }).fill(String(avatarLevel));
    await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    await panel.getByLabel('Seed decimal', { exact: true }).fill('42');
    const suffixes = ['a', 'b', 'c'];
    for (const [slot, suffix] of suffixes.entries()) {
      const number = slot + 1;
      await panel.getByLabel(`Momento da aquisição do candidato ${number}`).fill(`Momento ${suffix}`);
      await panel.getByLabel(`Fonte da aquisição do candidato ${number}`).fill(`Fonte ${suffix}`);
      await panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true }).selectOption(`relic-${suffix}`);
      await panel.getByLabel(`Forma personalizada do candidato ${number}`).fill(`Forma ${suffix}`);
      await panel.getByLabel(`Fonte do consentimento do candidato ${number}`).fill('Consentimento QA');
      await panel.getByLabel(`Atesto o consentimento da Relíquia do candidato ${number}`).check();
    }
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = (number: number) => panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
    const select = (number: number) => panel.getByLabel(`Selecionar candidato ${number} para revisão`);
    const reaffirm = (number: number) => panel.getByLabel(`Reafirmo o plano de Avatar do candidato ${number}`);
    const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${avatarLevel}` });
    for (const [slot, suffix] of suffixes.entries()) {
      await expect(candidate(slot + 1)).toBeVisible();
      await candidate(slot + 1).getByText('Identidade descritiva manual', { exact: true }).click();
      await panel.getByLabel(`Nome provisório do candidato ${slot + 1}`).fill(`NPC ${suffix.toUpperCase()}`);
    }
    const save = async (revision: number) => {
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByText(`Rascunho salvo · revisão ${revision}.`, { exact: false })).toBeVisible();
    };
    await select(1).check();
    await save(1);
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const readDraft = async () => {
      const response = await gm.request.get(draftPath);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const historical = await readDraft();
    expect(historical.preview.avatarPlans).toHaveLength(3);
    expect((await view()).revision).toBe(before.revision);
    let returnCommand = '';
    const prepareOnly = async (number: number, suffix: string) => {
      await expect(prepare).toBeDisabled();
      await reaffirm(number).check();
      await expect(prepare).toBeEnabled();
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'),
        prepare.click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const report = await response.json();
      expect(report.candidates).toHaveLength(1);
      const request = response.request().postDataJSON();
      expect(request.initialAvatars).toEqual([historical.preview.avatarPlans[number - 1].choice]);
      expect(request.avatarCommand).toMatch(/^[0-9a-f-]{36}$/);
      expect(report.candidates[0]).toMatchObject({ slot: number - 1, avatarAcquisition: { commandId: request.avatarCommand, moment: `Momento ${suffix}`, source: `Fonte ${suffix}` }, initialRelic: { choice: { relicId: `relic-${suffix}` } } });
      returnCommand = request.avatarCommand;
      await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
    };
    const confirm = async () => {
      page.once('dialog', dialog => dialog.accept());
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'),
        panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const payload = response.request().postDataJSON();
      expect(payload.commandId).toBe(returnCommand);
      expect(payload.selection.avatarCommand).toBe(returnCommand);
      expect((await response.json()).characters).toHaveLength(1);
    };
    await prepareOnly(1, 'a');
    const beforeA = await view();
    expect(beforeA.characters).toHaveLength(0);
    expect(beforeA.assets.relics.every((r: { bondId: string | null }) => r.bondId === null)).toBe(true);
    expect(beforeA.assets.private.ownership).toEqual(before.assets.private.ownership);
    await confirm();
    const afterA = await view();
    expect(afterA.characters).toHaveLength(1);
    expect(afterA.characters[0].name).toBe('NPC A');
    expect(afterA.characters[0].sheet.private.avatarAcquisition.commandId).toBe(returnCommand);
    const firstCommand = returnCommand;
    expect(afterA.assets.relics.find((r: { id: string }) => r.id === 'relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    await changeAsset({ action: 4, relic: { ...relic('b'), name: 'Relíquia b alterada' } });
    const changed = await view();
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
    await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.')).toBeVisible();
    await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await expect(candidate(2).getByText('Histórico inválido para confirmação: A Relíquia diverge do plano salvo.')).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Exportar template da receita' })).toBeDisabled();
    await expect(candidate(1).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    await expect(candidate(3).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    const refreshed = await readDraft();
    expect(refreshed.draftRevision).toBe(2);
    expect(refreshed.preview.candidates).toEqual(historical.preview.candidates);
    expect(refreshed.preview.avatarPlans).toEqual(historical.preview.avatarPlans);
    expect(refreshed.preview.relicFailures).toEqual([{ slot: 1, error: 'generation_quick_draft_content_changed' }]);
    await expect(select(1)).toBeChecked();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Candidato já confirmado neste rascunho; desmarque-o para continuar.', { exact: true })).toBeVisible();
    await select(1).uncheck();
    await select(2).check();
    await select(3).check();
    await save(3);
    await expect(reaffirm(2)).toBeDisabled();
    await reaffirm(3).check();
    await expect(prepare).toBeDisabled();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText(`Candidato 2 · ${4 * avatarLevel} pontos de talento pendentes`, { exact: true })).toBeVisible();
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).characters).toEqual(changed.characters);
    await select(2).uncheck();
    await save(4);
    await prepareOnly(3, 'c');
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).assets.relics).toEqual(changed.assets.relics);
    expect((await view()).assets.private.ownership).toEqual(changed.assets.private.ownership);
    await confirm();
    const final = await view();
    expect(final.characters.map((ch: { name: string }) => ch.name).sort()).toEqual(['NPC A', 'NPC C']);
    expect(final.characters.find((ch: { name: string }) => ch.name === 'NPC A')).toMatchObject({ id: afterA.characters[0].id, sheet: afterA.characters[0].sheet });
    const bound = (id: string) => final.assets.relics.find((r: { id: string }) => r.id === id);
    expect(bound('relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    expect(bound('relic-b')).toMatchObject({ name: 'Relíquia b alterada', bondId: null });
    expect(bound('relic-c')).toMatchObject({ bearerId: final.characters.find((ch: { name: string }) => ch.name === 'NPC C').id, consent: true });
    expect(final.assets.private.ownership).toEqual(before.assets.private.ownership);
    expect(final.assets.private.techniques).toEqual(before.assets.private.techniques);
    expect(final.assets.definitions).toHaveLength(0);
    expect(final.assets.instances).toHaveLength(0);
    expect(returnCommand).not.toBe(firstCommand);
    for (const suffix of ['a', 'c']) {
      const character = final.characters.find((ch: { name: string }) => ch.name === `NPC ${suffix.toUpperCase()}`);
      expect(character.campaignVisible).toBe(false);
      expect(character.sheet.profile.apparentRace).toBe('Humano');
      expect(character.sheet.private.racialIdentity).toMatchObject({ origin: 1, nature: 2, stage: 0 });
      expect(character.sheet.private.levelCap).toBe(10);
      expect(character.sheet.private.avatarAcquisition).toMatchObject({ commandId: suffix === 'a' ? firstCommand : returnCommand, moment: `Momento ${suffix}`, source: `Fonte ${suffix}` });
      expect(character.sheet.spent.talents).toBe(4 * avatarLevel);
    }
    expect((await readDraft()).draftId).toBe(draftId);
  } finally { await gm.close(); }
});


test('gerador real: Avatar Marcial N6 confirma aquisição sem Relíquia', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA Avatar Marcial ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json()).id;
    const path = `/api/campaigns/${id}`;
    const view = async () => (await (await gm.request.get(path)).json());
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
    await mode.selectOption('martial', { timeout: 5000 });
    await expect(mode).toHaveValue('martial');
    await panel.getByLabel('Quantidade', { exact: true }).fill('1');
    const level = panel.getByLabel('Nível', { exact: true });
    await expect(level).toHaveAttribute('max', '6');
    await level.fill('6');
    await panel.getByLabel('Momento da aquisição do candidato 1').fill('Momento Marcial');
    await panel.getByLabel('Fonte da aquisição do candidato 1').fill('Fonte Marcial');
    await expect(panel.getByRole('combobox', { name: 'Relíquia existente do candidato 1', exact: true })).toHaveCount(0);
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await expect(candidate.getByText(/Avatar: Marcial · Cap 6/)).toBeVisible();
    await candidate.getByText('Identidade descritiva manual', { exact: true }).click();
    await panel.getByLabel('Nome provisório do candidato 1').fill('Avatar Marcial');
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N6' });
    await expect(prepare).toBeDisabled();
    await panel.getByLabel('Reafirmo o plano de Avatar do candidato 1').check();
    const [prepared] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'), prepare.click()]);
    expect(prepared.status(), await prepared.text()).toBe(200);
    const request = prepared.request().postDataJSON();
    const report = await prepared.json();
    expect(report.candidates[0].avatarAcquisition).toEqual({ commandId: request.avatarCommand, moment: 'Momento Marcial', source: 'Fonte Marcial' });
    expect(report.candidates[0].initialRelic).toBeUndefined();
    await expect(panel.getByRole('article', { name: 'Ficha integral 1', exact: true })).toBeVisible();
    expect(await view()).toEqual(before);
    page.once('dialog', dialog => dialog.accept());
    const [confirmed] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'), panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click()]);
    expect(confirmed.status(), await confirmed.text()).toBe(200);
    expect(confirmed.request().postDataJSON().commandId).toBe(request.avatarCommand);
    const after = await view();
    expect(after.characters).toHaveLength(1);
    expect(after.characters[0]).toMatchObject({ name: 'Avatar Marcial', campaignVisible: false, sheet: { level: 6, profile: { apparentRace: 'Humano' }, private: { levelCap: 6, avatarAcquisition: report.candidates[0].avatarAcquisition }, spent: { talents: 24 } } });
    expect(after.assets.private).toEqual(before.assets.private);
  } finally { await gm.close(); }
});


const echoLevel = 6;
test(`gerador real: lote N${echoLevel} de híbridos com Primeiro Eco preserva confirmação parcial e isola plano alterado`, async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA lote Primeiro Eco ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const path = `/api/campaigns/${(await create.json()).id}`;
    const view = async () => {
      const response = await gm.request.get(path);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const changeAsset = async (assetChange: object) => {
      const response = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
        assetChange: { ...assetChange, reason: 'Fixture de lote de Primeiro Eco' } });
      expect(response.status(), await response.text()).toBe(200);
    };
    const relic = (suffix: string) => ({ id: `relic-${suffix}`, name: `Relíquia ${suffix}`, originalSoulId: `soul-${suffix}`, personality: '', history: '', innerWorld: '', form: 'Original', integrity: 30, maximumIntegrity: 100 });
    for (const suffix of ['a', 'b', 'c']) {
      await changeAsset({ action: 1, soul: { id: `soul-${suffix}`, name: `Alma ${suffix}` } });
      await changeAsset({ action: 2, technique: { id: `tech-${suffix}`, name: `Técnica ${suffix}`, concept: 'Fixture', description: '', limitations: '' } });
      await changeAsset({ action: 3, techniqueId: `tech-${suffix}`, soulId: `soul-${suffix}` });
      await changeAsset({ action: 4, relic: relic(suffix) });
    }
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').at(-1)}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const origin = panel.getByRole('combobox', { name: 'Origem e estágio', exact: true });
    await origin.selectOption('hybrid-divine-unawareness', { timeout: 5000 });
    const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
    await mode.selectOption('echo-supernatural', { timeout: 5000 });
    await expect(mode).toHaveValue('echo-supernatural');
    await expect(panel.getByRole('group', { name: 'Primeiro Eco histórico N1–N10', exact: true })).toBeVisible();
    await panel.getByLabel('Nível', { exact: true }).fill(String(echoLevel));
    await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    await panel.getByLabel('Seed decimal', { exact: true }).fill('42');
    const suffixes = ['a', 'b', 'c'];
    for (const [slot, suffix] of suffixes.entries()) {
      const number = slot + 1;
      await panel.getByLabel(`Momento do Primeiro Eco do candidato ${number}`).fill(`Momento ${suffix}`);
      await panel.getByLabel(`Fonte do Primeiro Eco do candidato ${number}`).fill(`Fonte ${suffix}`);
      await panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true }).selectOption(`relic-${suffix}`);
      await panel.getByLabel(`Forma personalizada do candidato ${number}`).fill(`Forma ${suffix}`);
      await panel.getByLabel(`Fonte do consentimento do candidato ${number}`).fill('Consentimento QA');
      await panel.getByLabel(`Atesto o consentimento da Relíquia do candidato ${number}`).check();
    }
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = (number: number) => panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
    const select = (number: number) => panel.getByLabel(`Selecionar candidato ${number} para revisão`);
    const reaffirm = (number: number) => panel.getByLabel(`Reafirmo o plano de Primeiro Eco do candidato ${number}`);
    const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${echoLevel}` });
    for (const [slot, suffix] of suffixes.entries()) {
      await expect(candidate(slot + 1)).toBeVisible();
      await candidate(slot + 1).getByText('Identidade descritiva manual', { exact: true }).click();
      await panel.getByLabel(`Nome provisório do candidato ${slot + 1}`).fill(`NPC ${suffix.toUpperCase()}`);
    }
    const save = async (revision: number) => {
      await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
      await expect(panel.getByText(`Rascunho salvo · revisão ${revision}.`, { exact: false })).toBeVisible();
    };
    await select(1).check();
    await save(1);
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const readDraft = async () => {
      const response = await gm.request.get(draftPath);
      expect(response.status()).toBe(200);
      return response.json();
    };
    const historical = await readDraft();
    expect(historical.preview.firstEchoPlans).toHaveLength(3);
    expect((await view()).revision).toBe(before.revision);
    let returnCommand = '';
    const prepareOnly = async (number: number, suffix: string) => {
      await expect(prepare).toBeDisabled();
      await reaffirm(number).check();
      await expect(prepare).toBeEnabled();
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'),
        prepare.click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const report = await response.json();
      expect(report.candidates).toHaveLength(1);
      const request = response.request().postDataJSON();
      expect(request.initialFirstEchoes).toEqual([historical.preview.firstEchoPlans[number - 1].choice]);
      expect(report.candidates[0]).toMatchObject({ slot: number - 1, initialFirstEcho: { choice: { slot: number - 1, moment: `Momento ${suffix}`, source: `Fonte ${suffix}` } }, initialRelic: { choice: { relicId: `relic-${suffix}` } } });
      await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
    };
    const confirm = async () => {
      page.once('dialog', dialog => dialog.accept());
      const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'),
        panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click(),
      ]);
      expect(response.status(), await response.text()).toBe(200);
      const payload = response.request().postDataJSON();
      returnCommand = payload.commandId;
      expect(payload.selection.initialFirstEchoes).toEqual([historical.preview.firstEchoPlans.find((plan: { choice: { acquisition: { slot: number } } }) => plan.choice.acquisition.slot === payload.selection.initialFirstEchoes[0].acquisition.slot).choice]);
      expect((await response.json()).characters).toHaveLength(1);
    };
    await prepareOnly(1, 'a');
    const beforeA = await view();
    expect(beforeA.characters).toHaveLength(0);
    expect(beforeA.assets.relics.every((r: { bondId: string | null }) => r.bondId === null)).toBe(true);
    expect(beforeA.assets.private.ownership).toEqual(before.assets.private.ownership);
    await confirm();
    const afterA = await view();
    expect(afterA.characters).toHaveLength(1);
    expect(afterA.characters[0].name).toBe('NPC A');
    expect(afterA.characters[0].sheet.private.secrets.access.firstEcho).toBe(true);
    const firstCommand = returnCommand;
    expect(afterA.assets.relics.find((r: { id: string }) => r.id === 'relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    await changeAsset({ action: 4, relic: { ...relic('b'), name: 'Relíquia b alterada' } });
    const changed = await view();
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
    const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
    await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.')).toBeVisible();
    await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
    await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
    await expect(candidate(2).getByText('Histórico inválido para confirmação: A Relíquia diverge do plano salvo.')).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Exportar template da receita' })).toBeDisabled();
    await expect(candidate(1).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    await expect(candidate(3).getByText(/Histórico inválido para confirmação/)).toHaveCount(0);
    const refreshed = await readDraft();
    expect(refreshed.draftRevision).toBe(2);
    expect(refreshed.preview.candidates).toEqual(historical.preview.candidates);
    expect(refreshed.preview.firstEchoPlans).toEqual(historical.preview.firstEchoPlans);
    expect(refreshed.preview.relicFailures).toEqual([{ slot: 1, error: 'generation_quick_draft_content_changed' }]);
    await expect(select(1)).toBeChecked();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText('Candidato já confirmado neste rascunho; desmarque-o para continuar.', { exact: true })).toBeVisible();
    await select(1).uncheck();
    await select(2).check();
    await select(3).check();
    await save(3);
    await expect(reaffirm(2)).toBeDisabled();
    await reaffirm(3).check();
    await expect(prepare).toBeDisabled();
    await panel.getByRole('button', { name: 'Verificar pendências de confirmação' }).click();
    await expect(panel.getByText(`Candidato 2 · ${4 * echoLevel} pontos de talento pendentes`, { exact: true })).toBeVisible();
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).characters).toEqual(changed.characters);
    await select(2).uncheck();
    await save(4);
    await prepareOnly(3, 'c');
    expect((await view()).revision).toBe(changed.revision);
    expect((await view()).assets.relics).toEqual(changed.assets.relics);
    expect((await view()).assets.private.ownership).toEqual(changed.assets.private.ownership);
    await confirm();
    const final = await view();
    expect(final.characters.map((ch: { name: string }) => ch.name).sort()).toEqual(['NPC A', 'NPC C']);
    expect(final.characters.find((ch: { name: string }) => ch.name === 'NPC A')).toMatchObject({ id: afterA.characters[0].id, sheet: afterA.characters[0].sheet });
    const bound = (id: string) => final.assets.relics.find((r: { id: string }) => r.id === id);
    expect(bound('relic-a')).toMatchObject({ bearerId: afterA.characters[0].id, consent: true });
    expect(bound('relic-b')).toMatchObject({ name: 'Relíquia b alterada', bondId: null });
    expect(bound('relic-c')).toMatchObject({ bearerId: final.characters.find((ch: { name: string }) => ch.name === 'NPC C').id, consent: true });
    expect(final.assets.private.ownership).toEqual(before.assets.private.ownership);
    expect(final.assets.private.techniques).toEqual(before.assets.private.techniques);
    expect(final.assets.definitions).toHaveLength(0);
    expect(final.assets.instances).toHaveLength(0);
    expect(returnCommand).not.toBe(firstCommand);
    for (const suffix of ['a', 'c']) {
      const character = final.characters.find((ch: { name: string }) => ch.name === `NPC ${suffix.toUpperCase()}`);
      expect(character.campaignVisible).toBe(false);
      expect(character.sheet.profile.apparentRace).toBe('Humano');
      expect(character.sheet.private.racialIdentity).toMatchObject({ origin: 1, nature: 2, stage: 0 });
      expect(character.sheet.private.levelCap).toBe(10);
      expect(character.sheet.private.avatarAcquisition ?? null).toBeNull();
      expect(character.sheet.private.secrets.access.firstEcho).toBe(true);
      expect(character.sheet.resources).toMatchObject({ control: 0.8, controlLevel: 2, overload: 0 });
      const auditResponse = await gm.request.get(`${path}/audit`);
      expect(auditResponse.status()).toBe(200);
      const audit = (await auditResponse.json()).find((item: { commandId: string; action: string }) => item.commandId === (suffix === 'a' ? firstCommand : returnCommand) && item.action === 'ConfirmGeneration');
      expect(JSON.parse(audit.detail)).toEqual([{ CharacterId: character.id, CandidateId: suffix === 'a' ? 'quick-0' : 'quick-2', HistoricalFirstEcho: { Slot: suffix === 'a' ? 0 : 2, Moment: `Momento ${suffix}`, Source: `Fonte ${suffix}` } }]);
      expect(character.sheet.spent.talents).toBe(4 * echoLevel);
    }
    expect((await readDraft()).draftId).toBe(draftId);
  } finally { await gm.close(); }
});




test('gerador real: Primeiro Eco Marcial N6 confirma histórico sem Relíquia', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA Primeiro Eco Marcial ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json()).id;
    const path = `/api/campaigns/${id}`;
    const view = async () => (await (await gm.request.get(path)).json());
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
    await mode.selectOption('echo-martial', { timeout: 5000 });
    await expect(mode).toHaveValue('echo-martial');
    await panel.getByLabel('Quantidade', { exact: true }).fill('1');
    const level = panel.getByLabel('Nível', { exact: true });
    await expect(level).toHaveAttribute('max', '6');
    await level.fill('6');
    await panel.getByLabel('Momento do Primeiro Eco do candidato 1').fill('Momento Marcial');
    await panel.getByLabel('Fonte do Primeiro Eco do candidato 1').fill('Fonte Marcial');
    await expect(panel.getByRole('combobox', { name: 'Relíquia existente do candidato 1', exact: true })).toHaveCount(0);
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const candidate = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await expect(candidate.getByText(/Primeiro Eco: Marcial · Cap 6/)).toBeVisible();
    await candidate.getByText('Identidade descritiva manual', { exact: true }).click();
    await panel.getByLabel('Nome provisório do candidato 1').fill('Primeiro Eco Marcial');
    await panel.getByLabel('Selecionar candidato 1 para revisão').check();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N6' });
    await expect(prepare).toBeDisabled();
    await panel.getByLabel('Reafirmo o plano de Primeiro Eco do candidato 1').check();
    const [prepared] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'), prepare.click()]);
    expect(prepared.status(), await prepared.text()).toBe(200);
    const request = prepared.request().postDataJSON();
    const report = await prepared.json();
    expect(report.candidates[0].initialFirstEcho.choice).toEqual({ slot: 0, moment: 'Momento Marcial', source: 'Fonte Marcial' });
    expect(request.initialFirstEchoes).toEqual([{ acquisition: report.candidates[0].initialFirstEcho.choice, relic: null }]);
    expect(report.candidates[0].initialRelic).toBeUndefined();
    await expect(panel.getByRole('article', { name: 'Ficha integral 1', exact: true })).toBeVisible();
    expect(await view()).toEqual(before);
    page.once('dialog', dialog => dialog.accept());
    const [confirmed] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'), panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click()]);
    expect(confirmed.status(), await confirmed.text()).toBe(200);
    expect(confirmed.request().postDataJSON().selection.initialFirstEchoes).toEqual(request.initialFirstEchoes);
    const after = await view();
    expect(after.characters).toHaveLength(1);
    expect(after.characters[0]).toMatchObject({ name: 'Primeiro Eco Marcial', campaignVisible: false, sheet: { level: 6, profile: { apparentRace: 'Humano' }, private: { levelCap: 6, secrets: { access: { firstEcho: true, avatar: false } } }, spent: { talents: 24 } } });
    expect(after.assets.private).toEqual(before.assets.private);
  } finally { await gm.close(); }
});


test('gerador real: dois Primeiros Ecos históricos puros vinculam Inatas e auditoria por slot', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA Eco puro ${crypto.randomUUID()}` });
    expect(create.status()).toBe(200);
    const id = (await create.json()).id;
    const path = `/api/campaigns/${id}`;
    const view = async () => (await (await gm.request.get(path)).json());
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const revision = (await view()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await view()).revision).toBe(revision + 1);
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByRole('combobox', { name: 'Origem e estágio', exact: true }).selectOption('pure-goddess', { timeout: 5000 });
    const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
    await mode.selectOption('echo-supernatural', { timeout: 5000 });
    await expect(mode).toHaveValue('echo-supernatural');
    await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByLabel('Nível', { exact: true }).fill('6');
    for (const number of [1, 2]) {
      await panel.getByLabel(`Momento do Primeiro Eco do candidato ${number}`).fill(`Momento ${number}`);
      await panel.getByLabel(`Fonte do Primeiro Eco do candidato ${number}`).fill(`Fonte ${number}`);
      await expect(panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true })).toHaveCount(0);
    }
    const before = await view();
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    for (const number of [2, 1]) {
      const candidate = panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
      await expect(candidate.getByText(/Primeiro Eco: Sobrenatural · Cap 10/)).toBeVisible();
      await candidate.getByText('Identidade descritiva manual', { exact: true }).click();
      await panel.getByLabel(`Nome provisório do candidato ${number}`).fill(`Eco puro ${number}`);
      await panel.getByLabel(`Selecionar candidato ${number} para revisão`).check();
    }
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão 1.', { exact: false })).toBeVisible();
    const draftId = await panel.getByLabel('ID para reabrir').inputValue();
    const draftPath = `${path}/generation/quick-drafts/${draftId}`;
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N6' });
    for (const number of [1, 2]) await panel.getByLabel(`Reafirmo o plano de Primeiro Eco do candidato ${number}`).check();
    await expect(prepare).toBeDisabled();
    for (const number of [1, 2]) {
      const innate = panel.locator(`[aria-label="Inata do candidato ${number}"]`);
      await innate.getByLabel('Nome da Inata', { exact: true }).fill(`Inata ${number}`);
      await innate.getByLabel('Conceito da Inata', { exact: true }).fill(`Conceito ${number}`);
    }
    const [prepared] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'), prepare.click()]);
    expect(prepared.status(), await prepared.text()).toBe(200);
    const report = await prepared.json();
    expect(report.candidates.map((row: { slot: number }) => row.slot)).toEqual([0, 1]);
    for (const number of [1, 2]) {
      expect(report.candidates[number - 1]).toMatchObject({ initialFirstEcho: { choice: { slot: number - 1, moment: `Momento ${number}`, source: `Fonte ${number}` } }, initialInnate: { slot: number - 1, name: `Inata ${number}`, concept: `Conceito ${number}` } });
      await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
    }
    expect(await view()).toEqual(before);
    page.once('dialog', dialog => dialog.accept());
    const [confirmed] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'), panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click()]);
    expect(confirmed.status(), await confirmed.text()).toBe(200);
    const command = confirmed.request().postDataJSON().commandId;
    const after = await view();
    expect(after.characters).toHaveLength(2);
    expect(after.assets.relics).toHaveLength(0);
    expect(after.assets.definitions).toHaveLength(0);
    expect(after.assets.instances).toHaveLength(0);
    expect(after.assets.private.ownership).toHaveLength(2);
    expect(after.assets.private.souls).toHaveLength(2);
    expect(after.assets.private.techniques).toHaveLength(2);
    expect(after.assets.techniques).toHaveLength(2);
    const auditResponse = await gm.request.get(`${path}/audit`);
    expect(auditResponse.status()).toBe(200);
    const audit = (await auditResponse.json()).find((item: { commandId: string; action: string }) => item.commandId === command && item.action === 'ConfirmGeneration');
    const history = JSON.parse(audit.detail);
    expect(history).toHaveLength(2);
    for (const number of [1, 2]) {
      const character = after.characters.find((ch: { name: string }) => ch.name === `Eco puro ${number}`);
      // Secrets.Access is the legacy flag; managed access is derived from the asset records.
      expect(character).toMatchObject({ campaignVisible: false, sheet: { level: 6, private: { levelCap: 10, secrets: { access: { firstEcho: true, innate: false, avatar: false } } }, spent: { talents: 24 } } });
      const characterKey = character.id.replaceAll('-', '');
      const soul = after.assets.private.souls.find((item: { characterId: string }) => item.characterId === character.id);
      expect(soul).toMatchObject({ id: `g09-soul-${characterKey}`, characterId: character.id });
      const ownership = after.assets.private.ownership.find((item: { soulId: string }) => item.soulId === soul.id);
      expect(ownership).toEqual({ soulId: soul.id, techniqueId: `g09-innate-${characterKey}` });
      expect(after.assets.private.techniques.find((item: { id: string }) => item.id === ownership.techniqueId)).toMatchObject({ name: `Inata ${number}`, concept: `Conceito ${number}`, sealed: false });
      // TechniqueAccess is projected in accessibleBy: the other candidate must not have access.
      expect(after.assets.techniques.find((item: { id: string }) => item.id === ownership.techniqueId)).toMatchObject({ name: `Inata ${number}`, concept: `Conceito ${number}`, accessibleBy: [character.id] });
      expect(character.sheet.resources).toMatchObject({ control: 0.8, controlLevel: 2, overload: 0 });
      expect(history[number - 1]).toEqual({ CharacterId: character.id, CandidateId: `quick-${number - 1}`, HistoricalFirstEcho: { Slot: number - 1, Moment: `Momento ${number}`, Source: `Fonte ${number}` } });
    }
  } finally { await gm.close(); }
});

for (const variant of [{ origin: '', level: 1, quantity: 1 }, { origin: 'hybrid-divine-unawareness', level: 6, quantity: 3 }]) {
  test(`gerador real: Imortalidade histórica ${variant.origin || 'humana'} N${variant.level} preserva aquisição e Inata por slot`, async ({ browser }) => {
    const gm = await browser.newContext();
    const player = await browser.newContext();
    try {
      await login(gm.request);
      const actor = await login(player.request, 'a@dualidade.test');
      const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA Imortal ${crypto.randomUUID()}` });
      expect(create.status()).toBe(200);
      const id = (await create.json()).id;
      const path = `/api/campaigns/${id}`;
      const view = async () => (await (await gm.request.get(path)).json());
      const invite = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 9, email: actor.email });
      expect(invite.status()).toBe(200);
      expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode: (await invite.json()).inviteCode })).status()).toBe(200);
      const page = await gm.newPage();
      await page.goto(`/#campaign/${id}`);
      await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
      const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
      const revision = (await view()).revision;
      page.once('dialog', dialog => dialog.accept());
      await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
      await expect.poll(async () => (await view()).revision).toBe(revision + 1);
      await page.reload();
      await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
      if (variant.origin) await panel.getByRole('combobox', { name: 'Origem e estágio', exact: true }).selectOption(variant.origin, { timeout: 5000 });
      const mode = panel.getByRole('combobox', { name: 'Condição excepcional', exact: true });
      await mode.selectOption('immortal', { timeout: 5000 });
      await expect(mode).toHaveValue('immortal');
      await panel.getByLabel('Quantidade', { exact: true }).fill(String(variant.quantity));
      await panel.getByLabel('Nível', { exact: true }).fill(String(variant.level));
      const ages = [5, 15, 40];
      const choice = (number: number) => ({ slot: number - 1, moment: `Momento ${number}`, source: `Fonte ${number}`, ageAtAcquisition: ages[number - 1], memoriesSacrificed: true });
      for (let number = 1; number <= variant.quantity; number++) {
        await panel.getByLabel(`Momento da Imortalidade do candidato ${number}`).fill(choice(number).moment);
        await panel.getByLabel(`Fonte da Imortalidade do candidato ${number}`).fill(choice(number).source);
        await panel.getByLabel(`Idade de aquisição do candidato ${number}`).fill(String(choice(number).ageAtAcquisition));
        await panel.getByLabel(`Atesto o sacrifício memorial do candidato ${number}`).check();
        await expect(panel.getByRole('combobox', { name: `Relíquia existente do candidato ${number}`, exact: true })).toHaveCount(0);
      }
      const before = await view();
      await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
      const select = (number: number) => panel.getByLabel(`Selecionar candidato ${number} para revisão`);
      for (let number = variant.quantity; number >= 1; number--) {
        const candidate = panel.getByRole('article', { name: `Candidato ${number}`, exact: true });
        await expect(candidate.getByText(`Imortal: Sobrenatural · Cap 6 · Idade congelada: ${ages[number - 1]}`, { exact: true })).toBeVisible();
        await candidate.getByText('Identidade descritiva manual', { exact: true }).click();
        await panel.getByLabel(`Nome provisório do candidato ${number}`).fill(`Imortal ${number}`);
        if (number !== 2) await select(number).check();
      }
      const save = async (rev: number) => {
        await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
        await expect(panel.getByText(`Rascunho salvo · revisão ${rev}.`, { exact: false })).toBeVisible();
      };
      await save(1);
      expect(await view()).toEqual(before);
      const draftId = await panel.getByLabel('ID para reabrir').inputValue();
      const draftPath = `${path}/generation/quick-drafts/${draftId}`;
      const readDraft = async () => {
        const response = await gm.request.get(draftPath);
        expect(response.status()).toBe(200);
        return response.json();
      };
      const historical = await readDraft();
      expect(historical.preview.immortalPlans.map((plan: { choice: unknown }) => plan.choice)).toEqual(Array.from({ length: variant.quantity }, (_, i) => choice(i + 1)));
      expect((await player.request.get(draftPath)).status()).toBe(404);
      await expect(panel.getByRole('button', { name: 'Exportar template da receita' })).toBeDisabled();
      await expect(panel.getByText('Conhecimento inicial de Vox (opcional)', { exact: true })).toHaveCount(0);
      const prepare = panel.getByRole('button', { name: `Preparar fichas integrais N${variant.level}` });
      const prepareConfirm = async (numbers: number[]) => {
        const current = await view();
        await expect(prepare).toBeDisabled();
        for (const number of numbers) await panel.getByLabel(`Reafirmo o plano de Imortalidade do candidato ${number}`).check();
        await expect(prepare).toBeDisabled();
        for (const number of numbers) {
          const innate = panel.locator(`[aria-label="Inata do candidato ${number}"]`);
          await innate.getByLabel('Nome da Inata', { exact: true }).fill(`Inata ${number}`);
          await innate.getByLabel('Conceito da Inata', { exact: true }).fill(`Conceito ${number}`);
        }
        const [prepared] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-preview`) && response.request().method() === 'POST'), prepare.click()]);
        expect(prepared.status(), await prepared.text()).toBe(200);
        const request = prepared.request().postDataJSON();
        const command = request.immortalCommand;
        expect(command).toMatch(/^[0-9a-f-]{36}$/);
        expect(request.initialImmortals).toEqual(numbers.map(choice));
        const report = await prepared.json();
        expect(report.candidates.map((row: { slot: number }) => row.slot)).toEqual(numbers.map(number => number - 1));
        for (const [index, number] of numbers.entries()) {
          expect(report.candidates[index]).toMatchObject({ immortality: { acquisition: { commandId: command, moment: choice(number).moment, source: choice(number).source, ageAtAcquisition: ages[number - 1], memoriesSacrificed: true }, heart: 0, survival: 1, regeneration: 1, ageFrozen: true }, initialInnate: { slot: number - 1, name: `Inata ${number}`, concept: `Conceito ${number}` } });
          await expect(panel.getByRole('article', { name: `Ficha integral ${number}`, exact: true })).toBeVisible();
        }
        expect(await view()).toEqual(current);
        page.once('dialog', dialog => dialog.accept());
        const [confirmed] = await Promise.all([page.waitForResponse(response => response.url().endsWith(`${draftPath}/starter-confirm`) && response.request().method() === 'POST'), panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click()]);
        expect(confirmed.status(), await confirmed.text()).toBe(200);
        const payload = confirmed.request().postDataJSON();
        expect(payload.commandId).toBe(command);
        expect(payload.selection).toEqual(request);
        return command as string;
      };
      const firstCommand = await prepareConfirm(variant.quantity === 1 ? [1] : [1, 3]);
      const first = await view();
      const commands = new Map([[1, firstCommand], [3, firstCommand]]);
      if (variant.quantity === 3) {
        expect(first.characters.map((ch: { name: string }) => ch.name).sort()).toEqual(['Imortal 1', 'Imortal 3']);
        await page.reload();
        await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
        await panel.getByRole('button', { name: 'Listar rascunhos salvos', exact: true }).click();
        const listed = panel.getByRole('article', { name: `Rascunho ${draftId}`, exact: true });
        await expect(listed.getByText('Histórico: requer revalidação explícita antes de editar.')).toBeVisible();
        await listed.getByRole('button', { name: 'Revalidar e abrir rascunho' }).click();
        await expect(panel.getByLabel('ID para reabrir')).toHaveValue(draftId);
        const refreshed = await readDraft();
        expect(refreshed.draftRevision).toBe(2);
        expect(refreshed.preview.immortalPlans).toEqual(historical.preview.immortalPlans);
        expect(refreshed.preview.candidates).toEqual(historical.preview.candidates);
        await select(1).uncheck();
        await select(3).uncheck();
        await select(2).check();
        await save(3);
        const commandB = await prepareConfirm([2]);
        expect(commandB).not.toBe(firstCommand);
        commands.set(2, commandB);
      }
      const after = await view();
      expect(after.characters).toHaveLength(variant.quantity);
      for (const ch of first.characters) expect(after.characters.find((item: { id: string }) => item.id === ch.id)).toEqual(ch);
      expect(after.assets.private.souls).toHaveLength(variant.quantity);
      expect(after.assets.private.ownership).toHaveLength(variant.quantity);
      expect(after.assets.private.techniques).toHaveLength(variant.quantity);
      expect(after.assets.techniques).toHaveLength(variant.quantity);
      expect(after.assets.relics).toHaveLength(0);
      expect(after.assets.definitions).toHaveLength(0);
      expect(after.assets.instances).toHaveLength(0);
      const auditResponse = await gm.request.get(`${path}/audit`);
      expect(auditResponse.status()).toBe(200);
      const audits = await auditResponse.json();
      for (let number = 1; number <= variant.quantity; number++) {
        const character = after.characters.find((ch: { name: string }) => ch.name === `Imortal ${number}`);
        const command = commands.get(number);
        expect(character).toMatchObject({ campaignVisible: false, sheet: { level: variant.level, profile: { apparentRace: 'Humano' }, private: { historicalClass: 1, levelCap: 6, immortality: { acquisition: { commandId: command, moment: choice(number).moment, source: choice(number).source, ageAtAcquisition: ages[number - 1], memoriesSacrificed: true }, heart: 0, survival: 1, regeneration: 1, ageFrozen: true } }, spent: { talents: 4 * variant.level } } });
        if (variant.origin) expect(character.sheet.private.racialIdentity).toMatchObject({ origin: 1, nature: 2, stage: 0 });
        const soul = after.assets.private.souls.find((item: { characterId: string }) => item.characterId === character.id);
        const ownership = after.assets.private.ownership.find((item: { soulId: string }) => item.soulId === soul.id);
        expect(ownership).toEqual({ soulId: soul.id, techniqueId: `g09-innate-${character.id.replaceAll('-', '')}` });
        expect(after.assets.private.techniques.find((item: { id: string }) => item.id === ownership.techniqueId)).toMatchObject({ name: `Inata ${number}`, concept: `Conceito ${number}`, sealed: false });
        expect(after.assets.techniques.find((item: { id: string }) => item.id === ownership.techniqueId)).toMatchObject({ accessibleBy: [character.id] });
        expect(character.sheet.resources).toMatchObject({ control: 0.5, controlLevel: 1, overload: 0 });
        const audit = audits.find((item: { commandId: string; action: string }) => item.commandId === command && item.action === 'ConfirmGeneration');
        expect(JSON.parse(audit.detail)).toContainEqual({ CharacterId: character.id, CandidateId: `quick-${number - 1}`, HistoricalImmortality: { CommandId: command, Moment: choice(number).moment, Source: choice(number).source, AgeAtAcquisition: ages[number - 1], MemoriesSacrificed: true } });
      }
      const playerView = await player.request.get(path);
      expect(playerView.status()).toBe(200);
      expect((await playerView.json()).characters).toHaveLength(0);
    } finally { await gm.close(); await player.close(); }
  });
}

test('gerador real: biblioteca de templates guarda versões, herda por versão fixa e só muda quando o mestre pede', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(gm.request);
    const actor = await login(player.request, 'a@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA templates ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`; const templates = `${path}/generation/templates`;
    const read = async () => await (await gm.request.get(path)).json() as { revision: number };
    const command = async (action: number, data: object) => {
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await read()).revision, action, ...data });
      expect(result.status(), await result.text()).toBe(200);
      return await result.json() as { inviteCode: string };
    };
    const { inviteCode } = await command(9, { email: actor.email });
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode })).status()).toBe(200);
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const library = panel.getByRole('region', { name: 'Biblioteca de templates', exact: true });
    const save = panel.getByRole('region', { name: 'Salvar na biblioteca', exact: true });
    const item = (name: string) => library.getByRole('article', { name: `Template ${name}`, exact: true });
    const generate = async () => { await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click(); await expect(panel.getByRole('article', { name: 'Candidato 1', exact: true })).toBeVisible(); };
    const revision = (await read()).revision;
    await library.getByRole('button', { name: 'Listar templates' }).click();
    await expect(library.getByText('Nenhum template salvo.', { exact: false })).toBeVisible();

    // Um template cheio, para provar a volta completa pelo banco e pelo formulário.
    await panel.getByLabel('Nível', { exact: true }).fill('2');
    await panel.getByText('Genética probabilística (opcional)', { exact: true }).click();
    await panel.getByLabel('Potenciais e pesos (potencial;peso por linha)').fill('0,5;3\n2;1');
    await panel.getByText('Prioridades de perícias e maestrias', { exact: true }).click();
    await panel.getByLabel('Priorizar perícia Furtividade').check();
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Mínimo de FOR').fill('12');
    await panel.getByLabel('Excluir perícia Medicina').check();
    await generate();
    await save.getByLabel('Nome do template').fill('Guarda');
    await save.getByRole('button', { name: 'Salvar template' }).click();
    await expect(save.getByText('“Guarda” salvo na versão 1.')).toBeVisible();
    await expect(item('Guarda')).toContainText('sorteado (0,5 peso 3, 2 peso 1)');
    await expect(item('Guarda')).toContainText('FOR pelo menos 12, Medicina excluída');

    // Filho: só a variabilidade é dele.
    await panel.getByLabel('Variabilidade geral (0 a 1)').fill('0.5');
    await generate();
    await save.getByLabel('Nome do template').fill('Guarda instável');
    await save.getByLabel('Usar “Guarda”, versão 1, como base').check();
    const plan = save.getByRole('list', { name: 'O que será herdado' });
    await expect(plan.getByText('definido aqui')).toHaveCount(1);
    await expect(plan.getByText('Variabilidade: 0,5 (perícias 1), definido aqui')).toBeVisible();
    await save.getByRole('button', { name: 'Salvar template' }).click();
    await expect(item('Guarda instável')).toContainText('Base: “Guarda”, versão 1.');

    // Depois de recarregar, o formulário volta vazio e o template o preenche de novo.
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await library.getByRole('button', { name: 'Listar templates' }).click();
    await item('Guarda').getByRole('button', { name: 'Levar para o formulário' }).click();
    await expect(panel.getByLabel('Nível', { exact: true })).toHaveValue('2');
    for (const summary of ['Genética probabilística (opcional)', 'Prioridades de perícias e maestrias', 'Limites por atributo e perícia (opcional)', 'Opções avançadas de atributos']) await panel.getByText(summary, { exact: true }).click();
    await expect(panel.getByLabel('Potenciais e pesos (potencial;peso por linha)')).toHaveValue('0.5;3\n2;1');
    await expect(panel.getByLabel('Priorizar perícia Furtividade')).toBeChecked();
    await expect(panel.getByLabel('Mínimo de FOR')).toHaveValue('12');
    await expect(panel.getByLabel('Excluir perícia Medicina')).toBeChecked();

    // Versão 2 do pai, agora especializada e no nível 4. O filho não se mexe.
    await panel.getByLabel('Nível', { exact: true }).fill('4');
    await panel.getByRole('combobox', { name: /^Especialização/ }).selectOption('75');
    await generate();
    await save.getByLabel('Destino').selectOption({ label: 'Versão 2 de Guarda' });
    await expect(save.getByLabel('Nome do template')).toHaveValue('Guarda');
    await save.getByRole('button', { name: 'Salvar versão 2' }).click();
    await expect(save.getByText('“Guarda” salvo na versão 2.')).toBeVisible();
    await expect(item('Guarda instável')).toContainText('Já existe a versão 2; ela só entra se você pedir');
    await expect(item('Guarda instável').getByText('2 · vem de “Guarda”, versão 1')).toBeVisible();
    await item('Guarda').getByText('Versões anteriores', { exact: true }).click();
    await item('Guarda').getByRole('button', { name: 'Abrir versão' }).click();
    await expect(item('Guarda').getByRole('region', { name: 'Versão 1 de Guarda' })).toContainText('equilibrada');

    // Levar a especialização ao formulário recria os quatro seletores já preenchidos.
    await item('Guarda').getByRole('button', { name: 'Levar para o formulário' }).first().click();
    await expect(panel.getByRole('combobox', { name: /^Especialização/ })).toHaveValue('75');
    await expect(panel.getByLabel('Secundário 2')).toHaveValue('3');

    // O mestre vê o que mudaria, recusa, e só depois aceita.
    const bases = item('Guarda instável').getByRole('region', { name: 'Bases novas de Guarda instável' });
    await item('Guarda instável').getByRole('button', { name: 'Comparar com as bases novas' }).click();
    await expect(bases.getByRole('listitem')).toHaveCount(2);
    await expect(bases.getByText('Nível: 2 passa a 4')).toBeVisible();
    await bases.getByRole('button', { name: 'Manter como está' }).click();
    await expect(item('Guarda instável').getByRole('heading', { level: 4 })).toContainText('versão 1');
    await item('Guarda instável').getByRole('button', { name: 'Comparar com as bases novas' }).click();
    await bases.getByRole('button', { name: 'Salvar versão 2 com as bases novas' }).click();
    await expect(library.getByText('“Guarda instável” salvo na versão 2.', { exact: false })).toBeVisible();
    await expect(item('Guarda instável')).toContainText('Variabilidade0,5 (perícias 1) · definido aqui');
    await library.screenshot({ path: '../../.tools/generation-template-library.png' });
    await page.setViewportSize({ width: 390, height: 844 });
    for (const region of [library, save]) expect(await region.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true);
    await page.setViewportSize({ width: 1280, height: 720 });

    // Gerar com o template respeita a receita, e a biblioteca nunca muda a campanha.
    await library.getByLabel('Quantidade do lote').fill('4');
    const response = page.waitForResponse(result => result.url().endsWith('/quick-preview'));
    await item('Guarda instável').getByRole('button', { name: 'Gerar com este template' }).click();
    const made = await (await response).json() as QuickPreview;
    expect([made.level, made.variability, made.specialization, made.candidates.length]).toEqual([4, .5, 75, 4]);
    expect(made.candidates.every(row => row.attributes[0].base >= 12 && !row.skills.some(skill => skill.id === 'medicine' && skill.points > 0))).toBe(true);
    await expect(panel.getByText('4 candidatos parciais gerados.', { exact: false })).toBeVisible();
    await item('Guarda').getByRole('button', { name: 'Duplicar' }).click();
    await expect(item('Guarda (cópia)')).toBeVisible();
    await expect(item('Guarda (cópia)').getByText('Base:', { exact: false })).toHaveCount(0);
    expect((await read()).revision).toBe(revision);

    // Outra aba publicou antes: a versão antiga é recusada e nada se perde na tela.
    const guard = (await (await gm.request.get(templates)).json() as { items: { templateId: string; name: string; revision: number; recipe: { level: number } }[] }).items.find(row => row.name === 'Guarda')!;
    const own = ['origin', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'skillPriorities', 'masteryPriorities', 'limits'];
    const direct = (data: object) => post(gm.request, templates, { templateId: guard.templateId, expectedTemplateRevision: guard.revision, expectedCampaignRevision: revision,
      recipeVersion: made.recipeVersion, algorithmVersion: made.algorithmVersion, name: 'Guarda', parents: [], own, recipe: { ...guard.recipe, level: 3 }, ...data });
    expect((await direct({})).status()).toBe(200);
    await save.getByLabel('Destino').selectOption({ label: 'Versão 3 de Guarda' });
    await save.getByRole('button', { name: 'Salvar versão 3' }).click();
    await expect(save.getByRole('alert')).toContainText('já ganhou outra versão');
    await expect(save.getByLabel('Nome do template')).toHaveValue('Guarda');
    // Campo de um indivíduo no pedido derruba o pedido inteiro.
    expect((await direct({ expectedTemplateRevision: 3, recipe: { ...guard.recipe, initialRelics: [] } })).status()).toBe(400);

    // Para o jogador, a biblioteca não existe.
    for (const url of [templates, `${templates}/${guard.templateId}/revisions/1?expectedCampaignRevision=${revision}`]) expect((await player.request.get(url)).status()).toBe(404);
    expect((await post(player.request, templates, { templateId: crypto.randomUUID(), expectedTemplateRevision: 0, expectedCampaignRevision: revision, recipeVersion: made.recipeVersion,
      algorithmVersion: made.algorithmVersion, name: 'Invasor', parents: [], own, recipe: guard.recipe })).status()).toBe(404);
    expect(await (await player.request.get(path)).text()).not.toContain('Guarda');
  } finally { await gm.close(); await player.close(); }
});

test('gerador real: salvar por cima de um template nunca perde as bases dele sem o mestre pedir', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA bases ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`; const templates = `${path}/generation/templates`;
    const revision = (await (await gm.request.get(path)).json() as { revision: number }).revision;
    const recipe = { level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
    const all = ['origin', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'skillPriorities', 'masteryPriorities', 'limits'];
    const publish = async (templateId: string, expectedTemplateRevision: number, name: string, parents: object[], own: string[], change: object = {}) => {
      const saved = await post(gm.request, templates, { templateId, expectedTemplateRevision, expectedCampaignRevision: revision, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1,
        name, parents, own, recipe: { ...recipe, ...change } });
      expect(saved.status(), await saved.text()).toBe(200);
    };
    const [base, child, loose] = [crypto.randomUUID(), crypto.randomUUID(), crypto.randomUUID()];
    await publish(base, 0, 'Base', [], all); await publish(child, 0, 'Filha', [{ templateId: base, revision: 1 }], []); await publish(loose, 0, 'Solto', [], all);
    const stored = async (name: string) => (await (await gm.request.get(templates)).json() as { items: { name: string; revision: number; parents: { templateId: string; revision: number }[] }[] }).items.find(row => row.name === name)!;
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const save = panel.getByRole('region', { name: 'Salvar na biblioteca', exact: true });
    const target = save.getByLabel('Destino'); const inherits = save.getByLabel('Usar “Base”, versão 1, como base');
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    await panel.getByLabel('Nível', { exact: true }).fill('3');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await target.selectOption({ label: 'Versão 2 de Solto' });
    await expect(save.getByLabel('Nome do template')).toHaveValue('Solto');

    // Rede fora do ar e base ilegível: o destino não muda e não existe caminho para salvar a Filha sem a base.
    const baseUrl = (url: URL) => url.pathname.endsWith(`/templates/${base}/revisions/1`);
    await page.route(baseUrl, route => route.abort());
    await target.selectOption({ label: 'Versão 2 de Filha' });
    await expect(save.getByRole('alert')).toBeVisible();
    await expect(target).toHaveValue(`${loose}:1`);
    await expect(save.getByLabel('Nome do template')).toHaveValue('Solto');
    await expect(save.getByRole('button', { name: 'Salvar versão 2' })).toBeEnabled();
    await page.unroute(baseUrl);
    await page.route(baseUrl, async route => {
      const body = await (await route.fetch()).json();
      await route.fulfill({ json: { ...body, recipe: undefined, sources: undefined, problem: 'template_revision_unreadable' } });
    });
    await target.selectOption({ label: 'Versão 2 de Filha' });
    await expect(save.getByRole('alert')).toContainText('não pode ser lida');
    await expect(target).toHaveValue(`${loose}:1`);
    await target.selectOption({ label: 'Template novo' });
    await expect(save.getByRole('alert')).toHaveCount(0);
    await page.unroute(baseUrl);
    expect((await stored('Filha')).revision).toBe(1);

    // Com a base aberta, a versão nova continua citando a mesma versão dela.
    await target.selectOption({ label: 'Versão 2 de Filha' });
    await expect(inherits).toBeChecked();
    await save.getByRole('button', { name: 'Salvar versão 2' }).click();
    await expect(save.getByText('“Filha” salvo na versão 2.')).toBeVisible();
    expect((await stored('Filha')).parents.map(parent => [parent.templateId, parent.revision])).toEqual([[base, 1]]);

    // Outra aba tirou a base enquanto o destino já estava escolhido: atualizar a lista não troca a versão que será salva.
    await target.selectOption({ label: 'Versão 3 de Filha' });
    await expect(inherits).toBeChecked();
    await publish(child, 2, 'Filha', [], all, { level: 4 });
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    await expect(panel.getByRole('article', { name: 'Template Filha', exact: true }).getByRole('heading', { level: 4 })).toContainText('versão 3');
    await save.getByRole('button', { name: 'Salvar versão 3' }).click();
    await expect(save.getByRole('alert')).toContainText('já ganhou outra versão');
    expect((await stored('Filha')).revision).toBe(3);

    // Tirar a base é possível, desde que o mestre desmarque.
    await publish(child, 3, 'Filha', [{ templateId: base, revision: 1 }], []);
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    await target.selectOption({ label: 'Versão 5 de Filha' });
    await inherits.uncheck();
    await save.getByRole('button', { name: 'Salvar versão 5' }).click();
    await expect(save.getByText('“Filha” salvo na versão 5.')).toBeVisible();
    expect((await stored('Filha')).parents).toEqual([]);
    // Depois de muitas versões, qualquer uma abre pelo número.
    for (let expected = 5; expected < 13; expected++) await publish(child, expected, 'Filha', [], all, { variability: expected / 100 });
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    const article = panel.getByRole('article', { name: 'Template Filha', exact: true });
    await article.getByText('Versões anteriores', { exact: true }).click();
    await article.getByLabel('Número da versão (1 a 12)').fill('1');
    await article.getByRole('button', { name: 'Abrir versão' }).click();
    await expect(article.getByRole('region', { name: 'Versão 1 de Filha' })).toContainText('vem de “Base”, versão 1');
  } finally { await gm.close(); }
});

// D09-009 e D09-144: origem por contagem ou por peso do mestre, com a chance pedida e a que valeu.
test('gerador real: lote composto separa origem exata de origem sorteada e mostra a chance que valeu', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA origem ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const revision = (await (await gm.request.get(path)).json() as { revision: number }).revision;
    const recipe = { potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
    const own = ['origin', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'skillPriorities', 'masteryPriorities', 'limits'];
    for (const [name, change] of [['Vila', { level: 2 }], ['Corte', { level: 5, originPreset: 'pure-demon' }]] as const)
      expect((await post(gm.request, `${path}/generation/templates`, { templateId: crypto.randomUUID(), expectedTemplateRevision: 0, expectedCampaignRevision: revision, recipeVersion: 'quick-human-martial-partial-v2',
        algorithmVersion: 1, name, parents: [], own, recipe: { ...recipe, ...change } })).status()).toBe(200);
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const lot = panel.getByRole('region', { name: 'Lote composto', exact: true });
    const outcome = lot.getByRole('region', { name: 'Resultado do lote composto' });
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    for (const template of ['Vila', 'Corte']) { await lot.getByRole('combobox', { name: /^Template do grupo/ }).selectOption({ label: `${template}, versão 1` }); await lot.getByRole('button', { name: 'Adicionar grupo' }).click(); }
    await lot.getByRole('combobox', { name: /^Quantos no grupo 1/ }).selectOption('origin');
    await lot.getByRole('combobox', { name: /^Quantos no grupo 2/ }).selectOption('originWeight');
    const exact = lot.getByRole('group', { name: 'Quantos por origem no grupo 1' }), weights = lot.getByRole('group', { name: 'Peso por origem no grupo 2' });
    await expect(exact.getByLabel('Profano', { exact: false })).toHaveCount(0);
    await exact.getByLabel('Humano · Marcial').fill('2'); await exact.getByLabel('Deusa pura · Sobrenatural').fill('0');
    await weights.getByLabel('Humano · Marcial').fill('70'); await weights.getByLabel('Demônio puro racional · Sobrenatural').fill('20'); await weights.getByLabel('Deusa pura · Sobrenatural').fill('0');
    await lot.getByLabel('Quantidade do grupo 2').fill('6');
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    await expect(lot.getByRole('alert')).toContainText('zero não é aceito'); await expect(outcome).toHaveCount(0);
    await exact.getByLabel('Deusa pura · Sobrenatural').fill('1');
    await weights.getByLabel('Híbrido divino · Conflito').fill('10');
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    const village = outcome.getByRole('article', { name: 'Grupo Vila' }), court = outcome.getByRole('article', { name: 'Grupo Corte' });
    await expect(outcome.getByRole('heading', { level: 4 })).toContainText('9 de 9 candidatos gerados');
    await expect(village.getByRole('listitem')).toHaveCount(2); await expect(village).toContainText('Humano · Marcial: 2 de 2.'); await expect(village).toContainText('Deusa pura · Sobrenatural: 1 de 1.');
    const draw = court.getByRole('table', { name: 'Sorteio de origem de Corte' });
    await expect(draw.getByRole('row', { name: /^Humano/ })).toHaveText(/70%impossível neste nível0$/);
    await expect(draw.getByRole('row', { name: /^Demônio puro/ })).toHaveText(/20%100%6$/); await expect(draw.getByRole('row', { name: /^Deusa pura/ })).toHaveText(/00%peso zero, sem chance0$/);
    await expect(court).toContainText('foi dividida entre as origens possíveis');
    await outcome.screenshot({ path: '../../.tools/generation-composite-origins.png' });
    // Por HTTP: peso omitido não vira zero calado, zero escrito continua valendo, e o outro grupo não esconde a omissão.
    const good: CompositeRequest['groups'][number] = { name: 'Corte', quantity: 3, recipe: { ...recipe, level: 2 }, originWeights: [{ origin: 'human', weight: 1 }, { origin: 'pure-goddess', weight: 0 }] };
    const send = (groups: unknown[]) => post(gm.request, `${path}/generation/composite-preview`, { expectedRevision: revision, seed: '42', groups });
    for (const originWeights of [[{ origin: 'human', weight: 1 }, { origin: 'pure-goddess' }], [{ origin: 'human', weight: 1 }, { weight: 0 }]])
      expect((await send([good, { ...good, name: 'Vila', originWeights }])).status()).toBe(400);
    const kept = await send([good]); expect(kept.status()).toBe(200);
    const [zero] = (await kept.json() as CompositeResult).groups;
    expect(zero.originOdds!.map(row => [row.origin, row.weight, row.effective, row.drawn])).toEqual([['human', 1, 1, 3], ['pure-goddess', 0, 0, 0]]);
    // Nível sorteado inválido num grupo: a resposta real não traz chance para ele, e a conferência da tela concorda com ela.
    const request: CompositeRequest = { expectedRevision: revision, seed: '42', groups: [{ ...good, name: 'Torta', recipe: { ...good.recipe, levelChoices: [{ level: 1, weight: 1 }, { level: 5, weight: 1 }] } }, good] };
    const answer = await send(request.groups); expect(answer.status()).toBe(200);
    const mixed = await answer.json() as CompositeResult;
    expect(mixed.groups.map(group => group.generated)).toEqual([0, 3]); expect(mixed.groups[0].parts[0].error).toBe('invalid_generation_quick_levels');
    expect(mixed.groups[0].originOdds!.every(row => row.effective === undefined && row.drawn === 0)).toBe(true);
    expect(matchesComposite(mixed, request)).toBe(true);
    // Cada origem é um rascunho comum: a revisão abre com a origem da parte, não com a do template.
    await village.getByRole('button', { name: /Salvar e revisar Vila, Deusa pura/ }).click();
    await expect(panel.getByText('Origem: Deusa pura · Sobrenatural')).toBeVisible();
    const drafts = await (await gm.request.get(`${path}/generation/quick-drafts`)).json() as { items: unknown[] };
    expect(drafts.items).toHaveLength(1);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: lote composto respeita cotas exatas, mostra o que faltou e guarda cada parte como rascunho', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(gm.request); await login(player.request, 'a@dualidade.test');
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA lote ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const revision = (await (await gm.request.get(path)).json() as { revision: number }).revision;
    const recipe = { level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
    const own = ['origin', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'skillPriorities', 'masteryPriorities', 'limits'];
    for (const [name, change] of [['Guarda', { levelChoices: [{ level: 1, weight: 1 }, { level: 4, weight: 1 }] }], ['Bruto', { limits: { attributes: [{ kind: 0, minimum: 250 }] } }]] as const)
      expect((await post(gm.request, `${path}/generation/templates`, { templateId: crypto.randomUUID(), expectedTemplateRevision: 0, expectedCampaignRevision: revision, recipeVersion: 'quick-human-martial-partial-v2',
        algorithmVersion: 1, name, parents: [], own, recipe: { ...recipe, ...change } })).status()).toBe(200);
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const lot = panel.getByRole('region', { name: 'Lote composto', exact: true });
    const outcome = lot.getByRole('region', { name: 'Resultado do lote composto' });
    await expect(lot.getByText('Liste os templates da biblioteca')).toBeVisible();
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    const add = async (template: string) => { await lot.getByRole('combobox', { name: /^Template do grupo/ }).selectOption({ label: `${template}, versão 1` }); await lot.getByRole('button', { name: 'Adicionar grupo' }).click(); };
    await add('Guarda'); await add('Bruto'); await add('Guarda');
    await lot.getByRole('combobox', { name: /^Quantos no grupo 1/ }).selectOption('level');
    await lot.getByLabel('Níveis do grupo 1 (valor;quantidade por linha)').fill('1;2\n3;50%');
    await lot.getByRole('combobox', { name: /^Quantos no grupo 2/ }).selectOption('level');
    await lot.getByLabel('Níveis do grupo 2 (valor;quantidade por linha)').fill('1;2\n4;1');
    await lot.getByLabel('Nome do grupo 3').fill('Vigias');
    await lot.getByLabel('Quantidade do grupo 3').fill('4');
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    // Percentual não vira contagem escondida.
    await expect(lot.getByRole('alert')).toContainText('escreva as cotas como 1;3');
    await expect(outcome).toHaveCount(0);
    await lot.getByLabel('Níveis do grupo 1 (valor;quantidade por linha)').fill('1;2\n3;3');
    const response = page.waitForResponse(result => result.url().endsWith('/composite-preview'));
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    type Made = { groups: { name: string; parts: { level?: number; seed: string; preview?: QuickPreview }[] }[] };
    const made = await (await response).json() as Made;
    await expect(outcome.getByRole('heading', { level: 4 })).toContainText('10 de 12 candidatos gerados');
    await expect(outcome.getByText('Faltam 2.', { exact: false })).toBeVisible();
    const group = (name: string) => outcome.getByRole('article', { name: `Grupo ${name}`, exact: true });
    await expect(group('Guarda')).toContainText('Nível 1: 2 de 2.'); await expect(group('Guarda')).toContainText('Nível 3: 3 de 3.');
    await expect(group('Bruto')).toContainText('1 de 3'); await expect(group('Bruto')).toContainText('Nível 1: 0 de 2.');
    await expect(group('Bruto')).toContainText('Nenhum outro candidato entrou no lugar.');
    await expect(group('Vigias')).toContainText('Sorteado por peso: nível.');
    await outcome.getByText('O que muda entre as receitas', { exact: true }).click();
    await expect(outcome.getByRole('row', { name: /^Bruto/ })).toContainText('exato: 2 de N1, 1 de N4');
    await expect(outcome.getByRole('row', { name: /^Bruto/ })).toContainText('FOR pelo menos 250');
    expect(made.groups[0].parts.map(part => [part.level, part.preview!.candidates.length])).toEqual([[1, 2], [3, 3]]);
    await lot.screenshot({ path: '../../.tools/generation-composite.png' });
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await lot.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true);
    await page.setViewportSize({ width: 1280, height: 720 });

    // Revisar grava antes, com o ID da parte: salvar de novo na revisão e salvar o resto não cria um segundo rascunho dela.
    const list = async () => (await (await gm.request.get(`${path}/generation/quick-drafts`)).json() as { items: { draftId: string; draftRevision: number; quantity: number; seed: string }[] }).items;
    await group('Bruto').getByRole('button', { name: 'Salvar e revisar Bruto, Nível 4' }).click();
    await expect(panel.getByText(`1 candidatos parciais gerados. Seed ${made.groups[1].parts[1].seed}.`)).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText('Rascunho salvo · revisão', { exact: false })).toBeVisible();
    expect(await list()).toHaveLength(1);
    const reviewed = (await list())[0].draftId;

    // A rede cai no segundo rascunho depois de ele chegar ao servidor: o que já foi salvo fica, e repetir não duplica.
    let sent = 0; const drafts = (url: URL) => url.pathname.endsWith('/generation/quick-drafts');
    await page.route(drafts, async route => {
      if (route.request().method() !== 'POST') return route.continue();
      if (++sent === 2) { await route.fetch(); return route.abort(); }
      return route.continue();
    });
    await outcome.getByRole('button', { name: 'Salvar 3 rascunhos' }).click();
    await expect(lot.getByRole('alert')).toContainText('1 de 3 rascunhos salvos agora.');
    await page.unroute(drafts);
    // Enquanto a resposta estava perdida, o rascunho ganhou outra revisão por fora: continua sendo o mesmo.
    const lost = (await list()).find(item => item.seed === made.groups[0].parts[1].seed)!;
    const kept = await (await gm.request.get(`${path}/generation/quick-drafts/${lost.draftId}`)).json() as { preview: QuickPreview; review: { selected: boolean }[] };
    const { campaignRevision, seed, candidates, level, potential, energyStock, variability, specialization, primary, secondary } = kept.preview;
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: lost.draftId, expectedDraftRevision: 1, recipeVersion: kept.preview.recipeVersion, algorithmVersion: kept.preview.algorithmVersion,
      masteryBudgetVersion: kept.preview.masteryBudgetVersion, recipe: { expectedRevision: campaignRevision, seed, quantity: candidates.length, level, potential, energyStock, variability, specialization, primary, secondary },
      review: kept.review.map(row => ({ ...row, selected: true })) })).status()).toBe(200);
    await outcome.getByRole('button', { name: 'Salvar 2 rascunhos' }).click();
    await expect(lot.getByText('2 rascunhos salvos.', { exact: false })).toBeVisible();
    const expected = made.groups.flatMap(row => row.parts).filter(part => part.preview).map(part => [part.seed, part.preview!.candidates.length]).sort();
    expect((await list()).map(item => [item.seed, item.quantity]).sort()).toEqual(expected);
    expect((await list()).find(item => item.draftId === lost.draftId)!.draftRevision).toBe(2);
    await group('Guarda').getByRole('button', { name: 'Abrir rascunho de Guarda, Nível 3' }).click();
    await expect(panel.getByText(`3 candidatos parciais gerados. Seed ${made.groups[0].parts[1].seed}.`)).toBeVisible();
    await expect(panel.locator('input[value="Guarda 3"]')).toHaveCount(1);

    // Gerar o mesmo lote outra vez, até depois de a campanha mudar, reconhece os quatro rascunhos.
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    await expect(outcome.getByRole('button', { name: /^Abrir rascunho/ })).toHaveCount(4);
    await expect(outcome.getByRole('button', { name: /^Salvar/ })).toHaveCount(0);
    await expect(outcome.getByText(reviewed, { exact: false })).toBeVisible();

    // Tirar um grupo e gerar de novo não muda os candidatos dos outros, e a campanha não se mexeu.
    await lot.getByRole('button', { name: 'Remover grupo 2' }).click();
    const again = page.waitForResponse(result => result.url().endsWith('/composite-preview'));
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    expect((await (await again).json() as Made).groups).toEqual([made.groups[0], made.groups[2]]);
    await expect(outcome.getByRole('heading', { level: 4 })).toContainText('9 de 9');
    // Bruto saiu do lote, mas o rascunho dele não sumiu.
    await expect(outcome.getByText('1 rascunho salvo de um lote anterior continua guardado', { exact: false })).toBeVisible();
    const state = await (await gm.request.get(path)).json() as { revision: number; characters: unknown[] };
    expect([state.revision, state.characters.length]).toEqual([revision, 0]);
    expect((await post(player.request, `${path}/generation/composite-preview`, { expectedRevision: revision, seed: '1', groups: [{ name: 'Invasor', quantity: 1, recipe }] })).status()).toBe(404);
    // A campanha muda: gerar de novo reconhece os rascunhos, avisa que pedem revalidação e continua sem duplicar.
    expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 0, name: 'Alguém' })).status()).toBe(200);
    await expect(outcome.getByText('A campanha mudou depois deste lote.', { exact: false })).toBeVisible();
    await lot.getByRole('button', { name: 'Gerar lote composto' }).click();
    await expect(outcome.getByText('A campanha mudou depois deste lote.', { exact: false })).toHaveCount(0);
    await expect(outcome.getByText('Salvo antes de a campanha mudar', { exact: false })).toHaveCount(3);
    await expect(outcome.getByRole('button', { name: /^Salvar/ })).toHaveCount(0);
    expect(await list()).toHaveLength(4);
  } finally { await gm.close(); await player.close(); }
});

async function equipmentTable(gm: BrowserContext) {
  await login(gm.request);
  const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA equipamento ${crypto.randomUUID()}` });
  const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
  type World = { revision: number; characters: { id: string; name: string }[]; assets: { items: { modelId: string; ownerCharacterId: string; exactIntegrity: number | null }[]; models: { id: string; maximumIntegrity: number }[] } };
  const view = async () => await (await gm.request.get(path)).json() as World;
  const command = async (body: object) => expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, ...body })).status()).toBe(200);
  const sword = (key: string, name: string, rarity: number, weightKg = 1) => ({ id: key, version: '1', name, kind: 0, source: 'Fixture', verified: true, visibility: 0, weightKg, maximumIntegrity: 100, rarity, interaction: '', description: '',
    weapon: { family: 'swords', dice: [{ count: 1, sides: 6 }], allowedAttributes: [0], reachMetres: 1, hands: 1, requirements: '', effects: '' } });
  await command({ action: 19, assetChange: { action: 0, reason: 'Fixture', catalog: { items: [sword('qa-common', 'Espada comum QA', 0), sword('qa-legend', 'Espada lendária QA', 4), sword('qa-anvil', 'Bigorna QA', 0, 9000), { ...sword('qa-heavy', 'Montante QA', 0), weapon: { ...sword('qa-heavy', '', 0).weapon, dice: [{ count: 1, sides: 12 }] } },
    { id: 'qa-pack', version: '1', name: 'Ferramenta QA', kind: 5, source: 'Fixture', verified: true, visibility: 0, weightKg: 1, maximumIntegrity: 20, rarity: 0, interaction: '', description: '' }] } } });
  const page = await gm.newPage();
  await page.goto(`/#campaign/${id}`);
  await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
  const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
  const before = (await view()).revision;
  page.once('dialog', dialog => dialog.accept());
  await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
  await expect.poll(async () => (await view()).revision).toBe(before + 1);
  // O aviso de revisão nova chega por outro canal e pode atrasar: rascunho salvo numa revisão que a tela ainda não viu é tratado como mesa mudada.
  await page.reload();
  await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
  return { id, path, page, panel, view, sets: panel.getByRole('region', { name: 'Conjuntos de equipamento' }) };
}

// D09-082, 083, 086 e 094: pesos só os digitados, conjunto reutilizável com versões, e nada entregue antes da confirmação.
test('gerador real: raridade usa os pesos do mestre e o conjunto de equipamento é reutilizável sem entregar nada', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(player.request, 'a@dualidade.test');
    const { path, page, panel, view, sets } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '7', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Patrulheiro ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ });
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).check();
    const add = async (key: string, place: string) => {
      await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify([key, '1']));
      await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption(place);
      await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    };
    await add('qa-pack', '0'); await add('qa-common', '1'); await add('qa-legend', '1'); await add('qa-anvil', '1');

    // Peso em branco para tudo: nem prepara, nem guarda.
    await panel.getByRole('checkbox', { name: 'Digitar pesos por raridade' }).check();
    await panel.getByLabel('Peso de Raridade 0 (comum)').fill('0');
    await expect(panel.getByText('Nenhum peso é suposto.', { exact: false })).toBeVisible();
    await expect(sets.getByRole('button', { name: 'Salvar conjunto' })).toHaveCount(0);
    await prepare.click();
    await expect(panel.getByText('Digite o peso de cada raridade indicada', { exact: false })).toBeVisible();
    await expect(full).toHaveCount(0);

    // Comum fora do sorteio: só a lendária ou a mão vazia, com as chances à vista. A bigorna nunca cabe.
    await panel.getByLabel('Peso de Raridade 4 (lendária)').fill('1000000');
    const response = page.waitForResponse(result => result.url().endsWith('/starter-preview'));
    await prepare.click();
    const sent = (await response).request().postDataJSON() as { assistedRarityWeights: object[] };
    expect(sent.assistedRarityWeights).toEqual([{ rarity: 0, weight: 0 }, { rarity: 4, weight: 1000000 }]);
    await expect(full).toHaveCount(3);
    await expect(full.getByText('Espada lendária QA · 1 un.', { exact: false })).toHaveCount(3);
    await full.first().getByText('Chances deste sorteio').click();
    await expect(full.first().getByText('Mão principal: Espada lendária QA, mais de 99,99%')).toBeVisible();
    await expect(full.first().getByText('Mão principal: Espada comum QA, 0%')).toBeVisible();
    await expect(full.first().getByText('Mão principal: vazia, menos de 0,01%')).toBeVisible();

    // D09-162: travada, a lendária do primeiro fica mesmo com os pesos invertidos; os outros dois seguem no sorteio.
    const lock = full.first().getByRole('button', { name: 'Travar mão principal' });
    await lock.click(); await expect(full.first().getByRole('button', { name: 'Destravar mão principal' })).toHaveAttribute('aria-pressed', 'true');
    await panel.getByLabel('Peso de Raridade 0 (comum)').fill('1000000'); await panel.getByLabel('Peso de Raridade 4 (lendária)').fill('0');
    await expect(panel.getByRole('list', { name: 'Posições travadas' })).toContainText('Candidato 1, Mão principal: Espada lendária QA');
    await prepare.click(); await expect(full).toHaveCount(3);
    await expect(full.first().getByText('Espada lendária QA · 1 un.', { exact: false })).toBeVisible(); await expect(full.getByText('Espada comum QA · 1 un.', { exact: false })).toHaveCount(2);
    await full.first().scrollIntoViewIfNeeded(); await full.first().screenshot({ path: '../../.tools/generation-equipment-lock.png' });
    await panel.getByRole('button', { name: 'Destravar mão principal do candidato 1' }).click(); await expect(full).toHaveCount(0);
    await prepare.click(); await expect(full.getByText('Espada comum QA · 1 un.', { exact: false })).toHaveCount(3);
    await panel.getByLabel('Peso de Raridade 0 (comum)').fill('0'); await panel.getByLabel('Peso de Raridade 4 (lendária)').fill('1000000');

    // D09-032: a arma do catálogo preenche o atributo que a escolha inteligente vai seguir, sem entrar no equipamento.
    await panel.getByText('Ajustes da escolha inteligente', { exact: true }).click();
    await panel.getByLabel('Montar em torno de uma arma do catálogo (opcional)').selectOption({ label: 'Espada comum QA (1)' });
    await expect(panel.getByLabel('Atributo do ataque')).toHaveValue('0'); await expect(panel.getByText('Atributo e maestria preenchidos com os desta arma.', { exact: false })).toBeVisible();
    // D09-031: capacidade também serve de âncora, e só preenche o atributo que a regra dela usa.
    await panel.getByLabel('Montar em torno de uma capacidade ou técnica (opcional)').selectOption({ label: 'Strahl' });
    await expect(panel.getByLabel('Atributo do ataque')).toHaveValue('5'); await expect(panel.getByText('Isto não ensina a capacidade', { exact: false })).toBeVisible();
    await panel.getByLabel('Montar em torno de uma capacidade ou técnica (opcional)').selectOption({ label: 'Nenhuma' });
    await panel.getByLabel('Montar em torno de uma arma do catálogo (opcional)').selectOption({ label: 'Nenhuma' });
    await panel.getByLabel('Montar em torno de uma arma do catálogo (opcional)').selectOption({ label: 'Espada comum QA (1)' });
    await expect(panel.getByLabel('Atributo do ataque')).toHaveValue('0');

    // Guardar, mudar, guardar outra versão. Nenhuma delas cria item nem personagem.
    await sets.getByLabel('Nome do conjunto').fill('Patrulha');
    await sets.getByRole('button', { name: 'Salvar conjunto' }).click();
    await expect(sets.getByText('“Patrulha” salvo na versão 1.', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Usar um conjunto guardado como base' }).click();
    await panel.getByLabel('Montar em torno de um conjunto guardado (opcional)').selectOption({ label: 'Patrulha' }); await expect(panel.getByText('Conjunto lido.', { exact: false })).toBeVisible();
    await expect(panel.getByLabel('Atributo do ataque')).toHaveValue('0');
    await panel.getByLabel('Peso de Raridade 0 (comum)').fill('3');
    await panel.getByLabel('Peso de Raridade 4 (lendária)').fill('0');
    await expect(full).toHaveCount(0);
    await sets.getByRole('combobox', { name: 'Destino do conjunto' }).selectOption({ label: 'Versão 2 de Patrulha' });
    await sets.getByRole('button', { name: 'Salvar versão 2 do conjunto' }).click();
    const card = sets.getByRole('article', { name: 'Conjunto Patrulha' });
    await expect(card.getByText('Raridade 0 (comum) peso 3, Raridade 4 (lendária) peso 0', { exact: false })).toBeVisible();
    await card.getByText('Versões anteriores').click();
    await card.getByRole('button', { name: 'Abrir versão' }).click();
    await sets.screenshot({ path: '../../.tools/generation-equipment-sets.png' });
    expect(await view()).toMatchObject({ revision, characters: [] });

    // Usar a versão antiga devolve exatamente o que foi guardado, no lugar da escolha atual.
    await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).uncheck();
    await expect(panel.getByRole('button', { name: /^Remover equipamento/ })).toHaveCount(0);
    await card.getByRole('button', { name: 'Usar “Patrulha”, versão 1' }).click();
    await expect(panel.getByRole('button', { name: /^Remover equipamento/ })).toHaveCount(4);
    await expect(panel.getByLabel('Peso de Raridade 0 (comum)')).toHaveValue('0');
    await expect(panel.getByLabel('Peso de Raridade 4 (lendária)')).toHaveValue('1000000');
    expect((await view()).characters).toHaveLength(0);
    await prepare.click();
    await expect(full).toHaveCount(3);
    await panel.getByText('Raridade no sorteio').locator('..').screenshot({ path: '../../.tools/generation-equipment-weights.png' });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(3);
    const world = await view();
    for (const character of world.characters)
      expect(world.assets.items.filter(item => item.ownerCharacterId === character.id).map(item => item.modelId).sort()).toEqual(['qa-legend', 'qa-pack']);

    // O jogador não alcança a biblioteca, e o mestre continua com as duas versões.
    expect((await player.request.get(`${path}/generation/equipment-sets`)).status()).toBe(404);
    const library = await (await gm.request.get(`${path}/generation/equipment-sets`)).json() as { items: { name: string; revision: number }[] };
    expect(library.items).toEqual([expect.objectContaining({ name: 'Patrulha', revision: 2 })]);
  } finally { await gm.close(); await player.close(); }
});

// O que falta no pedido não é adivinhado, e a versão 1 continua ao alcance da tela depois de muitas outras.
test('gerador real: conjunto de equipamento recusa campo ausente e abre qualquer versão antiga', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, panel, view, sets } = await equipmentTable(gm);
    const world = await view();
    // Campo ausente não vira zero, mochila nem modo manual: pela API de verdade, o pedido inteiro é recusado e nada é gravado.
    const item = { modelId: 'qa-legend', version: '1', placement: 1, quantity: 1 }, weight = { rarity: 4, weight: 1 };
    const without = (value: object, field: string) => Object.fromEntries(Object.entries(value).filter(([key]) => key !== field));
    const saveRecipe = (recipe: object, setId = crypto.randomUUID() as string) => post(gm.request, `${path}/generation/equipment-sets`, { setId, expectedSetRevision: 0, expectedCampaignRevision: world.revision, name: 'Incompleto', recipe });
    const listed = async () => ((await (await gm.request.get(`${path}/generation/equipment-sets`)).json()) as { items: object[] }).items.length;
    const other = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: other, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: world.revision, seed: '7', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Incompleto' }] })).status()).toBe(200);
    const prepareWith = (weights: object[]) => post(gm.request, `${path}/generation/quick-drafts/${other}/starter-preview`, { expectedDraftRevision: 1, expectedCampaignRevision: world.revision,
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Incompleto' }], equipment: [item], assistedEquipment: true, assistedRarityWeights: weights });
    const incomplete = {
      'preparar sem weight': () => prepareWith([without(weight, 'weight')]),
      'preparar sem rarity': () => prepareWith([weight, { weight: 1 }]),
      'guardar sem weight': () => saveRecipe({ assisted: true, items: [item], rarityWeights: [without(weight, 'weight')] }),
      'guardar sem rarity': () => saveRecipe({ assisted: true, items: [item], rarityWeights: [weight, { weight: 1 }] }),
      'guardar sem assisted': () => saveRecipe({ items: [item] }),
      'guardar sem placement': () => saveRecipe({ assisted: false, items: [without(item, 'placement')] }),
    };
    const accepted: string[] = [];
    for (const [name, send] of Object.entries(incomplete)) { const status = (await send()).status(); if (status !== 400) accepted.push(`${name}: ${status}`); }
    expect(accepted).toEqual([]);
    expect([await listed(), await view()]).toEqual([0, world]);
    // Zero escrito é uma escolha e continua valendo; quantidade omitida continua sendo 1.
    expect((await prepareWith([{ rarity: 4, weight: 0 }])).status()).toBe(200);
    expect((await saveRecipe({ assisted: true, items: [without(item, 'quantity')], rarityWeights: [{ rarity: 4, weight: 0 }] })).status()).toBe(200);

    // 23 versões, cada uma com o próprio peso.
    const long = crypto.randomUUID();
    for (let version = 1; version <= 23; version++)
      expect((await post(gm.request, `${path}/generation/equipment-sets`, { setId: long, expectedSetRevision: version - 1, expectedCampaignRevision: world.revision, name: 'Arsenal', recipe: { assisted: true, items: [item], rarityWeights: [{ rarity: 4, weight: 100 + version }] } })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(other);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await sets.getByRole('button', { name: 'Listar conjuntos' }).click();
    const card = sets.getByRole('article', { name: 'Conjunto Arsenal' });
    await card.getByText('Versões anteriores').click();
    const number = card.getByLabel('Número da versão (1 a 22)');
    await expect(number).toHaveValue('22');
    await number.fill('1');
    await card.getByRole('button', { name: 'Abrir versão' }).click();
    const old = card.getByRole('region', { name: 'Versão 1 de Arsenal' });
    await expect(old.getByText('Raridade 4 (lendária) peso 101', { exact: false })).toBeVisible();
    await card.screenshot({ path: '../../.tools/generation-equipment-versions.png' });
    await old.getByRole('button', { name: 'Usar “Arsenal”, versão 1' }).click();
    await expect(panel.getByLabel('Peso de Raridade 4 (lendária)')).toHaveValue('101');
    expect(await view()).toEqual(world);
  } finally { await gm.close(); }
});

// D09-126, 128 e 129: as contas são do servidor, para as fichas da tela, contra números do mestre, e não mudam nada.
test('gerador real: contas de combate leem a ficha preparada sem rolar, gravar nem ordenar', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(player.request, 'a@dualidade.test');
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '5', quantity: 2, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Sentinela ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const scenario = panel.getByRole('region', { name: 'Contas de combate' });
    await expect(scenario).toHaveCount(0);

    // Sem arma: a defesa tem conta e o ataque diz por que não tem.
    await prepare.click(); await expect(scenario).toBeVisible();
    const calculate = scenario.getByRole('button', { name: 'Fazer as contas' });
    await calculate.click(); await expect(scenario.getByRole('alert')).toContainText('Digite a defesa do alvo');
    // O oponente de referência só preenche os campos; quem calcula e ajusta é o mestre.
    const fill = scenario.getByRole('button', { name: 'Preencher os campos' });
    await fill.click(); await expect(scenario.getByRole('alert')).toContainText('do nível 1 ao 10');
    await scenario.getByLabel('Nível do oponente').fill('2'); await fill.click();
    await expect(scenario.getByText('Preenchido com um oponente de nível 2 e Potencial 1: parado 19, esquiva 20', { exact: false })).toBeVisible();
    await expect(scenario.getByLabel('Defesa do alvo')).toHaveValue('20'); await expect(scenario.getByLabel('HP atual do alvo (opcional)')).toHaveValue('180');
    await expect(scenario.getByLabel('Bônus total de quem ataca o NPC')).toHaveValue('7'); await expect(scenario.getByRole('group', { name: 'Resultado das contas' })).toHaveCount(0);
    await scenario.getByLabel('HP atual do alvo (opcional)').fill(''); await scenario.getByLabel('Bônus total de quem ataca o NPC').fill('');
    await scenario.getByLabel('Defesa do alvo').fill('14,5'); await calculate.click();
    await expect(scenario.getByRole('alert')).toContainText('Use números inteiros');
    await scenario.getByLabel('Defesa do alvo').fill('14'); await calculate.click();
    await expect(scenario.getByText('Sem arma nas mãos', { exact: false })).toHaveCount(2);
    await expect(scenario.getByText(/escapa de/)).toHaveCount(0);

    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify(['qa-legend', '1']));
    await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
    await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    await expect(scenario).toHaveCount(0);
    await prepare.click(); await expect(scenario.getByLabel('Defesa do alvo')).toHaveValue('');
    await scenario.getByLabel('Defesa do alvo').fill('14'); await scenario.getByLabel('HP atual do alvo (opcional)').fill('5'); await scenario.getByLabel('Bônus total de quem ataca o NPC').fill('6');
    const before = await view();
    const answered = page.waitForResponse(response => response.url().endsWith(`/quick-drafts/${draft}/starter-scenario`));
    await calculate.click(); const response = await answered; expect(response.status(), await response.text()).toBe(200);
    const made = await response.json() as { candidates: { slot: number; report: { weapons: { hit: number; expected: number }[]; defenses: { dodge: number; evasion: { dodge: number } } } }[] };
    expect(made.candidates.map(row => row.slot)).toEqual([0, 1]);
    const local = (value: number) => value.toLocaleString('pt-BR', { maximumFractionDigits: 2 }), percent = (value: number) => value.toLocaleString('pt-BR', { style: 'percent' });
    for (const { slot, report } of made.candidates) {
      const card = scenario.getByRole('article', { name: `Contas do candidato ${slot + 1}`, exact: true });
      await expect(card.getByRole('list', { name: 'Ataque' }).getByRole('listitem')).toHaveCount(1);
      await expect(card).toContainText(`Espada lendária QA (Mão principal, FOR): acerta ${percent(report.weapons[0].hit)}, crítico 5%`); await expect(card).toContainText(`média de ${local(report.weapons[0].expected)} por golpe`);
      await expect(card).toContainText('sem passar do HP digitado'); await expect(card).toContainText(`Esquiva: ${local(report.defenses.dodge)}, escapa de ${percent(report.defenses.evasion.dodge)}`);
    }
    await scenario.screenshot({ path: '../../.tools/generation-scenario.png' });
    expect(await view()).toEqual(before);
    const body = response.request().postDataJSON() as object;
    expect((await post(player.request, `${path}/generation/quick-drafts/${draft}/starter-scenario`, body)).status()).toBe(404);
    expect((await post(gm.request, `${path}/generation/quick-drafts/${draft}/starter-scenario`, { ...body, scenario: {} })).status()).toBe(400);

    // D09-130: vários turnos repetem o golpe, e a Energy é paga rodada a rodada com sobrecarga.
    await scenario.getByLabel('Custo de Energy por turno (opcional)').fill('20'); await calculate.click();
    await expect(scenario.getByRole('alert')).toContainText('precisam da quantidade de turnos');
    await scenario.getByLabel('Turnos seguidos (opcional, até 20)').fill('3'); await calculate.click();
    const lasting = scenario.getByRole('article', { name: 'Contas do candidato 1', exact: true });
    await expect(lasting.getByRole('list', { name: 'Ataque' })).toContainText(/Em 3 turnos, com um golpe por turno: .+ Chance de já ter derrubado, turno a turno: 1º .+, 2º .+, 3º/);
    await expect(lasting).toContainText('Aguenta os 3 turnos.'); await expect(lasting.getByRole('list', { name: 'Energy por turno' }).getByRole('listitem')).toHaveCount(3);
    await scenario.screenshot({ path: '../../.tools/generation-scenario-turns.png' });
    expect(await view()).toEqual(before);

    // Mudar um número apaga o resultado velho; a confirmação continua valendo.
    await scenario.getByLabel('Defesa do alvo').fill('15'); await expect(scenario.getByRole('group', { name: 'Resultado das contas' })).toHaveCount(0);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(2);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

// D09-150: a comparação mostra o que já está nas fichas preparadas, sem ordenar, somar nem mudar o que será confirmado.
test('gerador real: fichas integrais lado a lado repetem a ficha e não mudam nada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '5', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Vigia ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify(['qa-legend', '1']));
    await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
    await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    const answered = page.waitForResponse(response => response.url().endsWith(`/quick-drafts/${draft}/starter-preview`));
    await panel.getByRole('button', { name: 'Preparar fichas integrais N2' }).click();
    const report = await (await answered).json() as { candidates: { slot: number; hp: number; talents: { name: string; version: string }[] }[] };
    const before = await view();
    let sent = 0; page.on('request', request => { if (request.method() === 'POST') sent++; });

    const compare = panel.locator('details').filter({ has: page.getByText('Comparar fichas integrais lado a lado', { exact: true }) }).last();
    await compare.getByText('Comparar fichas integrais lado a lado', { exact: true }).click();
    const talents = compare.getByRole('region', { name: 'Fichas integrais: talentos' });
    await expect(talents.getByRole('columnheader')).toHaveText(['Propriedade', 'Candidato 1 · Vigia 0', 'Candidato 2 · Vigia 1', 'Candidato 3 · Vigia 2']);
    // Os três têm a mesma espada: some da lista de diferenças e volta quando o mestre pede tudo.
    await expect(compare.getByRole('row', { name: /^Espada lendária QA/ })).toHaveCount(0);
    await compare.getByLabel('Mostrar também o que é igual em todas').check();
    await expect(compare.getByRole('row', { name: /^Espada lendária QA \(1\), Mão principal( 1 un\., Integridade [\d.]+){3}$/ })).toBeVisible();
    for (const name of new Set(report.candidates.flatMap(row => row.talents.map(talent => `${talent.name} (${talent.version})`))))
      await expect(talents.getByRole('row').filter({ has: page.getByRole('rowheader', { name, exact: true }) }).getByRole('cell'))
        .toHaveText(report.candidates.map(row => row.talents.some(talent => `${talent.name} (${talent.version})` === name) ? 'tem' : 'não tem'));
    const values = compare.getByRole('region', { name: 'Fichas integrais: recursos e pontos' });
    await expect(values.getByRole('row').filter({ has: page.getByRole('rowheader', { name: 'HP atual', exact: true }) }).getByRole('cell')).toHaveText(report.candidates.map(row => row.hp.toLocaleString('pt-BR', { maximumFractionDigits: 4 })));
    await compare.screenshot({ path: '../../.tools/generation-prepared-comparison.png' });

    // A escolha não segue a ordem do clique, e uma ficha só não é comparação.
    await compare.getByRole('checkbox', { name: 'Candidato 1 · Vigia 0' }).uncheck(); await compare.getByRole('checkbox', { name: 'Candidato 2 · Vigia 1' }).uncheck();
    await expect(compare.getByRole('status')).toContainText('Escolhidas agora: 1'); await expect(compare.getByRole('table')).toHaveCount(0);
    await compare.getByRole('checkbox', { name: 'Candidato 1 · Vigia 0' }).check();
    await expect(talents.getByRole('columnheader')).toHaveText(['Propriedade', 'Candidato 1 · Vigia 0', 'Candidato 3 · Vigia 2']);
    expect([sent, await view()]).toEqual([0, before]);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
    await page.setViewportSize({ width: 1280, height: 900 });

    // Comparar duas não tira a terceira da confirmação.
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(3);
  } finally { await gm.close(); }
});

// D09-091: peça que começa gasta é escolha do mestre, vai do conjunto à cópia do NPC e nunca é corrigida em silêncio.
test('gerador real: integridade inicial digitada chega à cópia do NPC e em branco é a máxima', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view, sets } = await equipmentTable(gm);
    const { revision, assets } = await view();
    const maximum = assets.models.find(item => item.id === 'qa-legend')!.maximumIntegrity;
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '5', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Veterano' }] })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    const model = panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }), integrity = panel.getByLabel(/^Integridade inicial \(opcional, máxima/);
    const add = panel.getByRole('button', { name: 'Adicionar equipamento inicial' });
    await model.selectOption(JSON.stringify(['qa-legend', '1']));
    await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
    for (const wrong of ['0', '-3', String(maximum + 1), 'metade']) { await integrity.fill(wrong); await expect(add).toBeDisabled(); }
    await expect(panel.getByText('Digite um valor maior que zero e até a máxima do modelo', { exact: false })).toBeVisible();
    await integrity.fill('12,5'); await add.click();
    await expect(integrity).toHaveValue('');
    await model.selectOption(JSON.stringify(['qa-pack', '1'])); await add.click();
    await expect(panel.getByText('Integridade inicial 12,5', { exact: false })).toHaveCount(1);

    // O conjunto guarda o número e devolve a mesma escolha.
    await sets.getByLabel('Nome do conjunto').fill('Gasto');
    await sets.getByRole('button', { name: 'Salvar conjunto' }).click();
    const card = sets.getByRole('article', { name: 'Conjunto Gasto' });
    await expect(card.getByText('Integridade inicial 12,5', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Remover equipamento 1' }).click(); await panel.getByRole('button', { name: 'Remover equipamento 1' }).click();
    await card.getByRole('button', { name: 'Usar “Gasto”, versão 1' }).click();
    await expect(panel.getByRole('button', { name: /^Remover equipamento/ })).toHaveCount(2);

    await panel.getByRole('button', { name: 'Preparar fichas integrais N2' }).click();
    const full = panel.getByRole('article', { name: 'Ficha integral 1', exact: true });
    await expect(full).toContainText(`Mão principal · Integridade 12,5 de ${maximum.toLocaleString('pt-BR')}`);
    await panel.screenshot({ path: '../../.tools/generation-initial-integrity.png' });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(1);
    const world = await view(), items = world.assets.items.filter(item => item.ownerCharacterId === world.characters[0].id);
    expect(items.map(item => [item.modelId, item.exactIntegrity]).sort()).toEqual([['qa-legend', 12.5], ['qa-pack', assets.models.find(item => item.id === 'qa-pack')!.maximumIntegrity]]);
  } finally { await gm.close(); }
});

// Integridade 0 é peça destruída: a tela não pode mostrar zero para um valor positivo, por menor que seja.
test('gerador real: integridade minúscula vinda do conjunto aparece inteira até a cópia do NPC', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view, sets } = await equipmentTable(gm);
    const { revision } = await view();
    const save = (integrity: number) => post(gm.request, `${path}/generation/equipment-sets`, { setId: crypto.randomUUID(), expectedSetRevision: 0, expectedCampaignRevision: revision, name: 'Por um fio',
      recipe: { assisted: false, items: [{ modelId: 'qa-legend', version: '1', placement: 1, quantity: 1, integrity }] } });
    expect((await save(.00001)).status()).toBe(200);
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '5', quantity: 2, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Fio ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await sets.getByRole('button', { name: 'Listar conjuntos' }).click();
    const card = sets.getByRole('article', { name: 'Conjunto Por um fio' });
    await expect(card).toContainText('Integridade inicial 0,00001');
    await card.getByRole('button', { name: 'Usar “Por um fio”, versão 1' }).click();
    await panel.getByRole('button', { name: 'Preparar fichas integrais N2' }).click();
    await expect(panel.getByRole('article', { name: 'Ficha integral 1', exact: true })).toContainText('Mão principal · Integridade 0,00001 de 100');
    await panel.getByText('Comparar fichas integrais lado a lado', { exact: true }).click();
    await panel.getByLabel('Mostrar também o que é igual em todas').check();
    const comparison = panel.getByRole('region', { name: 'Fichas integrais: equipamento' });
    await expect(comparison.getByRole('cell', { name: '1 un., Integridade 0,00001', exact: true })).toHaveCount(2);
    // Sem preparo de Vox não é o mesmo que nenhum Vox aprendido.
    await expect(panel.getByText('Estas fichas foram preparadas sem Vox inicial, então não há o que comparar.')).toBeVisible(); await expect(panel.getByText('Nenhum Vox aprendido', { exact: false })).toHaveCount(0);
    await comparison.screenshot({ path: '../../.tools/generation-tiny-integrity.png' });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(2);
    expect((await view()).assets.items.map(item => item.exactIntegrity)).toEqual([.00001, .00001]);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); }
});

// O catálogo é sintético. A prévia mostra o conjunto, nada é comprado, e o NPC criado recebe exatamente o que estava na tela.
test('gerador real: cibernética sorteada aparece na prévia e chega igual ao corpo do NPC', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const implant = (key: string, occupies?: string[]) => ({ id: key, version: '1', name: `Implante ${key}`, kind: 1, source: 'Fixture', rarities: [0, 1], integration: 40, basePrice: 100, verified: true, properties: [], ...(occupies && { occupies }) });
    const imported = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 29, cyberChange: { action: 0, reason: 'Fixture', catalog: {
      models: [{ id: 'so', version: '1', name: 'Sistema QA', kind: 0, source: 'Fixture', rarities: [0, 1], integration: 100, basePrice: 1000, verified: true, architecture: 0, charge: 100, properties: [] }, implant('um', ['braço']), implant('dois', ['braço']), implant('três')] } } });
    expect(imported.status(), await imported.text()).toBe(200);
    await page.reload(); await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: (await view()).revision, seed: '5', quantity: 2, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Cromado ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft); await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Cibernética dos NPCs', { exact: true }).click(); await panel.getByLabel('Sortear sistema e implantes do catálogo da campanha').check();
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' }), full = panel.getByRole('article', { name: /^Ficha integral/ });

    await panel.getByLabel('Preço máximo do conjunto de cada NPC em CR, opcional').fill('-1'); await expect(panel.getByText('O teto de preço da cibernética não pode ser negativo.')).toBeVisible();
    await panel.getByLabel('Preço máximo do conjunto de cada NPC em CR, opcional').fill('500'); await prepare.click();
    await expect(full.first()).toContainText('Sem cibernética: nada no catálogo cabe na raridade, no preço e nos filtros pedidos.');
    await panel.getByLabel('Preço máximo do conjunto de cada NPC em CR, opcional').fill('1100'); await panel.getByLabel('Qualidade da busca da cibernética, de 0 a 100').fill('20'); await prepare.click();
    // Raridade máxima começa em comum: 1.000 do sistema e 100 do único implante que cabe no teto.
    await expect(full.first()).toContainText('Sistema: Sistema QA, comum, 1.000 CR. Integração 40 de 100. Carga 100. Total 1.100 CR, sem a cirurgia.');
    await expect(full.first().getByRole('listitem').filter({ hasText: /^Implante .*, comum, 100 CR$/ })).toHaveCount(1);
    const shown = await full.first().getByRole('listitem').filter({ hasText: /^Implante / }).innerText();
    await expect(panel.getByText('Cibernética: sorteada para 2 de 2, instalada em 2.', { exact: true })).toBeVisible();
    expect((await view()).characters).toHaveLength(0);
    page.once('dialog', dialog => dialog.accept()); await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(2);
    const after = await view() as Awaited<ReturnType<typeof view>> & { cybernetics: { bodies: { characterId: string; system: { name: string }; implants: { name: string }[] }[] } };
    const body = after.cybernetics.bodies.find(item => item.characterId === after.characters.find(person => person.name === 'Cromado 0')!.id)!;
    expect(body.system.name).toBe('Sistema QA'); expect(shown.startsWith(`${body.implants[0].name},`)).toBe(true); expect(after.assets.items).toHaveLength(0);
  } finally { await gm.close(); }
});

// D09-117: lesão inicial é a descrita pelo mestre; não tira HP, e a fonte fica só com ele.
test('gerador real: lesão inicial descrita vai do rascunho à ficha sem tirar HP', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(player.request, 'a@dualidade.test');
    const { id, path, page, panel, view } = await equipmentTable(gm);
    await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    for (const slot of [1, 2]) {
      const card = panel.getByRole('article', { name: `Candidato ${slot}`, exact: true });
      await panel.getByLabel(`Selecionar candidato ${slot} para revisão`).check();
      await card.getByText('Identidade descritiva manual', { exact: true }).click();
      await card.getByLabel(`Nome provisório do candidato ${slot}`, { exact: true }).fill(`Ferido ${slot}`);
    }
    const card = panel.getByRole('article', { name: 'Candidato 1', exact: true }), save = panel.getByRole('button', { name: 'Salvar rascunho privado' });
    await card.getByText('Estado inicial (opcional)', { exact: true }).click();
    await card.getByRole('button', { name: 'Adicionar lesão ao candidato 1' }).click();
    await card.getByLabel('Região da lesão 1 do candidato 1', { exact: true }).fill('braço esquerdo');
    await card.getByLabel('Condição da lesão 1 do candidato 1', { exact: true }).fill('fratura mal curada');
    await save.click();
    await expect(panel.getByRole('alert')).toContainText('Cada lesão precisa de região, condição e fonte');
    await card.getByLabel('Fonte da lesão 1 do candidato 1', { exact: true }).fill('Queda QA');
    await card.getByText('Estado inicial (opcional)', { exact: true }).locator('..').screenshot({ path: '../../.tools/generation-initial-injury.png' });
    await save.click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    const answered = page.waitForResponse(response => response.url().endsWith('/starter-preview'));
    await panel.getByRole('button', { name: /^Preparar fichas integrais/ }).click();
    const report = await (await answered).json() as { candidates: { hp: number }[] };
    await expect(panel.getByRole('list', { name: 'Lesões iniciais da ficha 1' })).toHaveText('Lesão inicial em braço esquerdo: fratura mal curada · Fonte: Queda QA');
    await expect(panel.getByRole('list', { name: 'Lesões iniciais da ficha 2' })).toHaveCount(0);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(2);
    const hurt = 1, whole = 2;
    const world = await (await gm.request.get(path)).json() as { characters: { id: string; name: string; sheet: { currentHp: number; hpMaximum: number } }[] };
    const sheet = (slot: number) => world.characters.find(item => item.name === `Ferido ${slot}`)!;
    // HP cheio, igual ao da ficha preparada.
    expect(sheet(hurt).sheet).toMatchObject({ currentHp: report.candidates[0].hp, hpMaximum: report.candidates[0].hp });
    for (const slot of [hurt, whole]) expect((await player.request.get(`${path}/characters/${sheet(slot).id}/initial-injuries`)).status()).toBe(404);
    const open = async (slot: number) => {
      await page.goto(`/#campaign/${id}/character/${sheet(slot).id}`); await page.reload();
      const title = page.getByText('Lesões declaradas na criação do NPC', { exact: true }); await title.click();
      return title.locator('xpath=ancestor::details');
    };
    const origin = await open(hurt);
    await expect(origin.getByRole('listitem')).toHaveText('braço esquerdo: fratura mal curada · Fonte: Queda QA');
    await origin.screenshot({ path: '../../.tools/generation-injury-origin.png' });
    // Só a classificação mudou depois: o registro da criação continua o mesmo e a tela diz o que a ficha marca hoje.
    const { resources } = (await (await gm.request.get(path)).json() as { characters: { id: string; sheet: { resources: { private: { health: { injuries: { id: string }[] } } } } }[] }).characters.find(item => item.id === sheet(hurt).id)!.sheet;
    const reclassify = async (neurological: boolean) => expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 18, targetId: sheet(hurt).id,
      resourceChange: { action: 6, health: { action: 6, injury: { id: resources.private.health.injuries[0].id, region: 'braço esquerdo', condition: 'fratura mal curada', neurological } }, reason: 'Reclassificação QA' } })).status()).toBe(200);
    await reclassify(true);
    await expect((await open(hurt)).getByRole('listitem')).toHaveText('braço esquerdo: fratura mal curada · Fonte: Queda QA (hoje, a ficha diz braço esquerdo: fratura mal curada (neurológica))');
    await reclassify(false);
    await expect((await open(hurt)).getByRole('listitem')).toHaveText('braço esquerdo: fratura mal curada · Fonte: Queda QA');
    await expect((await open(whole)).getByText('Sem registro de lesão inicial para esta ficha.', { exact: true })).toBeVisible();
  } finally { await gm.close(); await player.close(); }
});

// D09-137: a explicação é do servidor, para as fichas da tela, e não muda nada.
test('gerador real: explicação da ficha diz o que foi pedido, o que não tinha alternativa e o que foi sorteado', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    await login(player.request, 'a@dualidade.test');
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '5', quantity: 2, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Batedor ${slot}`, ...(slot === 0 && { initialState: { hp: { amount: 7.5, source: 'Queda QA' } } }) })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const explanation = panel.getByRole('region', { name: 'Explicação das fichas' });
    await expect(explanation).toHaveCount(0);
    await panel.getByText('Preferências de talento (opcional)', { exact: true }).click();
    await panel.getByText('Mobilidade', { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Arrancada', exact: true }).selectOption({ label: 'Obrigatório' });
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).check();
    for (const key of ['qa-common', 'qa-legend']) {
      await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify([key, '1']));
      await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
      await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    }
    // Talento obrigatório e equipamento indicado são das fichas, não da receita: o template inicial não os alcança.
    await panel.getByText('Templates iniciais (15)', { exact: true }).click();
    await panel.getByRole('button', { name: 'Usar Duelista no formulário', exact: true }).click();
    await expect(panel.getByText('Formulário preenchido com o template inicial Duelista, versão 2.')).toBeVisible();
    await expect(panel.getByRole('combobox', { name: 'Arrancada', exact: true }).locator('option:checked')).toHaveText('Obrigatório');
    await prepare.click(); await expect(explanation).toBeVisible();
    const before = await view();
    const answered = page.waitForResponse(response => response.url().endsWith(`/quick-drafts/${draft}/starter-explanation`));
    await explanation.getByRole('button', { name: 'Explicar as fichas' }).click();
    const response = await answered; expect(response.status(), await response.text()).toBe(200);
    const first = explanation.getByRole('article', { name: 'Explicação do candidato 1', exact: true }), second = explanation.getByRole('article', { name: 'Explicação do candidato 2', exact: true });
    await expect(first).toContainText('Arrancada: Pedido do mestre: obrigatório.'); await expect(first).toContainText('menos 7,5 do déficit inicial');
    await expect(second).toContainText('Começa cheio.'); await expect(second).toContainText('Do estoque verdadeiro de 10.000, 500 são protegidos');
    await expect(first.getByRole('list', { name: 'Talentos da ficha' }).getByRole('listitem')).toHaveCount(8);
    await expect(first.getByRole('list', { name: 'Talentos da ficha' })).toContainText('Sorteado, com chance de');
    await expect(first.getByRole('list', { name: 'Equipamento da ficha' })).toContainText(/Mão principal: .+, sorteado entre as alternativas indicadas, com chance de/);
    // A mesma leitura da ficha do personagem.
    await first.getByText('Ficha como ela vai entrar na campanha', { exact: true }).click();
    await expect(first.getByRole('table', { name: 'Orçamento e pontos utilizados' })).toBeVisible(); await expect(first.getByRole('list', { name: 'Atributos da ficha' }).getByRole('listitem')).toHaveCount(6);
    await expect(first.getByRole('list', { name: 'Perícias da ficha' }).getByRole('listitem')).toHaveCount(16);
    await first.getByText('Talentos do gerador que ficaram de fora (16)', { exact: true }).click(); await expect(first).toContainText('tinha chance de');
    await explanation.screenshot({ path: '../../.tools/generation-sheet-explanation.png' });
    expect(await view()).toEqual(before);
    const body = response.request().postDataJSON() as object;
    expect((await post(player.request, `${path}/generation/quick-drafts/${draft}/starter-explanation`, body)).status()).toBe(404);
    expect((await post(gm.request, `${path}/generation/quick-drafts/${draft}/starter-explanation`, { ...body, seal: '0'.repeat(64) })).status()).toBe(409);
    expect((await post(gm.request, `${path}/generation/quick-drafts/${draft}/starter-explanation`, { seal: '0'.repeat(64) })).status()).toBe(400);

    // Outra preparação, outra explicação: a velha não fica na tela.
    await prepare.click(); await expect(explanation).toBeVisible(); await expect(first).toHaveCount(0);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(2);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

// D09-153: um candidato que não fecha não derruba os outros; o mestre vê quem é e segue sem ele.
test('gerador real: a conferência diz quem impede o lote e a seleção segue com os outros', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 19,
      assetChange: { action: 0, reason: 'Fixture', catalog: { manifestations: [{ id: 'qa-hard-vox', version: '1', name: 'Vox difícil QA',
        publicDescription: 'Fixture', mechanics: 'Fixture', source: 'Fixture', category: 0, verified: true, manualOnly: true, visibility: 2, voxGrade: 3,
        origin: { entityKind: 0 }, access: { requirements: [], masteryId: 'vox', eligible: true }, activation: { kind: 0, actionCost: 'main', recitation: 'Fixture' }, targeting: {}, duration: {}, effects: [] }] } } })).status()).toBe(200);
    await page.reload(); await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const revision = (await view()).revision, draft = crypto.randomUUID();
    const stored = await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '42', quantity: 6, level: 3, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2, 3, 4, 5].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Aprendiz ${slot}` })) });
    expect(stored.status(), await stored.text()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Conhecimento inicial de Vox (opcional)', { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Vox inicial', exact: true }).selectOption({ value: JSON.stringify(['qa-hard-vox', '1']) });
    await panel.getByRole('button', { name: 'Adicionar conhecimento inicial', exact: true }).click();
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N3' }), check = panel.getByRole('region', { name: 'Quem impede o lote' }), full = panel.getByRole('article', { name: /^Ficha integral/ });
    await expect(check).toHaveCount(0);
    await prepare.click(); await expect(panel.getByRole('alert')).toContainText('A INT deste candidato não alcança a mínima');
    const answered = page.waitForResponse(response => response.url().endsWith('/starter-check'));
    await check.getByRole('button', { name: 'Conferir um por um' }).click();
    const made = await (await answered).json() as { candidates: { slot: number; error?: string }[] }, wrong = made.candidates.filter(row => row.error);
    expect(wrong.length).toBeGreaterThan(0); expect(wrong.length).toBeLessThan(6);
    await expect(check.getByRole('list', { name: 'Quem não fecha' }).getByRole('listitem')).toHaveCount(wrong.length);
    await check.screenshot({ path: '../../.tools/generation-starter-check.png' });
    await check.getByRole('button', { name: 'Tirar da seleção quem não fecha' }).click();
    await expect(panel.getByText(` · ${6 - wrong.length} selecionados · `, { exact: false })).toBeVisible(); await expect(panel.getByText('6 visíveis de 6', { exact: false })).toBeVisible();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click(); await expect(panel.getByText(/salvo/i).first()).toBeVisible();
    await prepare.click(); await expect(full).toHaveCount(6 - wrong.length); await expect(check).toHaveCount(0);
  } finally { await gm.close(); }
});

test('gerador real: nome em branco e posto de Vox caro demais apontam só o candidato e o nível que têm o problema', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, panel, view } = await equipmentTable(gm);
    // N1 compra 2 postos de maestria e N3 compra 4: Vox 3 tira só o N1 da conta, sem derrubar a consulta.
    await panel.getByText('Nível sorteado (opcional)', { exact: true }).click();
    await panel.getByLabel('Níveis e pesos (nível;peso por linha)').fill('1;1\n3;1');
    const vox = panel.getByLabel('Posto de Vox, de 1 a 5');
    await vox.evaluate(input => { for (let node = input.parentElement; node; node = node.parentElement) if (node instanceof HTMLDetailsElement) node.open = true; });
    await vox.fill('3');
    await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click();
    const forecast = panel.getByRole('region', { name: 'Probabilidades antes de gerar' }), levels = forecast.getByRole('region', { name: 'Probabilidades do nível' });
    await expect(levels.getByRole('row', { name: '1 1 · 50% excluído: o posto de Vox pedido não cabe no orçamento de maestrias', exact: true })).toBeVisible();
    await expect(levels.getByRole('row', { name: '3 1 · 50% 1 · 100%', exact: true })).toBeVisible();
    const sample = forecast.getByRole('region', { name: 'Estimativa por amostra' }); await sample.getByRole('button', { name: 'Estimar por amostra' }).click();
    await expect(sample.getByRole('list', { name: 'Recusas da amostra' }).getByRole('listitem')).toHaveText(/^\d+ de 400: o posto de Vox pedido não cabe no orçamento de maestrias\.$/, { timeout: 20_000 });
    await expect(sample.getByRole('row', { name: /^Vox \(posto pedido\) 100% .* 3$/ })).toBeVisible();
    await forecast.screenshot({ path: '../../.tools/generation-odds-vox-level.png' });

    const revision = (await view()).revision, draft = crypto.randomUUID();
    const stored = await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '42', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: slot === 1 ? '' : `Guarda ${slot}` })) });
    expect(stored.status(), await stored.text()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' }), check = panel.getByRole('region', { name: 'Quem impede o lote' });
    await prepare.click(); await check.getByRole('button', { name: 'Conferir um por um' }).click();
    await expect(check.getByRole('status')).toHaveText('2 de 3 fecham com este pedido, e um não fecha.');
    await expect(check.getByRole('list', { name: 'Quem não fecha' }).getByRole('listitem')).toHaveText([/^Candidato 2:/]);
    await check.screenshot({ path: '../../.tools/generation-starter-check-name.png' });
    await check.getByRole('button', { name: 'Tirar da seleção quem não fecha' }).click();
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click(); await expect(panel.getByText(/salvo/i).first()).toBeVisible();
    await prepare.click(); await expect(panel.getByRole('article', { name: /^Ficha integral/ })).toHaveCount(2);
  } finally { await gm.close(); }
});

// D09-078 e 162: preferência por talento pesa o sorteio do pacote, com pré-requisitos, chances à vista e recusa quando não fecha.
test('gerador real: talento obrigatório, preferido e excluído pesam o sorteio sem relaxar nada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '11', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Batedor ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ });
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const pick = (name: string, mode: string) => panel.getByRole('combobox', { name, exact: true }).selectOption({ label: mode });

    // Sem preferência, o pedido e a ficha saem como antes.
    const plain = page.waitForRequest(request => request.url().endsWith('/starter-preview'));
    await prepare.click(); expect((await plain).postDataJSON()).not.toHaveProperty('talentPreferences');
    await expect(full).toHaveCount(3); await expect(panel.getByText('Chances dos talentos neste sorteio')).toHaveCount(0);

    // Obrigatório traz o pré-requisito; o grupo inteiro pode sair; o fator é sempre digitado.
    await panel.getByText('Preferências de talento (opcional)', { exact: true }).click();
    for (const category of ['Defesa', 'Mobilidade', 'Mental', 'Energética', 'Conjuração']) await panel.getByText(category, { exact: true }).click();
    await pick('Evasão', 'Obrigatório'); await expect(full).toHaveCount(0);
    await pick('Todos de Mental', 'Excluído'); await pick('Ocultista', 'Preferido');
    await prepare.click();
    await expect(panel.getByText('Digite quantas vezes, de 2 a 1.000', { exact: false })).toBeVisible(); await expect(full).toHaveCount(0);
    await panel.getByLabel('Quantas vezes mais: Ocultista').fill('1000');
    const asked = page.waitForRequest(request => request.url().endsWith('/starter-preview'));
    await prepare.click();
    const sent = (await asked).postDataJSON() as { talentPreferences: { id: string; mode: number; factor?: number }[] };
    expect(sent.talentPreferences.filter(item => item.mode === 4)).toHaveLength(11);
    expect(sent.talentPreferences.filter(item => item.mode !== 4)).toEqual([{ id: 'CJ15', mode: 2, factor: 1000 }, { id: 'DF03', mode: 1 }]);
    await expect(full).toHaveCount(3);
    for (const index of [0, 1, 2]) {
      const sheet = full.nth(index); await sheet.getByText('Chances dos talentos neste sorteio').click();
      for (const text of ['Evasão: 100% (obrigatório)', 'Reflexo Defensivo: 100%', 'Observador: 0% (excluído)']) await expect(sheet.getByText(text, { exact: true })).toBeVisible();
      await expect(sheet.getByText(/^Ocultista: .*%.* \(preferido, 1000 vezes\)$/)).toBeVisible();
      await expect(sheet.getByText(/^Evasão: \+3 em testes de Reflexos/)).toBeVisible(); await expect(sheet.getByText(/^(Observador|Eloquência|Disciplina Mental): \+/)).toHaveCount(0);
    }
    await panel.getByText('Talentos do catálogo com versão do gerador').locator('..').screenshot({ path: '../../.tools/generation-talent-preferences.png' });

    // Chance minúscula não vira 0%, que é só do impossível.
    await pick('Todos de Mobilidade', 'Desfavorecido');
    for (const name of ['Passadas Longas', 'Corredor', 'Arrancada', 'Equilíbrio']) await panel.getByLabel(`Quantas vezes menos: ${name}`).fill('1000');
    await prepare.click(); await expect(full).toHaveCount(3);
    await full.first().getByText('Chances dos talentos neste sorteio').click();
    await expect(full.first().getByText('Corredor: menos de 0,01% (desfavorecido, 1000 vezes)', { exact: true })).toBeVisible();

    // Sobram sete talentos para oito pontos: recusa, sem gastar menos nem ignorar a escolha.
    await pick('Todos de Mobilidade', 'Excluído'); await pick('Todos de Energética', 'Excluído'); await prepare.click();
    await expect(panel.getByText('Nenhum pacote gasta todos os pontos', { exact: false })).toBeVisible(); await expect(full).toHaveCount(0);
    expect(await view()).toMatchObject({ revision, characters: [] });

    await pick('Todos de Energética', 'Automático'); await pick('Todos de Mobilidade', 'Automático'); await prepare.click(); await expect(full).toHaveCount(3);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(3);
    for (const character of (await view()).characters as unknown as { sheet: { spent: { talents: number }; talents: { id: string }[] } }[]) {
      expect(character.sheet.spent.talents).toBe(8);
      const ids = JSON.stringify(character.sheet.talents); expect(ids).toContain('DF03'); expect(ids).toContain('DF01'); expect(ids).not.toMatch(/"MT\d/);
    }
    // Autorização revogada no catálogo: o talento sai da lista, com aviso, sem virar opção.
    expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 24, talentPin: { id: 'MB03', version: 'g09-starter-2' }, reason: 'Fixture' })).status()).toBe(200);
    await expect(panel.getByText('Sem autorização de uso no catálogo, fora do sorteio: Arrancada.')).toBeVisible();
    await expect(panel.getByRole('combobox', { name: 'Arrancada', exact: true })).toHaveCount(0); await expect(panel.getByRole('combobox', { name: 'Corredor', exact: true })).toHaveCount(1);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-073, 074, 081, 084 e 085: a escolha inteligente pesa talentos à vista, e a palavra do mestre vale mais.
test('gerador real: a escolha inteligente pesa os talentos e as armas da ficha e não mexe no que o mestre marcou', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '11', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [], skillPriorities: ['medicine'], variabilityOverrides: {}, optimization: { quality: 100, coherence: 50 } },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Batedor' }] })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ }), prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const asked = page.waitForRequest(request => request.url().endsWith('/starter-preview'));
    await prepare.click(); expect((await asked).postDataJSON()).not.toHaveProperty('talentPreferences');
    await full.getByText('Chances dos talentos neste sorteio').click();
    await expect(full.getByText(/^Diagnóstico: .*% \(preferido, \d+ vezes, pela escolha inteligente\)$/)).toBeVisible();
    await full.screenshot({ path: '../../.tools/generation-smart-talents.png' });

    await panel.getByText('Preferências de talento (opcional)', { exact: true }).click(); await panel.getByText('Mental', { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Diagnóstico', exact: true }).selectOption({ label: 'Excluído' }); await expect(full).toHaveCount(0);
    await prepare.click(); await full.getByText('Chances dos talentos neste sorteio').click();
    await expect(full.getByText('Diagnóstico: 0% (excluído)', { exact: true })).toBeVisible();
    await expect(full.getByText(/pela escolha inteligente\)$/).first()).toBeVisible();

    // Profundidade é peso à parte: aparece dito na ficha e some ao voltar para automático.
    await panel.getByLabel('Profundidade ou amplitude').selectOption({ label: 'Bem mais fundo' }); await expect(full).toHaveCount(0);
    await prepare.click(); await full.getByText('Chances dos talentos neste sorteio').click();
    await expect(full.getByText('Mais profundidade: talentos que continuam outros pesam 10 vezes mais.', { exact: true })).toBeVisible();
    await panel.getByLabel('Profundidade ou amplitude').selectOption({ label: 'Automático' });

    // Entre as armas indicadas, a de maior dano nas mãos deste NPC pesa mais; a mão pode continuar vazia.
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).check();
    for (const model of ['qa-common', 'qa-heavy']) {
      await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify([model, '1']));
      await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption('1');
      await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    }
    await prepare.click(); await full.getByText('Chances deste sorteio').click();
    await expect(full.getByText(/^Mão principal: Montante QA, .*% \(pesou 10 vezes, pela escolha inteligente\)$/)).toBeVisible();
    await expect(full.getByText(/^Mão principal: Espada comum QA, [\d,]+%$/)).toBeVisible();

    // Peça ocasional: só na mochila, com a chance escrita na linha.
    await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify(['qa-pack', '1']));
    await panel.getByLabel('Só às vezes, em % por NPC (opcional)', { exact: true }).fill('100');
    await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    await expect(panel.getByText('Ferramenta QA · Mochila · 1 un. · às vezes, 100% por NPC', { exact: false }).first()).toBeVisible();
    await prepare.click(); await expect(full.getByText('Ferramenta QA · 1 un. · Mochila', { exact: false })).toBeVisible();
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-078: preferências guardadas na campanha, trazidas inteiras para outra preparação e recusadas à vista quando um talento sai.
test('gerador real: preferências de talento guardadas voltam iguais, trocam a escolha inteira e não dão talento a ninguém', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '11', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Batedor' }] })).status()).toBe(200);
    const sets = panel.getByRole('region', { name: 'Conjuntos de preferências de talento' });
    const full = panel.getByRole('article', { name: /^Ficha integral/ }), prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const pick = (name: string, mode: string) => panel.getByRole('combobox', { name, exact: true }).selectOption({ label: mode });
    const open = async () => {
      await panel.getByLabel('ID do rascunho salvo').fill(draft);
      await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
      await panel.getByText('Preferências de talento (opcional)', { exact: true }).click();
      for (const category of ['Defesa', 'Mobilidade']) await panel.getByText(category, { exact: true }).click();
    };
    const prepared = async () => {
      const request = page.waitForRequest(item => item.url().endsWith('/starter-preview')), response = page.waitForResponse(item => item.url().endsWith('/starter-preview'));
      await prepare.click();
      const made = await (await response).json() as { candidates: { talents: { id: string }[] }[] };
      await expect(full).toHaveCount(1);
      return { sent: (await request).postDataJSON().talentPreferences as object[], talents: made.candidates[0].talents.map(item => item.id) };
    };

    // Sem escolha não há o que guardar, e fator em branco também não é guardado.
    await open();
    await expect(sets.getByLabel('Nome do conjunto')).toHaveCount(0);
    await pick('Arrancada', 'Obrigatório'); await pick('Corredor', 'Preferido');
    await expect(sets.getByLabel('Nome do conjunto')).toHaveCount(0);
    await panel.getByLabel('Quantas vezes mais: Corredor').fill('7');
    const typed = await prepared();
    await sets.getByLabel('Nome do conjunto').fill('Batedores');
    await sets.getByRole('button', { name: 'Salvar conjunto' }).click();
    await expect(sets.getByText('“Batedores” salvo na versão 1.', { exact: false })).toBeVisible();

    // Depois de recarregar, a escolha não volta sozinha. Usar o conjunto tira o que ele não cita e dá a mesma ficha.
    await page.reload();
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await open();
    await expect(panel.getByRole('combobox', { name: 'Arrancada', exact: true })).toHaveValue('0');
    await pick('Evasão', 'Excluído');
    await sets.getByRole('button', { name: 'Listar conjuntos' }).click();
    const saved = sets.getByRole('article', { name: 'Conjunto Batedores' });
    await expect(saved.getByRole('listitem')).toHaveText(['Corredor: preferido, 7 vezes', 'Arrancada: obrigatório']);
    await saved.getByRole('button', { name: 'Usar “Batedores”, versão 1' }).click();
    await expect(sets.getByText('Nenhum talento foi dado', { exact: false })).toBeVisible();
    await expect(panel.getByRole('combobox', { name: 'Evasão', exact: true })).toHaveValue('0');
    await expect(panel.getByLabel('Quantas vezes mais: Corredor')).toHaveValue('7');
    expect(await prepared()).toEqual(typed);

    // Versão nova guarda a anterior, que continua podendo ser usada.
    await pick('Evasão', 'Excluído');
    await sets.getByRole('combobox', { name: 'Destino do conjunto' }).selectOption({ label: 'Versão 2 de Batedores' });
    await sets.getByRole('button', { name: 'Salvar versão 2 do conjunto' }).click();
    await expect(saved.getByRole('listitem')).toHaveText(['Evasão: excluído', 'Corredor: preferido, 7 vezes', 'Arrancada: obrigatório']);
    await saved.getByText('Versões anteriores', { exact: true }).click();
    await saved.getByRole('button', { name: 'Abrir versão' }).click();
    await expect(saved.getByRole('region', { name: 'Versão 1 de Batedores' }).getByRole('listitem')).toHaveCount(2);
    await sets.screenshot({ path: '../../.tools/generation-talent-sets.png' });
    expect(await view()).toMatchObject({ revision, characters: [] });

    // Talento sem autorização: o conjunto continua à vista, com o motivo, e não pode ser usado.
    expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: revision, action: 24, talentPin: { id: 'MB03', version: 'g09-starter-2' }, reason: 'Fixture' })).status()).toBe(200);
    await panel.getByRole('button', { name: 'Conferir na mesa atual' }).click();
    await expect(panel.getByText('Prévia conferida na mesa atual.', { exact: false })).toBeVisible();
    await sets.getByRole('button', { name: 'Listar conjuntos' }).click();
    await expect(saved).toContainText('Arrancada: obrigatório'); await expect(saved).toContainText('Este conjunto não pode ser usado agora.');
    await expect(saved.getByRole('button', { name: /^Usar/ })).toHaveCount(0);
  } finally { await gm.close(); }
});

// D09-078: escolha feita antes de o talento perder a autorização não some do pedido; ela segura a preparação até o mestre tirar.
test('gerador real: preferência por talento que perdeu a autorização segura a preparação até ser retirada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '11', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Batedor' }] })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ }), prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    const stranded = panel.getByRole('alert', { name: 'Preferências de talento indisponíveis' });
    const sent: { talentPreferences?: { id: string; mode: number }[] }[] = [];
    page.on('request', request => { if (request.url().endsWith('/starter-preview')) sent.push(request.postDataJSON()); });
    const revoke = async (id: string, version: string) => expect((await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action: 24, talentPin: { id, version }, reason: 'Fixture' })).status()).toBe(200);
    const again = async () => { await panel.getByRole('button', { name: 'Conferir na mesa atual' }).click(); await expect(panel.getByText('Prévia conferida na mesa atual.', { exact: false })).toBeVisible(); };

    await panel.getByText('Preferências de talento (opcional)', { exact: true }).click();
    for (const category of ['Defesa', 'Mobilidade']) await panel.getByText(category, { exact: true }).click();
    await panel.getByRole('combobox', { name: 'Arrancada', exact: true }).selectOption({ label: 'Obrigatório' });
    await panel.getByRole('combobox', { name: 'Corredor', exact: true }).selectOption({ label: 'Preferido' }); await panel.getByLabel('Quantas vezes mais: Corredor').fill('7');
    await panel.getByRole('combobox', { name: 'Evasão', exact: true }).selectOption({ label: 'Excluído' });
    await expect(stranded).toHaveCount(0);
    await prepare.click(); await expect(full).toHaveCount(1);
    expect(sent.at(-1)!.talentPreferences!.map(item => item.id)).toEqual(['DF03', 'MB02', 'MB03']);

    // Outro mestre revoga dois deles antes da confirmação; a população é a mesma e as escolhas continuam na tela.
    await revoke('MB03', 'g09-starter-2'); await revoke('MB02', 'g09-starter-2');
    await again();
    const before = sent.length;
    await prepare.click();
    await expect(stranded).toContainText('Arrancada: obrigatório'); await expect(stranded).toContainText('Corredor: preferido, 7 vezes');
    await expect(panel.getByText('Retire a preferência de Corredor e Arrancada', { exact: false })).toBeVisible();
    await expect(full).toHaveCount(0); expect(sent).toHaveLength(before);
    await stranded.screenshot({ path: '../../.tools/generation-talent-stranded.png' });

    // Cada uma sai só quando o mestre tira, e a outra escolha válida continua.
    await stranded.getByRole('button', { name: 'Retirar preferência de Corredor' }).click();
    await expect(stranded).not.toContainText('Corredor'); await prepare.click(); expect(sent).toHaveLength(before);
    await stranded.getByRole('button', { name: 'Retirar preferência de Arrancada' }).click(); await expect(stranded).toHaveCount(0);
    await prepare.click(); await expect(full).toHaveCount(1);
    expect(sent.at(-1)!.talentPreferences).toEqual([{ id: 'DF03', mode: 4 }]);

    // Mesmo sem nenhum talento autorizado, dá para ver e limpar o que ficou.
    const world = await (await gm.request.get(path)).json() as { talentExecutorAuthorizations: { definition: { id: string; version: string } }[] };
    for (const { definition } of world.talentExecutorAuthorizations) await revoke(definition.id, definition.version);
    await again();
    await expect(stranded).toContainText('Evasão: excluído'); await expect(panel.getByText('Talentos do catálogo com versão do gerador')).toHaveCount(0);
    await panel.getByRole('button', { name: 'Voltar todos para automático' }).click(); await expect(stranded).toHaveCount(0);
    expect((await view()).characters).toHaveLength(0);
  } finally { await gm.close(); }
});

// D09-167: a ficha vira receita só no que o mestre escolher, sem gravar nada até ele salvar.
test('gerador real: receita a partir de um personagem existente leva só o que o mestre escolheu e não muda a ficha', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA receita da ficha ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const view = async () => await (await gm.request.get(path)).json() as { revision: number; characters: { id: string; sheet: { skills: { id: string }[]; private: { secrets: object } } }[] };
    const command = async (action: number, data: object) => {
      const result = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, action, ...data });
      expect(result.status(), await result.text()).toBe(200); return await result.json() as { createdId: string };
    };
    const sheet = (targetId: string, sheetChange: object) => command(14, { targetId, sheetChange });
    await command(0, { name: 'Sem ficha', campaignVisible: false });
    const hero = (await command(0, { name: 'Sargento sintético', campaignVisible: false })).createdId;
    await sheet(hero, { action: 0 });
    const { skills, private: { secrets } } = (await view()).characters.find(item => item.id === hero)!.sheet;
    await sheet(hero, { action: 2, secrets: { ...secrets, realRace: 'SEGREDO_DA_FICHA', energyStock: 12345 }, reason: 'Fixture' });
    await sheet(hero, { action: 3, investments: [30, 20, 0, 0, 0, 0].map((investedPoints, kind) => ({ kind, investedPoints })), skillPoints: skills.map(item => ({ id: item.id, points: item.id === 'athletics' ? 6 : item.id === 'stealth' ? 3 : 0 })) });

    // Fichas reais, com a classe projetada pelo servidor: Avatar e Primeiro Eco não tornam ninguém Sobrenatural; a Inata torna.
    const none = { innate: false, relic: false, otherSupernatural: false, firstEcho: false, avatar: false }, marked = { ...none, firstEcho: true };
    const cast: [string, object, object, string][] = [['Humana Marcial', { origin: 0, nature: 0 }, marked, 'Origem: Humano · Marcial'], ['Híbrido Marcial', { origin: 1, nature: 1, stage: 1 }, marked, 'Origem: Híbrido Demoníaco'],
      ['Humano com Inata', { origin: 0, nature: 0 }, { ...none, innate: true }, 'Humano Sobrenatural não tem origem correspondente na receita.'], ['Pura Marcial', { origin: 2, nature: 1 }, marked, 'A origem e a classe registradas não têm correspondência na receita.']];
    const ids: string[] = [];
    for (const [index, [name, racialIdentity, access]] of cast.entries()) {
      const target = (await command(0, { name, campaignVisible: false })).createdId; ids.push(target);
      await sheet(target, { action: 0 }); await sheet(target, { action: 14, racialIdentity: { ...racialIdentity, source: 'Fixture' }, reason: 'Fixture' });
      await sheet(target, { action: 2, secrets: { ...secrets, access }, reason: 'Fixture' });
      if (index < 2) await sheet(target, { action: 16, avatarMoment: 'Fixture', reason: 'Fixture' }); // Origem mortal: humana ou híbrida.
    }
    const classes = (await view()).characters.filter(item => ids.includes(item.id)).map(item => item.sheet.private as unknown as { historicalClass: number | null; avatarAcquisition?: object; levelCap: number; secrets: { access: { firstEcho: boolean } } });
    expect(classes.map(item => [item.historicalClass, !!item.avatarAcquisition, item.secrets.access.firstEcho, item.levelCap]))
      .toEqual([[0, true, true, 6], [0, true, true, 6], [1, false, false, 6], [0, false, true, 6]]);

    const page = await gm.newPage(); await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByText('Receita a partir de um personagem', { exact: true }).click();
    const source = panel.getByRole('group', { name: 'Personagem de origem' });
    for (const [index, [name, , , text]] of cast.entries()) {
      await source.getByRole('combobox', { name: 'Personagem', exact: true }).selectOption(ids[index]);
      await expect(source.getByText(text, { exact: false }).first(), name).toBeVisible();
      await expect(source.getByRole('combobox', { name: /^Origem/ }), name).toHaveCount(index < 2 ? 1 : 0);
    }
    await expect(source.getByRole('option').filter({ hasNotText: /formulário|ficha|livre|preferência|faixa/ })).toHaveText(['Escolha um personagem', 'Sargento sintético', ...cast.map(([name]) => name)]);
    await source.getByRole('combobox', { name: 'Personagem', exact: true }).selectOption(hero);
    // A origem não registrada não é tratada como Humano.
    await expect(source.getByText('A origem não está registrada na ficha.')).toBeVisible();
    await expect(source.getByRole('combobox', { name: /^Origem/ })).toHaveCount(0);
    const take = source.getByRole('button', { name: 'Levar a ficha para o formulário' });
    await take.click(); await expect(source.getByRole('alert')).toHaveText('Escolha pelo menos uma parte da ficha.');

    // O que o formulário já dizia e não foi escolhido fica.
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Máximo de FOR', { exact: true }).fill('15'); await panel.getByLabel('Mínimo de VON', { exact: true }).fill('12');
    await panel.getByLabel('Potencial fixo').fill('1.25');
    await source.getByLabel(/^Estoque de Energy: 12\.345/).selectOption('fix');
    await source.getByText('Atributos', { exact: true }).click(); await source.getByText('Perícias', { exact: true }).click();
    await source.getByLabel(/^FOR: 40, com 30 investidos/).selectOption('fix');
    await source.getByLabel(/^VEL: 30, com 20 investidos/).selectOption('prefer');
    await expect(source.getByLabel(/^CON: 10, com 0 investidos/).getByRole('option')).toHaveText(['Deixar como está no formulário', 'Fixar o valor da ficha', 'Sortear livre']);
    await source.getByRole('button', { name: 'Perícias: virar preferência' }).click();
    await expect(source.getByLabel(/^Furtividade: 3/)).toHaveValue('prefer'); await expect(source.getByLabel(/^Medicina: 0/)).toHaveValue('keep');
    const world = await view();
    await source.screenshot({ path: '../../.tools/generation-from-character.png' });
    await take.click();
    await expect(panel.getByText('Formulário preenchido com a ficha de “Sargento sintético”.', { exact: false })).toBeVisible();
    for (const [label, value] of [['Mínimo de FOR', '40'], ['Máximo de FOR', '40'], ['Peso de VEL', '20'], ['Mínimo de VON', '12'], ['Peso de Atletismo', '6'], ['Peso de Furtividade', '3'], ['Peso de Medicina', '']])
      await expect(panel.getByLabel(label, { exact: true }), label).toHaveValue(value);
    await expect(panel.getByLabel('Potencial fixo')).toHaveValue('1.25'); await expect(panel.getByLabel('Estoque de Energy fixo')).toHaveValue('12345');

    const sent = page.waitForRequest(request => request.url().endsWith('/generation/quick-preview'));
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const body = (await sent).postData()!; expect(body).not.toContain('SEGREDO_DA_FICHA'); expect(body).not.toContain('Sargento'); expect(body).not.toContain(hero);
    const response = await (await sent).response(); const preview = await response!.json() as QuickPreview;
    expect(preview.candidates.map(row => row.attributes[0].base)).toEqual([40, 40, 40]); expect(preview.energyStock).toBe(12345);
    const save = panel.getByRole('region', { name: 'Salvar na biblioteca', exact: true });
    await save.getByLabel('Nome do template').fill('Tropa do sargento'); await save.getByRole('button', { name: /Salvar/ }).click();
    const library = panel.getByRole('region', { name: 'Biblioteca de templates', exact: true });
    await expect(library.getByRole('article', { name: 'Template Tropa do sargento', exact: true })).toBeVisible();
    // Ler a ficha, levar, gerar e salvar o template não mudaram o personagem nem a campanha.
    expect(await view()).toEqual(world);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: quinze templates iniciais usam o formulário, e a cópia é da campanha', async ({ browser }) => {
  test.setTimeout(120_000);
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA iniciais ${crypto.randomUUID()}` });
    const path = `/api/campaigns/${(await create.json() as { id: string }).id}`;
    const world = async () => await (await gm.request.get(path)).json() as unknown;
    const before = await world();
    const page = await gm.newPage();
    await page.goto(`/#campaign/${path.split('/').pop()}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const library = panel.getByRole('region', { name: 'Biblioteca de templates', exact: true });
    await library.getByText('Templates iniciais (15)', { exact: true }).click();
    const starters = library.getByRole('article', { name: /^Template inicial / });
    await expect(starters).toHaveCount(15);
    // O que é do formulário: nível, Potencial, faixa de estoque sorteada, mínimo e exclusão.
    await panel.getByLabel('Nível', { exact: true }).fill('3'); await panel.getByLabel('Potencial fixo').fill('2'); await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByLabel('Faixa de estoque').selectOption('high');
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('20'); await panel.getByLabel('Excluir perícia Atletismo', { exact: true }).check();
    const names = (await starters.getByRole('heading').allTextContents()).map(text => text.split(' · ')[0]);
    for (const name of names) {
      await library.getByRole('button', { name: `Usar ${name} no formulário`, exact: true }).click();
      await expect(panel.getByText(`Formulário preenchido com o template inicial ${name}, versão 2.`)).toBeVisible();
      await expect(panel.getByLabel('Nível', { exact: true })).toHaveValue('3'); await expect(panel.getByLabel('Potencial fixo')).toHaveValue('2');
      await expect(panel.getByLabel('Faixa de estoque')).toHaveValue('high');
      const answer = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
      const response = await answer; expect(response.status(), await response.text()).toBe(200);
      const preview = await response.json() as QuickPreview;
      expect([preview.level, preview.potential, preview.optimization?.quality]).toEqual([3, 2, 60]);
      for (const row of preview.candidates) {
        expect(row.genetics!.energyStock).toBeGreaterThanOrEqual(12000); expect(row.genetics!.energyStock).toBeLessThanOrEqual(20000);
        expect(row.attributes[0].base).toBeGreaterThanOrEqual(20); expect(row.skills.find(item => item.id === 'athletics')?.points ?? 0).toBe(0);
        expect(row.skills.reduce((sum, item) => sum + item.points, 0)).toBe(preview.budget.skills);
      }
      // Sem o Atletismo que o mestre excluiu, a receita já não é o arquétipo inteiro e não leva o nome dele.
      const reduced = ['Brutamontes', 'Tanque', 'Pugilista'].includes(name);
      await expect(panel.getByText(/Continuam excluídas, como você pediu: Atletismo/)).toHaveCount(reduced ? 1 : 0);
      await expect(panel.getByText(`Preferências do arquétipo ${name}`, { exact: true })).toHaveCount(reduced || name === 'Generalista' ? 0 : 1);
    }
    // Âncora só mede: o template troca e diz qual saiu.
    const anchor = panel.getByRole('combobox', { name: /^Maestria do ataque/ });
    await panel.getByText('Ajustes da escolha inteligente', { exact: false }).first().click(); await anchor.selectOption('bows');
    await library.getByRole('button', { name: 'Usar Duelista no formulário', exact: true }).click();
    await expect(panel.getByText('A escolha inteligente voltou ao padrão do template: saíram maestria medida Arcos.')).toBeVisible(); await expect(anchor).toHaveValue('');
    // Campo inválido: recusa e deixa tudo como está.
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('abc');
    await library.getByRole('button', { name: 'Duplicar Tanque', exact: true }).click();
    await expect(library.getByRole('alert')).toHaveText('O formulário da receita tem um campo inválido. Corrija-o antes; nada foi mudado.');
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('20');
    await library.getByRole('button', { name: 'Duplicar Tanque', exact: true }).click();
    const copy = library.getByRole('article', { name: 'Template Tanque (cópia do inicial)', exact: true });
    await expect(copy.getByRole('heading')).toHaveText('Tanque (cópia do inicial) · versão 1');
    await expect(starters).toHaveCount(15);
    await copy.getByRole('button', { name: 'Levar para o formulário' }).click();
    await expect(panel.getByLabel('Nível', { exact: true })).toHaveValue('3');
    await library.screenshot({ path: '../../.tools/generation-starter-templates.png' });
    // Usar e duplicar não mexem na campanha: a cópia é um registro privado do mestre.
    expect(await world()).toEqual(before);
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: faixa de estoque e preset de estado vão da receita à ficha criada', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA números ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const read = async () => await (await gm.request.get(path)).json() as { revision: number; characters: { id: string; name: string; sheet: { currentHp: number; currentEnergy: number } }[] };
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    const open = async () => { await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click(); return page.getByRole('region', { name: 'Gerador de NPCs', exact: true }); };
    let panel = await open();
    const installed = (await read()).revision;
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Instalar catálogo experimental N1–N6' }).click();
    await expect.poll(async () => (await read()).revision).toBe(installed + 1);
    await page.reload(); panel = await open();

    // O padrão é a faixa Comum; escolher preenche os números, e mudar um deles deixa de ser o preset.
    const range = panel.getByLabel('Faixa de estoque');
    const numbers = () => Promise.all(['Estoque mínimo do sorteio', 'Valor mais comum do sorteio', 'Estoque máximo do sorteio'].map(name => panel.getByLabel(name).inputValue()));
    await expect(range).toHaveValue('common'); expect(await numbers()).toEqual(['8000', '10000', '12000']);
    await range.selectOption('fixed'); expect(await numbers()).toEqual(['', '', '']);
    await range.selectOption('exceptional'); expect(await numbers()).toEqual(['40000', '50000', '100000']);
    await panel.getByLabel('Valor mais comum do sorteio').fill('60000'); await expect(range).toHaveValue('custom');
    await panel.getByLabel('Valor mais comum do sorteio').fill('100001');
    await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText(/Genética inválida/)).toBeVisible();
    await panel.getByLabel('Valor mais comum do sorteio').fill('50000'); await expect(range).toHaveValue('exceptional');
    await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click();
    const forecast = panel.getByRole('region', { name: 'Probabilidades antes de gerar' });
    await expect(forecast.getByText(/Sorteio triangular: valores perto de 50\.000 saem mais/)).toBeVisible();
    await forecast.screenshot({ path: '../../.tools/generation-stock-triangular.png' });
    const generated = page.waitForResponse(answer => answer.url().endsWith('/generation/quick-preview'));
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    const preview = await (await generated).json() as { candidates: { genetics: { energyStock: number } }[] };
    for (const row of preview.candidates) { expect(row.genetics.energyStock).toBeGreaterThanOrEqual(40000); expect(row.genetics.energyStock).toBeLessThanOrEqual(100000); }

    for (const slot of [1, 2]) {
      const card = panel.getByRole('article', { name: `Candidato ${slot}`, exact: true });
      await panel.getByLabel(`Selecionar candidato ${slot} para revisão`).check();
      await card.getByText('Identidade descritiva manual', { exact: true }).click();
      await card.getByLabel(`Nome provisório do candidato ${slot}`).fill(`NPC preset ${slot}`);
      await card.getByText('Estado inicial (opcional)', { exact: true }).click();
      await expect(card.getByLabel(`Preset do candidato ${slot}`)).toHaveValue('rested');
    }
    const card = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await card.getByLabel('Preset do candidato 1').selectOption('badly-wounded');
    await expect(card.getByLabel('HP que resta, em %, do candidato 1')).toHaveValue('30');
    await expect(card.getByLabel('Energy que resta, em %, do candidato 1')).toHaveValue('50');
    await expect(card.getByLabel('Fonte do déficit de HP do candidato 1', { exact: true })).toHaveValue('Preset Muito ferido');
    // As duas formas juntas no mesmo recurso não têm leitura única.
    await card.getByLabel('Déficit de HP do candidato 1', { exact: true }).fill('3');
    await expect(card.getByLabel('Preset do candidato 1')).toHaveValue('custom');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/confira o estado inicial/)).toBeVisible();
    await card.getByLabel('Déficit de HP do candidato 1', { exact: true }).fill('');
    await expect(card.getByLabel('Preset do candidato 1')).toHaveValue('badly-wounded');
    await card.screenshot({ path: '../../.tools/generation-state-preset.png' });
    const sent = page.waitForRequest(request => request.url().endsWith('/generation/quick-drafts') && request.method() === 'POST');
    await panel.getByRole('button', { name: 'Salvar rascunho privado' }).click();
    await expect(panel.getByText(/Rascunho salvo · revisão 1/)).toBeVisible();
    // Por HTTP: porcentagem omitida é recusada sem criar rascunho nem revisão; zero escrito é aceito e volta como zero.
    const body = (await sent).postDataJSON() as { draftId: string; expectedDraftRevision: number; review: { slot: number; initialState?: unknown }[] };
    const save = (draftId: string, expectedDraftRevision: number, energyShare: unknown) => post(gm.request, `${path}/generation/quick-drafts`,
      { ...body, draftId, expectedDraftRevision, review: body.review.map((row, index) => index ? row : { ...row, initialState: { energyShare } }) });
    const other = crypto.randomUUID();
    for (const bad of [{ source: 'Marcha' }, { percent: null, source: 'Marcha' }, { percent: 10 }]) {
      expect((await save(other, 0, bad)).status()).toBe(400); expect((await save(body.draftId, 1, bad)).status()).toBe(400);
    }
    expect((await gm.request.get(`${path}/generation/quick-drafts/${other}`)).status()).toBe(404);
    const kept = await (await gm.request.get(`${path}/generation/quick-drafts/${body.draftId}`)).json() as { draftRevision: number; review: unknown };
    expect(kept.draftRevision).toBe(1); expect(kept.review).toMatchObject(body.review);
    expect((await save(other, 0, { percent: 0, source: 'Marcha' })).status()).toBe(200);
    expect(await (await gm.request.get(`${path}/generation/quick-drafts/${other}`)).json()).toMatchObject({ draftRevision: 1, review: [{ initialState: { energyShare: { percent: 0, source: 'Marcha' } } }, {}] });
    const prepared = page.waitForResponse(answer => answer.url().endsWith('/starter-preview'));
    await panel.getByRole('button', { name: /^Preparar fichas integrais/ }).click();
    const [hurt, whole] = (await (await prepared).json() as { candidates: { hp: number; energy: number; initialDeficits?: { hp: { amount: number }; energy: { amount: number } } }[] }).candidates;
    expect(hurt.hp).toBe(Math.round((hurt.hp + hurt.initialDeficits!.hp.amount) * .3)); expect(hurt.energy).toBe(Math.round((hurt.energy + hurt.initialDeficits!.energy.amount) * .5));
    expect(whole.initialDeficits).toBeUndefined();
    await expect(panel.getByText(/Déficit inicial de HP: .* abaixo do máximo \(resta 30%\) · Fonte: Preset Muito ferido/)).toBeVisible();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha', exact: true }).click();
    await expect(panel.getByText('2 NPCs privados criados na campanha.')).toBeVisible();
    const created = (await read()).characters.find(item => item.name === 'NPC preset 1')!;
    expect([created.sheet.currentHp, created.sheet.currentEnergy]).toEqual([hurt.hp, hurt.energy]);
    expect(await (await gm.request.get(`${path}/characters/${created.id}/initial-deficits`)).json()).toMatchObject({ record: { hp: { amount: hurt.initialDeficits!.hp.amount, source: 'Preset Muito ferido' } } });
  } finally { await gm.close(); }
});

test('gerador real: quinze arquétipos e uma mistura geram fichas legais e só mexem nas preferências', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA arquétipos ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByText('Arquétipo (opcional)', { exact: true }).click();
    const box = panel.getByRole('group', { name: 'Arquétipos da receita' });
    await panel.getByLabel('Nível', { exact: true }).fill('4'); await panel.getByLabel('Quantidade', { exact: true }).fill('4');
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    await panel.getByLabel('Mínimo de FOR', { exact: true }).fill('20');
    const generate = async () => {
      const answer = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
      const response = await answer; expect(response.status(), await response.text()).toBe(200);
      return await response.json() as QuickPreview;
    };
    const names = await box.getByRole('combobox', { name: /^Arquétipo 1/ }).locator('option').allTextContents();
    expect(names).toHaveLength(15);
    for (const name of names) {
      await box.getByRole('combobox', { name: /^Arquétipo 1/ }).selectOption({ label: name });
      await box.getByRole('button', { name: 'Usar o arquétipo na receita' }).click();
      await expect(panel.getByText(new RegExp(`Formulário preenchido com o arquétipo ${name}`))).toBeVisible();
      const preview = await generate();
      if (name !== 'Generalista') await expect(panel.getByText(`Preferências do arquétipo ${name}`, { exact: true })).toBeVisible();
      for (const row of preview.candidates) {
        expect(row.attributes.reduce((sum, item) => sum + item.cost + item.invested, 0)).toBe(preview.budget.attributes);
        expect(row.skills.reduce((sum, item) => sum + item.points, 0)).toBe(preview.budget.skills);
        expect(row.attributes[0].base).toBeGreaterThanOrEqual(20);
      }
      const mean = (kinds: number[]) => preview.candidates.flatMap(row => kinds.map(kind => row.attributes[kind].invested)).reduce((sum, value) => sum + value, 0) / kinds.length;
      if (preview.specialization) {
        const rest = [0, 1, 2, 3, 4, 5].filter(kind => ![...preview.primary, ...preview.secondary].includes(kind));
        expect(mean(preview.primary)).toBeGreaterThan(mean(preview.secondary)); expect(mean(preview.secondary)).toBeGreaterThan(mean(rest));
      }
    }
    await box.getByRole('combobox', { name: /^Arquétipo 1/ }).selectOption('tank');
    await box.getByRole('button', { name: 'Usar o arquétipo na receita' }).click();
    const tank = await generate(); const rank = (id: string) => tank.candidates[0].masteries!.find(item => item.id === id)?.rank ?? 0;
    expect(rank('shields')).toBeGreaterThan(rank('blunt')); expect(rank('blunt')).toBeGreaterThanOrEqual(rank('bows'));
    await box.getByRole('button', { name: 'Misturar com outro arquétipo' }).click();
    await box.getByRole('combobox', { name: /^Arquétipo 2/ }).selectOption('tank');
    await box.getByRole('button', { name: 'Usar a mistura na receita' }).click();
    await expect(box.getByRole('alert')).toHaveText('Escolha de 1 a 3 arquétipos diferentes.');
    await box.getByRole('combobox', { name: /^Arquétipo 2/ }).selectOption('duelist'); await box.getByLabel('Peso do arquétipo 1').fill('3');
    await box.getByRole('button', { name: 'Usar a mistura na receita' }).click();
    await box.screenshot({ path: '../../.tools/generation-archetypes.png' });
    const mixed = await generate();
    expect(mixed.specialization).toBe(0); expect(mixed.limits?.attributes?.[0].minimum).toBe(20); expect(mixed.limits?.masteries).toHaveLength(10);
    await expect(panel.getByText(/^Preferências do arquétipo/)).toHaveCount(0);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// Receita anterior às categorias passa pelo formulário sem virar outra, e só muda quando o mestre muda.
test('gerador real: template antigo vai ao formulário, gera igual e só converte quando o mestre mexe', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA receita antiga ${crypto.randomUUID()}` });
    const id = (await create.json() as { id: string }).id; const path = `/api/campaigns/${id}`;
    const revision = (await (await gm.request.get(path)).json() as { revision: number }).revision;
    const recipe = { level: 4, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] };
    expect((await post(gm.request, `${path}/generation/templates`, { templateId: crypto.randomUUID(), expectedTemplateRevision: 0, expectedCampaignRevision: revision, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1,
      name: 'Antigo', parents: [], own: ['origin', 'level', 'potential', 'energyStock', 'variability', 'specialization', 'skillPriorities', 'masteryPriorities', 'limits'], recipe })).status()).toBe(200);
    const direct = await (await post(gm.request, `${path}/generation/quick-preview`, { expectedRevision: revision, seed: '77', quantity: 4, ...recipe })).json() as QuickPreview;
    const page = await gm.newPage();
    await page.goto(`/#campaign/${id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const mode = panel.getByLabel('Como a variabilidade vale'), own = (name: string) => panel.getByLabel(`Variabilidade de ${name}`, { exact: true });
    await expect(mode).toHaveValue('own'); await expect(own('perícias')).toBeVisible(); await expect(own('perícias')).toHaveValue('1');
    await panel.getByRole('button', { name: 'Listar templates' }).click();
    const article = panel.getByRole('article', { name: 'Template Antigo', exact: true });
    await article.getByRole('button', { name: 'Levar para o formulário' }).click();
    await expect(mode).toHaveValue('legacy'); await expect(own('perícias')).toHaveValue('');
    await panel.getByLabel('Quantidade', { exact: true }).fill('4'); await panel.getByLabel('Seed decimal', { exact: true }).fill('77');
    const answer = async (name: string) => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await panel.getByRole('button', { name }).click();
      const response = await waiting; expect(response.status(), await response.text()).toBe(200);
      return { sent: response.request().postDataJSON() as Record<string, unknown>, preview: await response.json() as QuickPreview };
    };
    const old = await answer('Gerar prévia parcial');
    expect(old.sent).not.toHaveProperty('variabilityOverrides'); expect(old.preview).not.toHaveProperty('variabilityOverrides');
    expect(old.preview.candidates).toEqual(direct.candidates);
    expect(new Set(old.preview.candidates.map(row => JSON.stringify(row.masteries))).size).toBe(1);
    // Maestria antiga sai fixa, mas continua podendo ser regenerada.
    await panel.getByRole('button', { name: 'Selecionar ativos visíveis' }).click();
    await panel.getByLabel('Regenerar maestrias', { exact: true }).check();
    const again = await answer('Regenerar selecionados em nova prévia');
    expect(again.sent).not.toHaveProperty('variabilityOverrides');
    expect(again.preview.candidates.map(row => row.masteries)).not.toEqual(old.preview.candidates.map(row => row.masteries));
    // Mexer numa categoria converte, e as outras ficam no que a receita já usava.
    await own('atributos').fill('0');
    await expect(mode).toHaveValue('own'); await expect(own('perícias')).toHaveValue('1'); await expect(own('maestrias')).toHaveValue('0');
    const converted = await answer('Gerar prévia parcial');
    expect(converted.sent.variabilityOverrides).toEqual({ attributes: 0, skills: 1, masteries: 0 });
    expect(converted.preview.candidates.map(row => [row.skills, row.masteries])).toEqual(direct.candidates.map(row => [row.skills, row.masteries]));
    await mode.selectOption('legacy'); await expect(own('atributos')).toHaveValue('');
    expect((await answer('Gerar prévia parcial')).preview.candidates).toEqual(direct.candidates);
  } finally { await gm.close(); }
});

test('gerador real: a variabilidade de uma categoria não mexe nas outras, e zero não é regenerado', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA variabilidade ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4'); await panel.getByLabel('Quantidade', { exact: true }).fill('6');
    const own = (name: string) => panel.getByLabel(`Variabilidade de ${name}`, { exact: true });
    await expect(own('perícias')).toHaveValue('1'); await expect(own('atributos')).toHaveValue(''); await expect(own('maestrias')).toHaveValue('');
    const answer = async (click: () => Promise<void>) => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await click();
      const response = await waiting; expect(response.status(), await response.text()).toBe(200);
      return await response.json() as QuickPreview;
    };
    const kinds = (preview: QuickPreview) => [new Set(preview.candidates.map(row => row.attributes.map(item => item.invested).join())).size > 1,
      new Set(preview.candidates.map(row => row.skills.map(item => item.points).join())).size > 1, new Set(preview.candidates.map(row => JSON.stringify(row.masteries))).size > 1];
    const generate = () => answer(() => panel.getByRole('button', { name: 'Gerar prévia parcial' }).click());
    expect(kinds(await generate())).toEqual([true, true, true]);
    await own('perícias').fill('0'); await own('maestrias').fill('1'); await own('atributos').fill('0');
    const masteries = await generate();
    expect(kinds(masteries)).toEqual([false, false, true]);
    await expect(panel.getByText('Variabilidade 0,25 (atributos 0, perícias 0, maestrias 1)', { exact: false })).toBeVisible();
    // O que saiu fixo não tem o que sortear de novo; a maestria tem.
    await panel.getByRole('button', { name: 'Selecionar ativos visíveis' }).click();
    await expect(panel.getByLabel('Regenerar também perícias (destravar perícias)')).toBeDisabled();
    await expect(panel.getByLabel('Regenerar também atributos investidos (destravar atributos)')).toBeDisabled();
    await expect(panel.getByText('O sorteio de atributos e de perícias requer variabilidade maior que zero.', { exact: false })).toBeVisible();
    const again = await answer(() => panel.getByRole('button', { name: 'Regenerar selecionados em nova prévia' }).click());
    expect(again.candidates.map(row => [row.attributes, row.skills])).toEqual(masteries.candidates.map(row => [row.attributes, row.skills]));
    expect(again.candidates.map(row => row.masteries)).not.toEqual(masteries.candidates.map(row => row.masteries));
    // Conferir as chances de uma parte sorteada conta só os pontos que vão a sorteio.
    await own('perícias').fill('0.5');
    const odds = page.waitForResponse(item => item.url().endsWith('/generation/quick-odds'));
    await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click();
    const half = await (await odds).json() as { skills: { drawnPoints: number } };
    expect(half.skills.drawnPoints).toBe(Math.ceil(masteries.budget.skills / 2));
    await panel.getByRole('group', { name: 'Receita da prévia' }).screenshot({ path: '../../.tools/generation-variability.png' });
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: a especialização extrema só acontece com autorização, cede aos limites e tem chance conferida', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA extrema ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4'); await panel.getByLabel('Quantidade', { exact: true }).fill('5');
    await panel.getByText('Opções avançadas de atributos', { exact: true }).click();
    const chance = panel.getByLabel('Chance de especialização extrema, em % por candidato');
    await expect(chance).toHaveValue('');
    const answer = async (click: () => Promise<void>) => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await click();
      const response = await waiting; expect(response.status(), await response.text()).toBe(200);
      return await response.json() as QuickPreview;
    };
    const generate = () => answer(() => panel.getByRole('button', { name: 'Gerar prévia parcial' }).click());
    const plain = await generate();
    expect(plain.candidates.every(row => row.extreme === undefined)).toBe(true);
    await expect(panel.getByText('Especialização extrema autorizada', { exact: false })).toHaveCount(0);
    await chance.fill('0');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText('Confira a chance de especialização extrema', { exact: false })).toBeVisible();
    await chance.fill('100');
    const rare = await generate();
    await expect(panel.getByText('Especialização extrema autorizada: 100% por candidato. Saiu em 5 de 5 e foi cumprida em 5.', { exact: false })).toBeVisible();
    for (const row of rare.candidates) {
      expect(row.extreme!.points! / row.extreme!.free).toBeGreaterThanOrEqual(.9); expect(row.extreme!.points! / row.extreme!.free).toBeLessThanOrEqual(.98);
      expect(row.attributes.map(item => item.natural)).toEqual(plain.candidates[row.slot].attributes.map(item => item.natural));
    }
    // Generalista tende ao equilíbrio, sem apagar nem recusar a chance que o mestre autorizou.
    await panel.getByText('Arquétipo (opcional)', { exact: true }).click();
    const box = panel.getByRole('group', { name: 'Arquétipos da receita' });
    const archetype = async (id: string) => { await box.getByRole('combobox', { name: /^Arquétipo 1/ }).selectOption(id); await box.getByRole('button', { name: 'Usar o arquétipo na receita' }).click(); };
    await archetype('generalist'); await expect(chance).toHaveValue('100');
    expect((await generate()).candidates.every(row => row.extreme?.problem === undefined && row.extreme?.points)).toBe(true);
    await archetype('tank'); await expect(chance).toHaveValue('100');
    expect((await generate()).candidates.every(row => row.extreme?.problem === undefined && row.extreme?.points)).toBe(true);
    await panel.getByRole('combobox', { name: /^Especialização/ }).selectOption('0'); await chance.fill('100');
    await generate();
    await expect(panel.getByRole('note').filter({ hasText: /^Especialização extrema: .* pontos livres/ })).toHaveCount(5);
    await panel.getByText('Especialização extrema autorizada', { exact: false }).scrollIntoViewIfNeeded();
    await page.screenshot({ path: '../../.tools/generation-extreme.png' });
    // A chance efetiva vem do servidor; um mínimo que gasta quase tudo tira o evento sem recusar ninguém.
    const odds = async () => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-odds'));
      await panel.getByRole('button', { name: 'Conferir probabilidades sem gerar' }).click(); await waiting;
      return panel.getByRole('region', { name: 'Probabilidades antes de gerar' });
    };
    await chance.fill('0,5');
    await expect((await odds()).getByText('Pedida: 0,5% por candidato. Efetiva: 0,5%, igual à pedida: o evento cabe na receita, sem contar travas de um candidato.')).toBeVisible();
    await panel.getByText('Limites por atributo e perícia (opcional)', { exact: true }).click();
    const budget = rare.candidates[0].attributes.reduce((sum, item) => sum + item.invested, 0);
    await panel.locator('[name="limit-attribute-0-min"]').fill(String(10 + budget - 4));
    await expect((await odds()).getByText('Efetiva: nenhuma: se o evento sair', { exact: false })).toBeVisible();
    await chance.fill('100');
    expect((await generate()).candidates.map(row => [row.extreme!.problem, row.extreme!.free])).toEqual(Array(5).fill([0, 4]));
    await expect(panel.getByRole('note').filter({ hasText: 'mas não cumprida: sobraram poucos pontos livres' })).toHaveCount(5);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-034, D09-135, D09-140: a tela pede, mostra o antes e depois, e uma edição posterior não desfaz o resto da busca.
test('gerador real: a escolha inteligente rearruma os mesmos pontos, explica o ganho e respeita o que foi mexido depois', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA inteligente ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('4'); await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    const answer = async (click: () => Promise<void>) => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
      await click();
      const response = await waiting; expect(response.status(), await response.text()).toBe(200);
      return await response.json() as QuickPreview;
    };
    const generate = () => answer(() => panel.getByRole('button', { name: 'Gerar prévia parcial' }).click());
    const invested = (row: QuickPreview['candidates'][number]) => row.attributes.map(item => item.invested);
    const plain = await generate();
    expect(plain.optimization).toBeUndefined();
    await expect(panel.getByText('O que a escolha inteligente mudou')).toHaveCount(0);

    // O atalho preenche o número, e o número devolve o atalho certo.
    const preset = panel.getByLabel('Montar a ficha para funcionar bem');
    await preset.selectOption('100');
    await panel.getByText('Ajustes da escolha inteligente', { exact: true }).click();
    const quality = panel.getByLabel('Qualidade, em %');
    await expect(quality).toHaveValue('100');
    await quality.fill('37'); await expect(preset).toHaveValue('own');
    await quality.fill('60'); await expect(preset).toHaveValue('60');
    await preset.selectOption('100');
    for (const name of ['Ataque', 'Resistência', 'Energy', 'Mobilidade e iniciativa', 'Perícias']) await panel.getByLabel(`Foco em ${name}`, { exact: true }).fill('0');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await expect(panel.getByText('Confira a escolha inteligente', { exact: false })).toBeVisible();
    await panel.getByLabel('Foco em Ataque', { exact: true }).fill('2'); await panel.getByLabel('Foco em Resistência', { exact: true }).fill('1');
    await panel.getByLabel('Atributo do ataque').selectOption({ label: 'PRE' }); await panel.getByLabel('Maestria do ataque').selectOption({ label: 'Arcos' });

    const smart = await generate();
    await expect(panel.getByText('Escolha inteligente: qualidade 100%, coerência 50%, busca rápida, focos: ataque 2, resistência 1', { exact: false })).toBeVisible();
    for (const row of smart.candidates) {
      const before = plain.candidates[row.slot];
      expect(invested(row).reduce((a, b) => a + b)).toBe(invested(before).reduce((a, b) => a + b));
      expect(row.skills.reduce((sum, item) => sum + item.points, 0)).toBe(before.skills.reduce((sum, item) => sum + item.points, 0));
      expect(row.optimization!.mastery).toBe('bows'); expect(row.optimization!.attribute).toBe(3);
      const attack = row.optimization!.effects.find(effect => effect.measure === 0)!;
      expect(attack.after).toBeGreaterThan(attack.before);
    }
    await panel.getByText('O que a escolha inteligente mudou').first().click();
    const table = panel.getByRole('region', { name: 'Escolha inteligente do candidato 1' });
    await expect(table.getByRole('row', { name: /^Dano esperado por ataque .*1×$/ })).toBeVisible();
    await expect(panel.getByText('Ataque medido com PRE e Arcos, sem equipamento.', { exact: false }).first()).toBeVisible();
    await table.scrollIntoViewIfNeeded();
    await page.screenshot({ path: '../../.tools/generation-smart.png' });

    // Mover um ponto de atributo não pode fazer a busca trocar perícia ou maestria por conta própria.
    await panel.getByText('Transferência manual de pontos', { exact: true }).click();
    await panel.getByLabel('Candidato para edição manual').selectOption('0'); await panel.getByLabel('Categoria da transferência').selectOption('attribute');
    const [from, to] = [3, 5];
    await panel.getByLabel('Retirar pontos de').selectOption(String(from)); await panel.getByLabel('Transferir pontos para').selectOption(String(to));
    const moved = await answer(() => panel.getByRole('button', { name: 'Aplicar transferência em nova prévia' }).click());
    await expect(panel.getByText('Transferência manual aplicada em nova prévia local.', { exact: false })).toBeVisible();
    expect(invested(moved.candidates[0])).toEqual(invested(smart.candidates[0]).map((value, kind) => value + (kind === to ? 1 : kind === from ? -1 : 0)));
    expect([moved.candidates[0].skills, moved.candidates[0].masteries]).toEqual([smart.candidates[0].skills, smart.candidates[0].masteries]);
    expect(moved.candidates.slice(1)).toEqual(smart.candidates.slice(1));
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-058 e 065: competência secundária só quando pedida e à vista.
test('gerador real: competência secundária ocasional sai fora do foco, com os mesmos pontos e o motivo à vista', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA secundária ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('3'); await panel.getByLabel('Quantidade', { exact: true }).fill('3');
    await panel.getByText('Prioridades de perícias e maestrias', { exact: true }).click();
    await panel.getByRole('checkbox', { name: 'Priorizar perícia Medicina' }).check();
    await panel.getByLabel('Chance por candidato, em %', { exact: true }).fill('100');
    const generate = panel.getByRole('button', { name: 'Gerar prévia parcial' });
    await generate.click(); await expect(panel.getByText('Confira a competência secundária', { exact: false })).toBeVisible();
    await panel.getByLabel('Pontos na perícia, de 1 a 10').fill('4'); await panel.getByLabel('Posto na maestria, de 1 a 5').fill('1');
    const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview'));
    await generate.click();
    const answer = await (await waiting).json() as { candidates: { secondary: { skillId: string; masteryId: string }; skills: { id: string; points: number }[] }[] };
    for (const row of answer.candidates) { expect(row.secondary.skillId).not.toBe('medicine'); expect(row.skills.find(item => item.id === row.secondary.skillId)!.points).toBeGreaterThanOrEqual(4); }
    await expect(panel.getByText(/^Competência secundária: .+ e .+\.$/)).toHaveCount(3);
    await expect(panel.getByText('competência secundária em 100% dos sorteios, com pelo menos 4 em uma perícia e posto 1 em uma maestria', { exact: false })).toBeVisible();
    await panel.getByText(/^Competência secundária: .+ e .+\.$/).first().scrollIntoViewIfNeeded(); await page.screenshot({ path: '../../.tools/generation-secondary.png' });
    // D09-061: Vox sai do mesmo orçamento, só com o posto pedido.
    await panel.getByLabel('Posto de Vox, de 1 a 5').fill('2');
    const second = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview')); page.once('dialog', dialog => void dialog.accept());
    await generate.click();
    const voxed = await (await second).json() as { budget: { masteries: number }; candidates: { masteries: { id: string; rank: number; purchasedPoints: number }[] }[] };
    for (const row of voxed.candidates) { expect(row.masteries.find(item => item.id === 'vox')?.rank).toBe(2); expect(row.masteries.reduce((sum, item) => sum + item.purchasedPoints, 0)).toBe(voxed.budget.masteries); }
    await expect(panel.getByText('maestria de Vox no posto 2', { exact: false })).toBeVisible();
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: índice de poder por área compara com uma referência, sem nota somada, e some quando a prévia muda', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA poder ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    await panel.getByLabel('Nível', { exact: true }).fill('3'); await panel.getByLabel('Quantidade', { exact: true }).fill('2');
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click();
    await panel.getByText('Índice de Poder por área (experimental)', { exact: true }).click();
    const table = panel.getByRole('region', { name: 'Índice de Poder por área' });
    const measure = async () => {
      const waiting = page.waitForResponse(item => item.url().endsWith('/generation/power-reading'));
      await panel.getByRole('button', { name: 'Ler o poder por área' }).click();
      const response = await waiting; expect(response.status(), await response.text()).toBe(200);
      await expect(table.getByRole('row')).toHaveCount(3);
      return await response.json() as { reference: { level: number }; candidates: { reading: { dimensions: { index: number }[] } }[] };
    };
    const own = await measure(); expect(own.reference.level).toBe(3);
    await expect(table.getByRole('columnheader')).toHaveText(['NPC', 'Dano por ataque', 'Resistência', 'Reserva de Energy', 'Limite de Energy', 'Deslocamento', 'Agir primeiro', 'Perícias']);
    await expect(panel.getByText('Medido em 6 de 17 áreas.', { exact: false })).toBeVisible();
    // Referência mais forte, índice menor. Preencher pela metade é recusado.
    await panel.getByLabel('Nível da referência').fill('8'); await expect(table).toHaveCount(0);
    await panel.getByRole('button', { name: 'Ler o poder por área' }).click(); await expect(panel.getByText('Preencha nível, Potencial e estoque da referência', { exact: false })).toBeVisible();
    await panel.getByLabel('Potencial da referência').fill('1'); await panel.getByLabel('Estoque da referência').fill('10000');
    const strong = await measure(); expect(strong.reference.level).toBe(8);
    for (const [slot, row] of strong.candidates.entries()) for (const at of [0, 1, 2, 3, 4]) expect(row.reading.dimensions[at].index).toBeLessThan(own.candidates[slot].reading.dimensions[at].index);
    await table.scrollIntoViewIfNeeded(); await page.screenshot({ path: '../../.tools/generation-power.png' });
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
    await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click(); await expect(table).toHaveCount(0);
  } finally { await gm.close(); }
});

test('gerador real: peça lendária e lesão antiga só saem com autorização, uma vez por NPC, e chegam à ficha', async ({ browser }) => {
  // Quatro prévias integrais e uma confirmação: 15 segundos sozinho, e já passou dos 30 com três navegadores ao mesmo tempo.
  test.setTimeout(60_000);
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view, sets } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '7', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [0, 1, 2].map(slot => ({ slot, favorite: false, selected: true, discarded: false, name: `Patrulheiro ${slot}` })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ });
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    await panel.getByRole('checkbox', { name: 'Propor equipamento individual (alternativas indicadas pelo mestre)' }).check();
    const add = async (key: string, place: string) => {
      await panel.getByRole('combobox', { name: 'Modelo inicial', exact: true }).selectOption(JSON.stringify([key, '1']));
      await panel.getByRole('combobox', { name: 'Posição inicial', exact: true }).selectOption(place);
      await panel.getByRole('button', { name: 'Adicionar equipamento inicial' }).click();
    };
    await add('qa-common', '1'); await add('qa-anvil', '1');
    const legendary = panel.getByLabel('Chance de peça lendária, em % por NPC');
    await panel.getByText('Lesão antiga sorteada (opcional)', { exact: true }).click();
    const injury = panel.getByLabel('Chance de lesão antiga, em % por NPC');
    await expect(legendary).toHaveValue(''); await expect(injury).toHaveValue(''); await expect(panel.getByLabel('Peso de cicatriz antiga')).toHaveValue('70');
    await injury.fill('0,5'); await expect(panel.getByText('Chance nominal por NPC: cicatriz antiga 0,35% · dedo perdido 0,05%', { exact: false })).toBeVisible(); await injury.fill('');
    const run = async () => { const response = page.waitForResponse(result => result.url().endsWith('/starter-preview')); await prepare.click(); expect((await response).status()).toBe(200); await expect(full).toHaveCount(3); };
    await run();
    await expect(full.getByRole('note')).toHaveCount(0);
    // Nenhuma lendária indicada: o evento sai, não é cumprido, e ninguém recebe peça que o mestre não escolheu.
    await legendary.fill('100'); await run();
    await expect(full.getByRole('note').filter({ hasText: 'mas não foi cumprido: nenhuma peça lendária foi indicada' })).toHaveCount(3);
    await add('qa-legend', '1'); await add('qa-legend', '2');
    await injury.fill('100'); await panel.getByLabel('Peso de olho cego').fill('');
    await prepare.click();
    await expect(panel.getByText('Confira a lesão antiga', { exact: false })).toBeVisible();
    for (const name of ['cicatriz antiga', 'dedo perdido', 'perna comprometida', 'surdez de um ouvido', 'mão perdida', 'braço perdido', 'perna perdida', 'cegueira dos dois olhos', 'surdez dos dois ouvidos']) await panel.getByLabel(`Peso de ${name}`).fill('0');
    await panel.getByLabel('Peso de olho cego').fill('1');
    await run();
    await expect(panel.getByText('Peça lendária, 100% por NPC: saiu em 3 de 3, cumprido em 3.', { exact: false })).toBeVisible();
    await expect(full.getByRole('note').filter({ hasText: 'Peça lendária, pelo sorteio raro: Espada lendária QA.' })).toHaveCount(3);
    await expect(full.getByRole('note').filter({ hasText: 'Lesão antiga, pelo sorteio raro: Cegueira de um olho. Olho, lado a definir pelo mestre. É só descrição' })).toHaveCount(3);
    await expect(panel.getByText('Lesão antiga, 100% por NPC: saiu em 3 de 3, cumprido em 3.', { exact: false })).toContainText('Chance efetiva por NPC: igual à pedida em todos.');
    await full.first().screenshot({ path: '../../.tools/generation-rare-events.png' });
    // O conjunto guardado leva a chance e a devolve.
    await panel.getByLabel('Teto de preço, só para o conjunto com a lendária (opcional)').fill('5000,5');
    await sets.getByLabel('Nome do conjunto').fill('Raros');
    await sets.getByRole('button', { name: 'Salvar conjunto' }).click();
    await expect(sets.getByText('Peça lendária: 100% por NPC, com o conjunto da lendária até 5.000,5', { exact: false })).toBeVisible();
    await legendary.fill('1'); await panel.getByLabel('Teto de preço, só para o conjunto com a lendária (opcional)').fill('');
    await sets.getByRole('button', { name: 'Usar “Raros”, versão 1' }).click();
    await expect(legendary).toHaveValue('100'); await expect(panel.getByLabel('Teto de preço, só para o conjunto com a lendária (opcional)')).toHaveValue('5000,5');
    await panel.getByLabel('Teto de preço, só para o conjunto com a lendária (opcional)').fill('');
    await run();
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(3);
    const world = await view();
    for (const character of world.characters) expect(world.assets.items.filter(item => item.ownerCharacterId === character.id && item.modelId === 'qa-legend')).toHaveLength(1);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: nomes, idade, altura e peso saem só das listas do mestre e chegam à ficha', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, page, panel, view } = await equipmentTable(gm);
    const { revision } = await view();
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: revision, seed: '7', quantity: 3, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: ['Capitã', '', ''].map((name, slot) => ({ slot, favorite: false, selected: true, discarded: false, name })) })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    const full = panel.getByRole('article', { name: /^Ficha integral/ });
    const prepare = panel.getByRole('button', { name: 'Preparar fichas integrais N2' });
    // Sem lista, nome em branco continua recusado.
    await prepare.click();
    await expect(panel.getByText('Para sortear, deixe em branco e preencha a lista de nomes.', { exact: false })).toBeVisible();
    await panel.getByText('Nomes, idade, altura e peso (opcional)', { exact: true }).click();
    const names = panel.getByLabel('Lista de nomes, um por linha');
    // Sugestão local: entra depois do que foi digitado, a mesma semente repete e nada sai do navegador.
    const outside: string[] = []; const listen = (request: { url: () => string }) => { outside.push(request.url()); }; page.on('request', listen);
    await names.fill('Ana'); await panel.getByRole('combobox', { name: 'Som', exact: true }).selectOption({ label: 'Firme' });
    await panel.getByLabel('Quantos nomes').fill('0'); await panel.getByRole('button', { name: 'Acrescentar à lista' }).click();
    await expect(panel.getByText('Peça de 1 a 100 nomes por vez.')).toBeVisible(); await expect(names).toHaveValue('Ana');
    await panel.getByLabel('Quantos nomes').fill('3'); await panel.getByLabel('Semente dos nomes').fill('42');
    await panel.getByRole('button', { name: 'Acrescentar à lista' }).click();
    await expect(names).toHaveValue('Ana\nVordan\nDarck\nMorrogar'); await expect(panel.getByText('3 nomes acrescentados à lista.', { exact: false })).toBeVisible();
    expect(outside).toEqual([]); page.off('request', listen);
    await names.fill('Ana\nBeto\nana');
    await expect(panel.getByText('“ana” aparece mais de uma vez na lista de nomes.')).toBeVisible();
    await names.fill('Ana\nBeto');
    await panel.getByLabel('Não repetir nomes sorteados, nem os que a campanha já usa').check();
    const range = async (label: string, unit: string, least: string, most: string, band = 1) => {
      await panel.getByLabel(`${label}, mínimo da faixa ${band} (${unit})`).fill(least);
      await panel.getByLabel(`${label}, máximo da faixa ${band} (${unit})`).fill(most);
    };
    await range('Idade', 'anos', '20', '40'); await range('Altura', 'm', '1,6', '1,9'); await range('Peso', 'kg', '50', '100');
    await prepare.click();
    await expect(panel.getByText('altura e peso juntos pedem também a relação entre os dois', { exact: false }).first()).toBeVisible();
    await range('Peso ÷ altura²', 'kg/m²', '100', '110');
    const refused = page.waitForResponse(result => result.url().endsWith('/starter-preview')); await prepare.click(); expect((await refused).status()).toBe(409);
    await expect(panel.getByText('nenhum peso permitido combina com nenhuma altura', { exact: false })).toBeVisible();
    await range('Peso ÷ altura²', 'kg/m²', '20', '25');
    const answered = page.waitForResponse(result => result.url().endsWith('/starter-preview')); await prepare.click(); expect((await answered).status()).toBe(200);
    await expect(full).toHaveCount(3);
    expect((await full.getByRole('heading', { level: 5 }).allTextContents()).sort()).toEqual(['Ana', 'Beto', 'Capitã']);
    await expect(full.getByText(/^[234]\d anos · 1,[6-9]\d m · \d{2}(,\d)? kg$/)).toHaveCount(3);
    const region = panel.locator('details').filter({ hasText: 'Nomes, idade, altura e peso (opcional)' }).last();
    await region.screenshot({ path: '../../.tools/generation-narrative.png' });
    // O conjunto guardado devolve tudo ao formulário.
    const sets = panel.getByRole('region', { name: 'Conjuntos de nomes e características' });
    await sets.getByLabel('Nome do conjunto').fill('Vila');
    await sets.getByRole('button', { name: 'Salvar conjunto' }).click();
    await expect(sets.getByText('idade de 20 a 40 anos, altura de 1,6 a 1,9 m, peso de 50 a 100 kg', { exact: false })).toBeVisible();
    await names.fill('Outro'); await panel.getByRole('button', { name: 'Adicionar faixa de idade' }).click(); await expect(panel.getByRole('button', { name: 'Remover faixa 2' })).toBeVisible();
    await sets.getByRole('button', { name: 'Usar “Vila”, versão 1' }).click();
    await expect(names).toHaveValue('Ana\nBeto'); await expect(panel.getByRole('button', { name: 'Remover faixa 2' })).toHaveCount(0); await expect(panel.getByLabel('Altura, mínimo da faixa 1 (m)')).toHaveValue('1,6');
    await expect(full).toHaveCount(0);
    const again = page.waitForResponse(result => result.url().endsWith('/starter-preview')); await prepare.click();
    const rows = (await (await again).json() as { candidates: { name: string; body: { age: number; heightMetres: number; weightKg: number } }[] }).candidates;
    await expect(full).toHaveCount(3);
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBe(3);
    const world = await view() as unknown as { characters: { name: string; sheet: { profile: { age: number; heightMetres: number; weightKg: number } } }[] };
    for (const row of rows) expect(world.characters.find(character => character.name === row.name)!.sheet.profile).toMatchObject(row.body);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

test('gerador real: os atalhos levam o foco à receita, às fichas integrais e aos candidatos, também em tela estreita', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    await login(gm.request);
    const create = await post(gm.request, '/api/campaigns', { commandId: crypto.randomUUID(), name: `QA atalhos ${crypto.randomUUID()}` });
    const page = await gm.newPage();
    await page.goto(`/#campaign/${(await create.json() as { id: string }).id}`);
    await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    const panel = page.getByRole('region', { name: 'Gerador de NPCs', exact: true });
    const shortcuts = panel.getByRole('navigation', { name: 'Atalhos do gerador' });
    await expect(shortcuts.getByRole('button')).toHaveText(['Ir para a receita', 'Ir para os rascunhos', 'Ir para a biblioteca']);
    for (const size of [{ width: 1280, height: 800 }, { width: 320, height: 700 }]) {
      await page.setViewportSize(size);
      await shortcuts.getByRole('button', { name: 'Ir para a receita' }).click();
      const recipe = panel.getByRole('form', { name: 'Gerar prévia de NPCs' });
      await expect(recipe).toBeFocused(); await expect(panel.getByLabel('Quantidade', { exact: true })).toBeInViewport();
      await page.keyboard.press('Tab'); await expect(panel.getByLabel('Quantidade', { exact: true })).toBeFocused();
      await recipe.getByRole('button', { name: 'Gerar prévia parcial' }).click();
      const people = panel.getByRole('group', { name: 'Candidatos da prévia' });
      await expect(people.getByRole('article')).toHaveCount(3);
      await shortcuts.getByRole('button', { name: 'Ir para as fichas integrais' }).click();
      await expect(panel.getByRole('region', { name: 'Confirmação integral N1' })).toBeFocused();
      await shortcuts.getByRole('button', { name: 'Ir para os candidatos' }).click();
      await expect(people).toBeFocused(); await expect(people.getByRole('heading', { name: 'Candidato 1' })).toBeInViewport();
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
    }
  } finally { await gm.close(); }
});

// D09-169, 170, 195 e 200: a ficha inteira, com a parte de cada fonte; depois o mesmo personagem, e o jogador só vê o próprio índice liberado.
test('gerador real: índice da ficha completa separa as fontes, e o jogador só vê o próprio depois da liberação', async ({ browser }) => {
  test.setTimeout(60_000);
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    const actor = await login(player.request, 'a@dualidade.test');
    const { path, page, panel, view } = await equipmentTable(gm);
    const command = async (data: object) => { const sent = await post(gm.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: (await view()).revision, ...data }); expect(sent.status(), await sent.text()).toBe(200); return sent.json() as Promise<{ inviteCode?: string }>; };
    const { inviteCode } = await command({ action: 9, email: actor.email });
    expect((await post(player.request, `${path}/commands`, { commandId: crypto.randomUUID(), expectedRevision: 0, action: 10, inviteCode })).status()).toBe(200);
    const draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: (await view()).revision, seed: '5', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Vigia medido' }] })).status()).toBe(200);
    await page.reload(); await page.getByRole('button', { name: 'Gerador de NPCs', exact: true }).click();
    await panel.getByLabel('ID do rascunho salvo').fill(draft);
    await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click();
    await panel.getByRole('button', { name: 'Preparar fichas integrais N2' }).click();
    const power = panel.getByRole('region', { name: 'Índice de Poder das fichas completas' });
    await power.getByRole('button', { name: 'Ler o poder das fichas' }).click();
    await expect(power.getByRole('alert')).toContainText('Preencha nível, Potencial e estoque');
    await power.getByLabel('Nível da ficha de referência').fill('2');
    await power.getByRole('button', { name: 'Ler o poder das fichas' }).click();
    const prepared = power.getByRole('region', { name: 'Poder das fichas completas' });
    await expect(prepared.getByRole('row', { name: /Vigia medido/ })).toContainText('ficha ');
    const shown = await prepared.getByRole('row', { name: /Vigia medido/ }).getByRole('cell').allInnerTexts(); expect(shown).toHaveLength(7);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true); await page.setViewportSize({ width: 1280, height: 720 });
    page.once('dialog', dialog => dialog.accept());
    await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    await expect.poll(async () => (await view()).characters.length).toBeGreaterThan(0);
    const created = ((await view()).characters as { id: string; name: string }[]).find(item => item.name === 'Vigia medido')!;
    await command({ action: 2, targetId: created.id, userId: actor.id });

    // Jogador que controla a ficha, sem liberação: não vê nada, e a leitura do mestre é negada.
    const own = `${path}/characters/${created.id}/own-power`;
    expect(await (await player.request.get(own)).json()).toEqual([]);
    expect((await post(player.request, `${path}/characters/${created.id}/power`, { level: 2, potential: 1, energyStock: 10000 })).status()).toBe(404);
    const theirs = await player.newPage(); await theirs.goto(`/#${path.replace('/api/campaigns/', 'campaign/')}`);
    await theirs.getByRole('button', { name: 'Fichas', exact: true }).click(); await theirs.getByRole('button', { name: /Vigia medido/ }).click();
    const mine = theirs.getByRole('region', { name: 'Índice liberado pelo mestre' });
    await expect(theirs.getByRole('heading', { name: 'Vigia medido' })).toBeVisible(); await expect(mine).toHaveCount(0);

    await page.reload(); await page.getByRole('button', { name: 'Fichas', exact: true }).click(); await page.getByRole('button', { name: /Vigia medido/ }).click();
    await page.getByText('Índice de Poder por área (experimental)', { exact: true }).click();
    await page.getByLabel('Nível da ficha de referência').fill('2'); await page.getByRole('button', { name: 'Ler o poder desta ficha' }).click();
    const table = page.getByRole('region', { name: 'Poder de Vigia medido' });
    // A ficha criada lê igual à preparada.
    await expect.poll(async () => table.getByRole('row', { name: /Vigia medido/ }).getByRole('cell').allInnerTexts()).toEqual(shown);
    await page.getByLabel('Jogador que verá o índice').selectOption(actor.id); await page.getByRole('button', { name: 'Liberar o índice' }).click();
    await expect(table).toHaveCount(0);
    await theirs.reload(); await theirs.getByRole('button', { name: 'Fichas', exact: true }).click(); await theirs.getByRole('button', { name: /Vigia medido/ }).click();
    await expect(mine.getByRole('row', { name: /Nível 2/ }).getByRole('cell')).toHaveText(shown.map(text => text.split('\n')[0]));
    await expect(mine).not.toContainText('ficha ');
    expect(JSON.stringify(await (await player.request.get(own)).json())).not.toMatch(/value|gap|talents/i);

    await page.getByRole('button', { name: 'Ler o poder desta ficha' }).click(); await page.getByLabel('Jogador que verá o índice').selectOption(actor.id);
    await page.getByRole('button', { name: 'Recolher o índice' }).click(); await expect(table).toHaveCount(0);
    expect(await (await player.request.get(own)).json()).toEqual([]);
  } finally { await player.close(); await gm.close(); }
});

// D09-008, 161, 168 e 022: o mestre digita os valores, a prévia nova os traz exatos e marcados; parecidos são pessoas novas dentro da margem; a curva do estoque vai e volta.
test('gerador real: editar todos os valores, gerar parecidos e escolher a curva do estoque', async ({ browser }) => {
  test.setTimeout(60_000);
  const gm = await browser.newContext();
  try {
    const { page, panel } = await equipmentTable(gm);
    const preview = async () => { const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview')); await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click(); const answer = await waiting; expect(answer.status(), await answer.text()).toBe(200); return await answer.json() as QuickPreview; };
    await panel.getByText('Forma do sorteio e mistura de faixas (opcional)', { exact: true }).click();
    await panel.getByLabel('Curva em volta do valor mais comum').selectOption('1'); await panel.getByLabel('Desvio da curva').fill('300');
    await panel.getByLabel('Outras faixas misturadas (mínimo;mais comum;máximo;peso)').fill('50000;;60000;1'); await panel.getByLabel('Peso da faixa principal na mistura').fill('1');
    await expect(panel.locator('select[name="stockPreset"]')).toHaveValue('custom');
    await panel.getByLabel('Quantidade', { exact: true }).fill('12');
    const first = await preview(); const stocks = first.candidates.map(row => row.genetics!.energyStock);
    expect(first.genetics!.stockRange).toEqual({ minimum: 8000, maximum: 12000, mode: 10000, curve: 1, spread: 300, mixture: { weight: 1, others: [{ minimum: 50000, maximum: 60000, weight: 1 }] } });
    expect(stocks.some(value => value >= 50000) && stocks.some(value => value <= 12000)).toBe(true); expect(stocks.every(value => value >= 8000 && value <= 12000 || value >= 50000 && value <= 60000)).toBe(true);

    await panel.getByText('Editar todos os valores de um NPC', { exact: true }).click(); await panel.getByLabel('NPC para editar').selectOption('0');
    const editor = panel.getByRole('form', { name: 'Editar valores' }); const apply = editor.getByRole('button', { name: 'Aplicar valores em nova prévia' });
    await expect(apply).toBeDisabled();
    const group = editor.getByRole('group', { name: 'Atributos investidos' }), old = first.candidates[0].attributes.map(item => item.invested), total = old.reduce((sum, value) => sum + value, 0);
    const wanted = [total - 5, 5, 0, 0, 0, 0];
    for (const [at, value] of wanted.entries()) await group.getByRole('textbox').nth(at).fill(String(value + (at === 1 ? 1 : 0)));
    await expect(group.getByRole('status')).toContainText('Passou 1 pontos'); await expect(apply).toBeDisabled();
    await group.getByRole('textbox').nth(1).fill('5'); await expect(group.getByRole('status')).toContainText('Orçamento fechado');
    const sent = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview')); await apply.click();
    const edited = await (await sent).json() as QuickPreview;
    expect(edited.candidates[0].attributes.map(item => item.invested)).toEqual(wanted); expect(edited.candidates[0].skills).toEqual(first.candidates[0].skills); expect(edited.candidates.slice(1)).toEqual(first.candidates.slice(1));
    await expect(panel.getByText('Valores aplicados em nova prévia local.', { exact: false })).toBeVisible();

    await panel.getByText('Gerar parecidos com um NPC', { exact: true }).click(); await panel.getByLabel('NPC parecido com').selectOption('0'); await panel.getByLabel('Margem para mais e para menos (%)').fill('20');
    await panel.getByRole('button', { name: 'Levar para o formulário', exact: true }).click();
    await expect(panel.getByText('Formulário preenchido com o candidato 1, para gerar parecidos.', { exact: false })).toBeVisible();
    await panel.getByLabel('Seed decimal').fill('987');
    const alike = await preview(); expect(alike.seed).toBe('987');
    const base = edited.candidates[0].attributes.map(item => item.base);
    for (const row of alike.candidates) for (const [at, item] of row.attributes.entries()) expect(Math.abs(item.base - base[at])).toBeLessThanOrEqual(Math.round(base[at] * .2));
    expect(new Set(alike.candidates.map(row => JSON.stringify(row.attributes))).size).toBeGreaterThan(1);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-035: arquétipo da casa, guardado com versão, na lista e na mistura.
test('gerador real: arquétipo próprio é guardado com versões e entra na mistura', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { page, panel, view } = await equipmentTable(gm); const world = await view();
    await panel.getByText('Arquétipo (opcional)', { exact: true }).click(); await panel.getByText('Arquétipos próprios da campanha', { exact: true }).click();
    const build = panel.getByRole('group', { name: 'Montar arquétipo' }), saved = panel.getByRole('region', { name: 'Arquétipos guardados' });
    await expect(build.getByRole('status')).toContainText('Escolha dois atributos principais'); await expect(saved.getByLabel('Nome do conjunto')).toHaveCount(0);
    await build.getByLabel('Começar de').selectOption('duelist'); await build.getByText('Perícias do arquétipo', { exact: true }).click(); await build.getByLabel('Furtividade no arquétipo').selectOption('main');
    await saved.getByLabel('Nome do conjunto').fill('Esgrimista da casa'); await saved.getByRole('button', { name: 'Salvar conjunto' }).click();
    await expect(saved.getByRole('article', { name: 'Conjunto Esgrimista da casa' })).toContainText('Furtividade');
    await saved.getByRole('button', { name: 'Usar “Esgrimista da casa”, versão 1' }).click();
    const parts = panel.getByRole('group', { name: 'Arquétipos da receita' });
    await parts.getByLabel('Arquétipo 1').selectOption({ label: 'Esgrimista da casa, versão 1' }); await parts.getByRole('button', { name: 'Usar o arquétipo na receita' }).click();
    await expect(panel.getByText('Formulário preenchido com o arquétipo Esgrimista da casa, versão 1.', { exact: false })).toBeVisible();
    await parts.getByRole('button', { name: 'Misturar com outro arquétipo' }).click(); await parts.getByRole('button', { name: 'Usar a mistura na receita' }).click();
    await expect(panel.getByText('Esgrimista da casa, versão 1 (peso 1) com', { exact: false })).toBeVisible();
    const waiting = page.waitForResponse(item => item.url().endsWith('/generation/quick-preview')); await panel.getByRole('button', { name: 'Gerar prévia parcial' }).click(); expect((await waiting).status()).toBe(200);
    expect(await view()).toEqual(world);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); }
});

// D09-158: o template cita o equipamento guardado, e a preparação o recebe com um botão, na versão citada.
test('gerador real: template leva equipamento e arquétipo guardados até a preparação, só como referência', async ({ browser }) => {
  const gm = await browser.newContext();
  try {
    const { path, panel, view } = await equipmentTable(gm); const world = await view();
    const equipment = crypto.randomUUID();
    const saveSet = async (expectedSetRevision: number, quantity: number) => expect((await post(gm.request, `${path}/generation/equipment-sets`, { setId: equipment, expectedSetRevision, expectedCampaignRevision: world.revision, name: 'Patrulha',
      recipe: { assisted: false, items: [{ modelId: 'qa-pack', version: '1', placement: 0, quantity: 1, ...(quantity === 2 && { integrity: 5 }) }] } })).status()).toBe(200);
    await saveSet(0, 1);
    const save = panel.getByRole('region', { name: 'Salvar na biblioteca', exact: true }), library = panel.getByRole('region', { name: 'Biblioteca de templates', exact: true });
    const generate = panel.getByRole('button', { name: 'Gerar prévia parcial' }), first = panel.getByRole('article', { name: 'Candidato 1', exact: true });
    await generate.click(); await expect(first).toBeVisible();
    await save.getByRole('button', { name: 'Listar conjuntos guardados' }).click();
    await save.locator('select').last().selectOption({ label: '“Patrulha”, versão 1' }); await save.getByLabel('Nome do template').fill('Guarda');
    await save.getByRole('button', { name: 'Salvar template' }).click(); await expect(save.getByText('“Guarda” salvo na versão 1.')).toBeVisible();
    // O conjunto ganha versão; o template continua citando a que citou.
    await saveSet(1, 2);
    const item = library.getByRole('article', { name: 'Template Guarda', exact: true }); await expect(item).toContainText('Acompanham este template: Equipamento: “Patrulha”, versão 1');
    await expect(panel.getByRole('region', { name: 'Conjuntos do template' })).toHaveCount(0);
    await item.getByRole('button', { name: 'Gerar com este template' }).click(); await expect(first).toBeVisible();
    const kit = panel.getByRole('region', { name: 'Conjuntos do template' });
    await kit.getByRole('button', { name: 'Usar o equipamento “Patrulha”, versão 1' }).click(); await expect(kit.getByRole('status')).toContainText('levado para a preparação');
    await panel.getByText('Equipamento inicial (opcional)', { exact: true }).click(); await expect(panel.getByText('Ferramenta QA · Mochila · 1 un.', { exact: false }).first()).toBeVisible();
    expect(await view()).toEqual(world);
  } finally { await gm.close(); }
});

// D09-171: sugestão com trava, prévia, motivo e histórico; nada muda antes da confirmação.
test('gerador real: rebalanceamento de um NPC é sugerido, respeita a trava e só vale depois de confirmado', async ({ browser }) => {
  test.setTimeout(60_000);
  const gm = await browser.newContext();
  try {
    const table = await equipmentTable(gm), { page, panel, view } = table;
    const { path } = table, draft = crypto.randomUUID();
    expect((await post(gm.request, `${path}/generation/quick-drafts`, { draftId: draft, expectedDraftRevision: 0, recipeVersion: 'quick-human-martial-partial-v2', algorithmVersion: 1, masteryBudgetVersion: 'mastery-budget-n-plus-one-v1',
      recipe: { expectedRevision: (await view()).revision, seed: '11', quantity: 1, level: 2, potential: 1, energyStock: 10000, variability: .25, specialization: 0, primary: [], secondary: [] },
      review: [{ slot: 0, favorite: false, selected: true, discarded: false, name: 'Guarda a rever' }] })).status()).toBe(200);
    await panel.getByLabel('ID do rascunho salvo').fill(draft); await panel.getByRole('button', { name: 'Reabrir rascunho', exact: true }).click(); await panel.getByRole('button', { name: 'Preparar fichas integrais N2' }).click();
    await expect(panel.getByRole('article', { name: /^Ficha integral/ })).toBeVisible(); page.once('dialog', dialog => dialog.accept()); await panel.getByRole('button', { name: 'Confirmar NPCs privados na campanha' }).click();
    type Npc = { name: string; sheet: { investments: { kind: number; investedPoints: number }[]; history: { action: string }[] } };
    const npc = async () => ((await view()).characters as unknown as Npc[]).find(item => item.name === 'Guarda a rever')!;
    await expect.poll(async () => !!await npc()).toBe(true); const before = await npc();
    await page.reload(); await page.getByRole('button', { name: 'Fichas', exact: true }).click(); await page.getByRole('button', { name: /Guarda a rever/ }).first().click();
    await page.getByText('Rebalancear pontos do NPC', { exact: true }).click(); await page.getByText('Travar valores atuais', { exact: true }).click(); await page.getByLabel(/^Manter INT/).check();
    await page.getByLabel('Foco do rebalanceamento em Ataque').fill('5'); await page.getByLabel('Manter a ficha parecida, em %').fill('0'); await page.getByRole('button', { name: 'Sugerir rebalanceamento' }).click();
    const found = page.getByRole('region', { name: 'Rebalanceamento sugerido' }); await expect(found.getByRole('region', { name: 'Efeito do rebalanceamento' })).toContainText('Dano esperado por ataque');
    expect(await npc()).toEqual(before); await expect(found.getByRole('button', { name: 'Prévia do rebalanceamento' })).toBeDisabled();
    await found.getByLabel('Motivo do rebalanceamento').fill('Guarda mais ofensivo'); await found.getByRole('button', { name: 'Prévia do rebalanceamento' }).click(); await page.getByRole('button', { name: 'Confirmar ficha' }).click();
    await expect.poll(async () => (await npc()).sheet.history.at(-1)?.action).toBe('AdministrativeRebalance');
    const after = await npc(), points = (item: Npc) => item.sheet.investments.map(row => row.investedPoints), sum = (rows: number[]) => rows.reduce((total, row) => total + row, 0);
    expect(points(after)).not.toEqual(points(before)); expect(sum(points(after))).toBe(sum(points(before))); expect(points(after)[4]).toBe(points(before)[4]);
  } finally { await gm.close(); }
});
