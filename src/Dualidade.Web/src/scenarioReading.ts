// D09-126, 128, 129 e 130: contas do combate para as fichas integrais da tela, contra números que o mestre digita.
export type ScenarioHorizon = { turns: number; energy?: { cost?: number; maintenance?: number; vox?: boolean } };
export type ScenarioInput = { target?: { defense: number; hp?: number }; incomingAttack?: number; horizon?: ScenarioHorizon };
export type ScenarioWeapon = { modelId: string; version: string; name: string; placement: number; attribute: number; hit: number | null; critical: number | null; minimumDamage: number | null; maximumDamage: number | null;
  expected: number | null; expectedUpToHp: number | null; needsAmmunition: boolean; unavailable: string | null; horizon?: { expected: number; down: number[] | null; downUnavailable: string | null } };
export type ScenarioEnergy = { start: number | null; turns: { turn: number; maintenance: number; cost: number; balance: number }[]; stop: string | null };
export type ScenarioDefenses = { passive: number; dodge: number; block: number | null; parry: number; evasion: { passive: number; dodge: number; parry: number } | null };
export type ScenarioReport = { hpMaximum: number; movementMetres: number; weapons: ScenarioWeapon[] | null; defenses: ScenarioDefenses | null; defensesUnavailable: string | null; energy?: ScenarioEnergy };
export type Scenario = { seal: string; version: string; scenario: ScenarioInput; candidates: { slot: number; name: string; report: ScenarioReport }[] };
export type ScenarioForm = { defense: string; hp: string; attack: string; turns?: string; cost?: string; upkeep?: string; vox?: boolean };
export const maximumTurns = 20;

const whole = (text: string, minimum: number) => {
  const value = text.trim();
  return /^-?\d{1,7}$/.test(value) && Number(value) >= minimum && Number(value) <= 1_000_000 ? Number(value) : null;
};
// Campo vazio fica fora da conta; campo com texto inválido segura o pedido inteiro.
export function parseScenario({ defense, hp, attack, turns = '', cost = '', upkeep = '', vox = false }: ScenarioForm): ScenarioInput | string {
  if (![defense, hp, attack, turns, cost, upkeep].some(text => text.trim())) return 'Digite a defesa do alvo, o bônus de quem ataca, ou os dois.';
  if (hp.trim() && !defense.trim()) return 'O HP do alvo só entra na conta junto com a defesa dele.';
  const target = defense.trim() ? whole(defense, 0) : undefined, life = hp.trim() ? whole(hp, 1) : undefined, incomingAttack = attack.trim() ? whole(attack, -1_000_000) : undefined;
  if (target === null || life === null || incomingAttack === null) return 'Use números inteiros até 1.000.000. A defesa vai de 0 para cima e o HP, de 1 para cima.';
  const lasting = parseHorizon(turns, cost, upkeep, vox, target !== undefined);
  if (typeof lasting === 'string') return lasting;
  return { ...(target !== undefined && { target: { defense: target, ...(life !== undefined && { hp: life }) } }), ...(incomingAttack !== undefined && { incomingAttack }), ...(lasting && { horizon: lasting }) };
}
function parseHorizon(turns: string, cost: string, upkeep: string, vox: boolean, target: boolean): ScenarioHorizon | string | undefined {
  const paid = [cost, upkeep].some(text => text.trim());
  if (!turns.trim()) return paid ? 'Os custos de Energy precisam da quantidade de turnos.' : undefined;
  const count = whole(turns, 1), use = cost.trim() ? whole(cost, 1) : undefined, kept = upkeep.trim() ? whole(upkeep, 1) : undefined;
  if (count === null || count > maximumTurns) return `Os turnos vão de 1 a ${maximumTurns}.`;
  if (use === null || kept === null) return 'Os custos de Energy são números inteiros, de 1 a 1.000.000.';
  if (!target && !paid) return 'Para contar vários turnos, digite a defesa do alvo ou um custo de Energy.';
  return { turns: count, ...(paid && { energy: { ...(use !== undefined && { cost: use }), ...(kept !== undefined && { maintenance: kept }), ...(vox && { vox: true }) } }) };
}

