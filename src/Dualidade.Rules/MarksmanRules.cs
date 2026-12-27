using Dualidade.Domain;

namespace Dualidade.Rules;

// Mirar e o que depende dele. Quem dá o quê vem do efeito tipado do talento adquirido e autorizado, nunca do nome nem do ID.
public static class MarksmanRules
{
    // Cobertura parcial da arena vale 2; a elevada, 5. A total barra a linha de efeito e não chega até aqui.
    private const int PartialCover = 2;

    public static bool ValidDefinition(TalentDefinition d) => (d.Effects ?? []).All(e => e.Kind switch
    {
        TalentEffectKind.Aim or TalentEffectKind.MovingShot or TalentEffectKind.AimCriticalMargin => e.Value is > 0 and <= 20 && e.Value == decimal.Truncate(e.Value.Value),
        TalentEffectKind.AimIgnoresPartialCover or TalentEffectKind.AimIgnoresHighCover or TalentEffectKind.AimByMovement => e.Value is null,
        // Sem limite por descanso, a gratuita anularia o preço de Mirar.
        TalentEffectKind.AimAfterMove => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        _ => true
    });

    private static (TalentAcquisition Own, TalentEffect Effect)? Find(CampaignState state, SheetState sheet, TalentEffectKind kind)
    {
        if (sheet.Talents.Length == 0) return null;
        var definitions = TalentExecutorRules.ExecutableRevisions(state);
        foreach (var own in sheet.Talents)
            if (definitions.FirstOrDefault(d => d.Id == own.DefinitionId && d.Version == own.Version) is { } d && SheetCatalog.IsPublishedTalent(d) && d.MinimumLevel <= sheet.Level
                && d.Prerequisites.All(id => sheet.Talents.Any(t => t.DefinitionId == id)) && (d.Effects ?? []).FirstOrDefault(e => e.Kind == kind) is { } effect) return (own, effect);
        return null;
    }
    private static decimal Value(CampaignState state, SheetState sheet, TalentEffectKind kind) => Find(state, sheet, kind)?.Effect.Value ?? 0;
    private static bool Has(CampaignState state, SheetState sheet, TalentEffectKind kind) => Find(state, sheet, kind) is not null;

    // Arcos, bestas e armas de fogo, também as materializadas. Vox e Strahl não entram.
    public static bool Ranged(CombatAttack attack) => !attack.Melee && attack.Strahl is null && attack.MasteryId is "bows" or "crossbows" or "firearms";

    // Guarda-se o movimento já gasto: qualquer passo depois disso faz os números divergirem e a mira se perde sozinha.
    public static bool Aiming(Encounter e, Guid actor) => e.Turn is { AimedAt: { } at } turn && turn.CharacterId == actor && turn.MovementSpent == at;

    public static Result<CombatCost> Validate(CampaignState state, Encounter e, Guid actor, AimPayment payment)
    {
        static Result<CombatCost> Fail(string code) => Result<CombatCost>.Fail(code);
        if (e.Turn is not { } turn || turn.CharacterId != actor) return Fail("not_your_turn");
        var sheet = CombatValidation.Sheet(state, actor); var p = CombatValidation.Participant(state, e, actor);
        if (!Enum.IsDefined(payment) || !Has(state, sheet, TalentEffectKind.Aim)) return Fail("aim_unavailable");
        if (Aiming(e, actor)) return Fail("already_aiming");
        if (!p.Profile.Attacks.Any(a => Ranged(a) && CombatValidation.Equipment(state, actor, a.WeaponId, ItemKind.Weapon).IsSuccess)) return Fail("aim_requires_ranged_weapon");
        var cost = payment == AimPayment.Bonus ? CombatCost.Bonus : CombatCost.Free;
        if (payment == AimPayment.Movement)
        {
            if (!Has(state, sheet, TalentEffectKind.AimByMovement)) return Fail("aim_unavailable");
            var maximum = CombatMovement.Maximum(state, e, actor);
            if (maximum <= 0 || CombatMovement.Remaining(state, e) < maximum / 2 || CombatValidation.Restricted(p, ActionRestriction.Movement)) return Fail("insufficient_movement");
        }
        if (payment == AimPayment.AfterMove && (Find(state, sheet, TalentEffectKind.AimAfterMove)?.Own.RemainingUses is not > 0 || !ItemMechanicsRules.Moved(state, e, actor))) return Fail("aim_unavailable");
        var paid = CombatValidation.Cost(turn, p, cost);
        return paid.IsSuccess ? Result<CombatCost>.Success(cost) : Fail(paid.Error!);
    }

    public static AimPayment[] Options(CampaignState state, Encounter e, Guid actor) => e is { Started: true, Ended: false, Pending: null, Turn: { } turn } && turn.CharacterId == actor
        && CombatValidation.Living(CombatValidation.Sheet(state, actor)) ? Enum.GetValues<AimPayment>().Where(p => Validate(state, e, actor, p).IsSuccess).ToArray() : [];

    public static void Aim(CombatSession s, Guid actor, AimPayment payment)
    {
        var cost = Validate(s.State, s.Encounter, actor, payment);
        if (!cost.IsSuccess) throw new InvalidOperationException(cost.Error);
        s.Spend(cost.Value);
        if (payment == AimPayment.AfterMove)
        {
            var sheet = s.Sheet(actor); var own = Find(s.State, sheet, TalentEffectKind.AimAfterMove)!.Value.Own;
            s.SetSheet(actor, sheet with { Talents = sheet.Talents.Select(t => t == own ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray() });
        }
        var turn = s.Encounter.Turn!;
        s.Encounter = s.Encounter with { Turn = turn with { AimedAt = turn.MovementSpent, MovementForfeited = turn.MovementForfeited || payment == AimPayment.Movement } };
        s.Event("aim", actor, message: "Mirou. Vale para o próximo ataque à distância neste turno, sem se mover antes dele.");
    }

    // O que o disparo ganha. A mira e o primeiro tiro em movimento são gastos aqui, acertando ou não.
    public readonly record struct Shot(bool Aimed = false, decimal Accuracy = 0, int Margin = 0, bool IgnoresCover = false);
    public static Shot Take(CombatSession s, Guid actor, Guid target, CombatAttack attack)
    {
        if (!Ranged(attack) || s.Encounter.Turn is not { } turn || turn.CharacterId != actor) return new();
        var sheet = s.Sheet(actor); var aimed = Aiming(s.Encounter, actor); var accuracy = 0m;
        if (!turn.MovingShotTaken && Value(s.State, sheet, TalentEffectKind.MovingShot) is > 0 and var moving && ItemMechanicsRules.Moved(s.State, s.Encounter, actor))
        {
            accuracy += moving; s.Encounter = s.Encounter with { Turn = turn with { MovingShotTaken = true } };
        }
        if (!aimed) return new(Accuracy: accuracy);
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { AimedAt = null } };
        return new(true, accuracy + Value(s.State, sheet, TalentEffectKind.Aim), (int)Value(s.State, sheet, TalentEffectKind.AimCriticalMargin),
            Has(s.State, sheet, TalentEffectKind.AimIgnoresHighCover)
                || Has(s.State, sheet, TalentEffectKind.AimIgnoresPartialCover) && SpatialCombat.Cover(s.State, s.Encounter, actor, target) <= PartialCover);
    }
}
