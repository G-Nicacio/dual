import { test, expect, type Page } from '@playwright/test';
import process from 'node:process';
import { duel, talent } from './talent-fixture';

test.skip(process.env.DUALIDADE_E2E !== '1', 'Exige API e PostgreSQL fictício.');

for (const arena of [false, true]) test(`talentos de combate: Golpe Pesado e nova tentativa chegam ao ataque, arena ${arena}`, async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    const { id, view, command, owned, target } = await duel(gm, player, [talent('pesado', [[55, 3], [56, .25]]), talent('tentativa', [[84, null]], 1)]);
    if (arena) {
      await command(21, { arenaChange: { action: 0, reason: 'Fixture', definition: { id: 'talent-map', version: '1', name: 'Mapa sintético', source: 'Fixture', bounds: { minimum: { x: -5, y: -5, z: 0 }, maximum: { x: 20, y: 20, z: 8 } }, settings: { resolution: .5 }, entities: [] } } });
      await command(21, { arenaChange: { action: 1, reason: 'Fixture', mapId: 'talent-map', mapVersion: '1', encounterId: (await view()).encounters![0].id, profiles: [owned, target].map(characterId => ({ characterId, source: 'Fixture', body: { width: .5, depth: .5, height: 1.8 }, modes: [0], publicPosition: true })) } });
    }
    const page: Page = await player.newPage(); await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: arena ? 'Arena' : 'Combate', exact: true }).click();
    const heavy = page.getByLabel('Golpe Pesado (arma de duas mãos)'); const follow = page.getByLabel('Ataque adicional');
    const sent: Record<string, unknown>[] = []; page.on('request', r => { if (r.url().endsWith('/commands')) { const body = r.postDataJSON() as Record<string, Record<string, unknown>>; sent.push(body[arena ? 'arenaChange' : 'combatChange']); } });
    const strike = async (cost: string) => {
      if (arena) await page.getByRole('combobox', { name: 'Alvo localizado', exact: true }).selectOption(target);
      await page.getByRole('button', { name: arena ? 'Revisar movimento e ataque' : 'Revisar ataque', exact: true }).click(); await expect(page.getByRole('dialog')).toContainText(cost);
      await page.getByRole('button', { name: arena ? 'Confirmar arena' : 'Confirmar ação', exact: true }).click(); await expect.poll(async () => Boolean((await view()).encounters![0].private?.pending)).toBe(true);
    };
    const answer = async (natural: number) => command(20, { combatChange: { action: 3, actorId: target, defense: 0, reason: 'Fixture', physicalRolls: [{ sides: 20, value: natural }, ...(natural > 10 ? [{ sides: 6, value: 3 }] : [])] } });
    await expect(follow).toHaveCount(0); await heavy.selectOption({ label: 'Golpe Pesado' }); await strike('principal'); expect(sent.at(-1)).toMatchObject({ heavy: 1 });
    await answer(2); expect((await view()).encounters![0].events.filter(e => e.kind === 'attack').map(e => e.hit)).toEqual([false]);

    await follow.selectOption({ label: 'Nova tentativa (ação bônus): Golpe de montante' }); await strike('bônus'); expect(sent.at(-1)).toMatchObject({ follow: 3 });
    await answer(19); const after = await view(); expect(after.encounters![0].events.filter(e => e.kind === 'attack').map(e => e.hit)).toEqual([false, true]);
    expect(after.encounters![0].turn).toMatchObject({ mainAvailable: false, bonusAvailable: false }); expect(after.characters.find(c => c.id === owned)!.sheet!.talents.find(t => t.definitionId === 'tentativa')!.remainingUses).toBe(0);
    await expect(follow).toHaveCount(0); await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});

test('talentos de manobra: Desafio, finta rápida e empurrão do Golpe Pesado saem da tela de quem joga', async ({ browser }) => {
  const gm = await browser.newContext(); const player = await browser.newContext();
  try {
    const { id, view, command, owned, target } = await duel(gm, player, [talent('pesado', [[55, 3], [56, .25]]), talent('duelo', [[87, null], [89, null], [93, 2]]), talent('impacto', [[98, 2]])], [2, 5]);
    const page = await player.newPage(); await page.goto(`/#campaign/${id}`); await page.getByRole('button', { name: 'Combate', exact: true }).click();
    const sent: Record<string, unknown>[] = []; page.on('request', r => { if (r.url().endsWith('/commands')) sent.push((r.postDataJSON() as { combatChange: Record<string, unknown> }).combatChange); });
    const confirm = async (cost: string) => { await expect(page.getByRole('dialog')).toContainText(cost); await page.getByRole('button', { name: 'Confirmar ação', exact: true }).click(); await expect(page.getByRole('dialog')).toHaveCount(0); };
    const pending = () => expect.poll(async () => Boolean((await view()).encounters![0].private?.pending)).toBe(true);
    const answer = (defense: number, rolls: [number, number][]) => command(20, { combatChange: { action: 3, actorId: target, defense, reason: 'Fixture', physicalRolls: rolls.map(([sides, value]) => ({ sides, value })) } });
    const turn = async (fields: Record<string, unknown>) => { await command(20, { combatChange: { action: 4, actorId: owned, reason: 'Fixture' } }); await command(20, { combatChange: { action: 4, actorId: target, reason: 'Fixture', ...fields } }); };

    const challenge = page.getByRole('form', { name: 'Desafio' }); await challenge.getByRole('button').click(); await confirm('bônus'); expect(sent.at(-1)).toMatchObject({ action: 48, targetId: target }); await expect(page.getByText('Desafio contra Alvo.')).toBeVisible();
    await page.getByRole('button', { name: 'Encerrar Desafio' }).click(); await confirm(''); await expect(challenge).toBeVisible();

    // A finta rápida some enquanto não há ação bônus e volta no turno seguinte.
    const talents = page.getByRole('form', { name: 'Manobra de talento' }); await expect(talents).toHaveCount(0); await turn({}); await expect(talents).toBeVisible();
    await talents.getByLabel('Se a finta der certo').selectOption({ label: 'Sair sem ataque de oportunidade do alvo' }); await talents.getByRole('button').click(); await confirm('bônus'); expect(sent.at(-1)).toMatchObject({ maneuver: 5, talent: 1, feint: 1 });
    await pending(); await answer(0, [[20, 19], [20, 2]]); await expect(talents).toHaveCount(0);

    await page.getByLabel('Golpe Pesado (arma de duas mãos)').selectOption({ label: 'Golpe Pesado' }); await page.getByRole('button', { name: 'Revisar ataque', exact: true }).click(); await confirm('principal'); await pending(); await answer(0, [[20, 19], [6, 3]]);
    await expect(talents.getByLabel('Oportunidade')).toHaveText('Empurrar após o Golpe Pesado (sem gastar ação): Alvo'); await talents.getByLabel('Coordenada X').fill('3'); await talents.getByRole('button').click(); await confirm(''); expect(sent.at(-1)).toMatchObject({ maneuver: 2, talent: 7, destination: { x: 3 } });
    await pending(); await answer(5, [[20, 19], [20, 2]]); expect((await view()).encounters![0].participants.find(p => p.characterId === target)!.position).toMatchObject({ x: 3 }); await expect(talents).toHaveCount(0);
    await page.setViewportSize({ width: 390, height: 844 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  } finally { await gm.close(); await player.close(); }
});
