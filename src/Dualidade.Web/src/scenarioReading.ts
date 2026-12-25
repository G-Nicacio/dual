// D09-126, 128 e 129: contas do combate para as fichas integrais da tela, contra números que o mestre digita.
export type ScenarioInput = { target?: { defense: number; hp?: number }; incomingAttack?: number };
export type ScenarioWeapon = { modelId: string; version: string; name: string; placement: number; attribute: number; hit: number | null; critical: number | null; minimumDamage: number | null; maximumDamage: number | null;
  expected: number | null; expectedUpToHp: number | null; needsAmmunition: boolean; unavailable: string | null };
export type ScenarioDefenses = { passive: number; dodge: number; block: number | null; parry: number; evasion: { passive: number; dodge: number; parry: number } | null };
export type ScenarioReport = { hpMaximum: number; movementMetres: number; weapons: ScenarioWeapon[] | null; defenses: ScenarioDefenses | null; defensesUnavailable: string | null };
export type Scenario = { seal: string; version: string; scenario: ScenarioInput; candidates: { slot: number; name: string; report: ScenarioReport }[] };
export type ScenarioForm = { defense: string; hp: string; attack: string };

const whole = (text: string, minimum: number) => {
  const value = text.trim();
  return /^-?\d{1,7}$/.test(value) && Number(value) >= minimum && Number(value) <= 1_000_000 ? Number(value) : null;
};
// Campo vazio fica fora da conta; campo com texto inválido segura o pedido inteiro.
export function parseScenario({ defense, hp, attack }: ScenarioForm): ScenarioInput | string {
  if (![defense, hp, attack].some(text => text.trim())) return 'Digite a defesa do alvo, o bônus de quem ataca, ou os dois.';
  if (hp.trim() && !defense.trim()) return 'O HP do alvo só entra na conta junto com a defesa dele.';
  const target = defense.trim() ? whole(defense, 0) : undefined, life = hp.trim() ? whole(hp, 1) : undefined, incomingAttack = attack.trim() ? whole(attack, -1_000_000) : undefined;
  if (target === null || life === null || incomingAttack === null) return 'Use números inteiros até 1.000.000. A defesa vai de 0 para cima e o HP, de 1 para cima.';
  return { ...(target !== undefined && { target: { defense: target, ...(life !== undefined && { hp: life }) } }), ...(incomingAttack !== undefined && { incomingAttack }) };
}

const chance = (value: number) => Number.isFinite(value) && value >= 0 && value <= 1;
// A resposta precisa ser destas fichas, deste pedido, e não trazer conta que não foi pedida.
export function matchesScenario(value: Scenario, seal: string, input: ScenarioInput, candidates: { slot: number; equipment?: { items: { modelId: string; version: string; placement: number }[] } }[]): boolean {
  const asked = (scenario: ScenarioInput) => JSON.stringify([scenario.target?.defense ?? null, scenario.target?.hp ?? null, scenario.incomingAttack ?? null]);
  return value.seal === seal && asked(value.scenario) === asked(input) && JSON.stringify(value.candidates.map(row => row.slot)) === JSON.stringify(candidates.map(row => row.slot))
    && value.candidates.every(({ report }, index) => {
      const held = candidates[index].equipment?.items ?? [];
      return (report.weapons === null) === !input.target && (report.defenses === null) === (report.defensesUnavailable !== null)
        && (report.weapons ?? []).every(row => held.some(item => item.modelId === row.modelId && item.version === row.version && item.placement === row.placement)
          && (row.expected === null ? row.unavailable !== null : row.hit !== null && chance(row.hit) && row.critical !== null && chance(row.critical) && (row.expectedUpToHp === null) === (input.target?.hp === undefined)))
        && (!report.defenses || (report.defenses.evasion === null) === (input.incomingAttack === undefined));
    });
}

export const scenarioReasons: Record<string, string> = {
  scenario_armor_profile_required: 'Com armadura vestida, a defesa depende do tipo que o mestre informa no perfil de combate. Aqui ela fica sem conta, em vez de virar um chute.',
  weapon_profile_requires_arbitration: 'Esta arma pede arbitragem do mestre: os dados dela não seguem o formato comum.',
  offensive_attribute_unavailable: 'O atributo desta arma está indisponível nesta ficha.',
  damage_enumeration_limit: 'São combinações de dados demais para contar uma por uma.',
};