const chance = (value: number) => Number.isFinite(value) && value >= 0 && value <= 1;
// Chance de já ter derrubado só cresce, e só existe com HP digitado e com a conta do golpe feita.
const matchesTurns = (row: ScenarioWeapon, { target, horizon }: ScenarioInput) => row.horizon === undefined ? horizon === undefined || row.expected === null
  : horizon !== undefined && row.expected !== null && Math.abs(row.horizon.expected - row.expected * horizon.turns) <= 1e-6 * Math.max(1, row.horizon.expected)
    && (row.horizon.down === null ? (target?.hp !== undefined) === (row.horizon.downUnavailable !== null)
      : target?.hp !== undefined && row.horizon.downUnavailable === null && row.horizon.down.length === horizon.turns && row.horizon.down.every((value, index, all) => chance(value) && (index === 0 || value >= all[index - 1])));
const matchesEnergy = (energy: ScenarioEnergy | undefined, { horizon }: ScenarioInput) => energy === undefined ? horizon?.energy === undefined
  : horizon?.energy !== undefined && (energy.stop === null ? energy.turns.length === horizon.turns : energy.turns.length < horizon.turns)
    && energy.turns.every((row, index) => row.turn === index + 1 && row.balance >= 0 && Math.abs((index ? energy.turns[index - 1].balance : energy.start ?? NaN) - row.maintenance - row.cost - row.balance) < 1e-6);
// A resposta precisa ser destas fichas, deste pedido, e não trazer conta que não foi pedida.
export function matchesScenario(value: Scenario, seal: string, input: ScenarioInput, candidates: { slot: number; equipment?: { items: { modelId: string; version: string; placement: number }[] } }[]): boolean {
  const asked = (scenario: ScenarioInput) => JSON.stringify([scenario.target?.defense ?? null, scenario.target?.hp ?? null, scenario.incomingAttack ?? null,
    scenario.horizon?.turns ?? null, scenario.horizon?.energy?.cost ?? null, scenario.horizon?.energy?.maintenance ?? null, scenario.horizon?.energy?.vox === true]);
  return value.seal === seal && asked(value.scenario) === asked(input) && JSON.stringify(value.candidates.map(row => row.slot)) === JSON.stringify(candidates.map(row => row.slot))
    && value.candidates.every(({ report }, index) => {
      const held = candidates[index].equipment?.items ?? [];
      return (report.weapons === null) === !input.target && (report.defenses === null) === (report.defensesUnavailable !== null)
        && (report.weapons ?? []).every(row => held.some(item => item.modelId === row.modelId && item.version === row.version && item.placement === row.placement)
          && (row.expected === null ? row.unavailable !== null : row.hit !== null && chance(row.hit) && row.critical !== null && chance(row.critical) && (row.expectedUpToHp === null) === (input.target?.hp === undefined))
          && matchesTurns(row, input))
        && matchesEnergy(report.energy, input)
        && (!report.defenses || (report.defenses.evasion === null) === (input.incomingAttack === undefined));
    });
}

export const scenarioReasons: Record<string, string> = {
  scenario_armor_profile_required: 'Com armadura vestida, a defesa depende do tipo que o mestre informa no perfil de combate. Aqui ela fica sem conta, em vez de virar um chute.',
  weapon_profile_requires_arbitration: 'Esta arma pede arbitragem do mestre: os dados dela não seguem o formato comum.',
  offensive_attribute_unavailable: 'O atributo desta arma está indisponível nesta ficha.',
  horizon_enumeration_limit: 'são combinações demais para somar turno a turno.',
  insufficient_energy: 'falta Energy.',
  energy_limit_exceeded: 'o custo passa do Limite desta ficha, contando a sobrecarga.',
  damage_enumeration_limit: 'São combinações de dados demais para contar uma por uma.',
};
