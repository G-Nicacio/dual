using Dualidade.Domain;

namespace Dualidade.Rules;

// Benefícios de Expert (4) e Mestre (5) das famílias convencionais que o combate resolve sozinho.
// O patamar vem do ataque já vinculado à ficha, nunca de um campo enviado pelo jogador.
public static class ConventionalMasteryRules
{
    public const int Expert = 4;
    public const int Master = 5;
    public const string SlowedByImpact = "impact-slow";
    private const int Bonus = 3;

    private static bool Has(CombatAttack attack, string family, int rank) => attack.MasteryId == family && attack.MasteryRank >= rank;
    private static bool Wields(CampaignState state, CombatProfile profile, string family, int rank) => profile.Attacks.Any(a => Has(a, family, rank)
        && CombatValidation.Equipment(state, profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess);

    // Flexíveis, Mestre: o Aparo convencional não alcança a arma. As outras defesas continuam.
    public static CombatAttack Bind(CombatAttack attack) => Has(attack, "flexible", Master) ? attack with { ParryCompatible = false } : attack;

    // Escudos: a permissão que o mestre marcava à mão passa a vir da maestria. Marcação manual continua valendo.
    public static CombatProfile Bind(SheetState sheet, CombatProfile profile)
    {
        var rank = profile.ShieldId is null ? 0 : CombatMath.Mastery(sheet, "shields");
        return rank < Expert ? profile : profile with { ShieldExpert = true, ShieldMasterHalfBlock = profile.ShieldMasterHalfBlock || rank >= Master };
    }

    // Haste, Mestre: entrar no alcance também provoca a reação de oportunidade, só com a própria arma.
    public static bool OpensOnEntry(CombatProfile profile, CombatAttack attack) => profile.OpportunityOnEntry || Has(attack, "polearms", Master);

    public static decimal Accuracy(CombatAttack attack, decimal distance, bool opportunity) =>
        (opportunity && Has(attack, "polearms", Expert) ? Bonus : 0) + (distance > ItemMechanicsRules.AdjacentMetres && Has(attack, "flexible", Expert) ? Bonus : 0);

    // Bestas, Expert: difícil de pegar na saída.
    public static decimal OpportunityDefense(CampaignState state, CombatProfile target) => Wields(state, target, "crossbows", Expert) ? Bonus : 0;

    // Arcos: parado no turno anterior. Sem turno anterior registrado, o benefício ainda não existe.
    private static bool Steady(Participant actor, CombatAttack attack) => Has(attack, "bows", Expert) && actor.LastTurnMovement == 0;
    public static int CriticalMargin(Participant actor, CombatAttack attack) => Steady(actor, attack) ? 1 : 0;
    public static decimal AimedPenalty(Participant actor, CombatAttack attack, decimal penalty) =>
        Has(attack, "bows", Master) && Steady(actor, attack) ? penalty / 2 : penalty;
    public static bool TracksMovement(CombatProfile profile) => profile.Attacks.Any(a => Has(a, "bows", Expert));

    // Contundentes, Expert: a rolagem precisa passar da média dos dados e o golpe precisa ferir.
    public static ConditionInstance? Impact(CombatAttack attack, decimal diceTotal, decimal final, string id, Guid actor) =>
        Has(attack, "blunt", Expert) && final > 0 && diceTotal > attack.Dice.Sum(d => d.Count * (d.Sides + 1) / 2m)
            ? new(id, SlowedByImpact, "Maestria Expert em Contundentes", actor, MovementMultiplier: .5m, KnownToController: true, Nature: ConditionNature.BodilyConsequence) : null;

    // Artes Marciais, Expert: toda manobra que age sobre o adversário. Escapar não é ofensiva.
    public static decimal Maneuver(SheetState sheet, ManeuverKind maneuver) =>
        maneuver != ManeuverKind.Escape && CombatMath.Mastery(sheet, "martial-arts") >= Expert ? Bonus : 0;

    // Artes Marciais, Mestre: a Esquiva bem-sucedida responde com um golpe desarmado que alcance o agressor.
    public static string? DodgeCounter(CampaignState state, Encounter encounter, CombatProfile defender, Guid attacker, string planId) => defender.Attacks
        .Where(a => Has(a, "martial-arts", Master) && a.Melee && !a.Area && CombatValidation.Attack(state, encounter,
            new ActionPlan(planId, defender.CharacterId, attacker, a.Id, Counter: true), true).IsSuccess)
        .OrderByDescending(a => a.Id == defender.CounterAttackId).Select(a => a.Id).FirstOrDefault();
}
