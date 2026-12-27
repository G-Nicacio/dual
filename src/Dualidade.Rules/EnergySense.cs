using Dualidade.Domain;

namespace Dualidade.Rules;

// Percepção de Energy: 30 m e até dois níveis de diferença (decisão do CEO de 27/12/2026). E o contrário dela, esconder-se.
public static class EnergySense
{
    public const decimal Range = 30;
    public const int Band = 2;
    // Dificuldade provisória da análise: 10 mais o nível do alvo.
    public static decimal Difficulty(SheetState target) => 10 + target.Level;

    public static bool Reaches(CampaignState state, Encounter e, Guid sensor, Guid target)
    {
        var (mine, theirs) = (CombatValidation.Sheet(state, sensor), CombatValidation.Sheet(state, target));
        return sensor != target && CombatValidation.Living(mine) && CombatValidation.Living(theirs) && theirs.CurrentEnergy > 0
            && Math.Abs(mine.Level - theirs.Level) <= Band + TalentEffects.Value(state, mine, TalentEffectKind.SenseBand) && StrahlTalentRules.Distance(state, e, sensor, target, null) <= Range;
    }
    public static bool Recognizes(CampaignState state, Guid sensor, Guid target) => CombatValidation.Sheet(state, sensor) is var sheet
        && (sheet.Signatures ?? []).Contains(target) && TalentEffects.Has(state, sheet, TalentEffectKind.SignatureMemory);

    // O que chega a quem não enxerga: a que distância, e de quem só quando a assinatura já é conhecida.
    public static SensedPresence[] Sensed(CampaignState state, Encounter e, Func<Guid, bool> controlled, Func<Guid, bool> visible) =>
    [.. from sensor in e.Participants.Select(p => p.Profile.CharacterId).Where(controlled)
        from target in e.Participants.Select(p => p.Profile.CharacterId).Where(id => !visible(id) && Reaches(state, e, sensor, id))
        select new SensedPresence(sensor, Numbers.Floor(StrahlTalentRules.Distance(state, e, sensor, target, null)), Recognizes(state, sensor, target) ? state.Characters.Single(c => c.Id == target).Name : null)];

    // ---- Análise

    internal static Result<bool> ValidateAnalysis(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; if (c.TargetId is not { } target || !e.Participants.Any(p => p.Profile.CharacterId == target)) return Result<bool>.Fail("invalid_combat_target");
        if (!Reaches(state, e, actor, target)) return Result<bool>.Fail("energy_not_detected"); var sheet = CombatValidation.Sheet(state, actor);
        if (!CombatMath.Available(sheet, AttributeKind.Intelligence)) return Result<bool>.Fail("combat_action_impossible");
        return c.UseTalent ? TalentEffects.Ready(state, sheet, TalentEffectKind.FreeAnalysis) ? Result<bool>.Success(true) : Result<bool>.Fail("talent_use_unavailable")
            : CombatValidation.Cost(e.Turn!, CombatValidation.Participant(state, e, actor), CombatCost.Main);
    }
    internal static void Analyze(CombatSession s, Guid actor, CombatChange c)
    {
        var target = c.TargetId!.Value; if (c.UseTalent) TalentEffects.Spend(s, actor, TalentEffectKind.FreeAnalysis); s.Spend(c.UseTalent ? CombatCost.Free : CombatCost.Main);
        var (sheet, other) = (s.Sheet(actor), s.Sheet(target)); var natural = s.Dice.Draw(20);
        var total = natural + CheckRules.Bonus(s.State, sheet, "manipulation", AttributeKind.Intelligence, ReviewedCheckContext.EnergyAnalysis); var passed = total >= Difficulty(other);
        if (passed && TalentEffects.Has(s.State, sheet, TalentEffectKind.SignatureMemory) && !(sheet.Signatures ?? []).Contains(target)) s.SetSheet(actor, sheet with { Signatures = [.. sheet.Signatures ?? [], target] });
        var reserve = EnergyRules.Derive(s.State, other).Value?.Reserve is > 0 and var full ? Numbers.Floor((other.CurrentEnergy ?? 0) / full * 10) * 10 : 0;
        s.Event("energy_analysis", actor, target, passed ? $"Análise energética: {Gap(other.Level - sheet.Level)}, com cerca de {reserve}% da reserva." : "Análise energética sem resultado.",
            new(0, s.CommandId, s.Time, "energy_analysis", Natural: natural, AttackTotal: total, Hit: passed));
    }
    private static string Gap(int levels) => levels == 0 ? "presença do mesmo nível" : $"presença {Math.Abs(levels)} {(Math.Abs(levels) == 1 ? "nível" : "níveis")} {(levels > 0 ? "acima" : "abaixo")}";

    // ---- Esconder-se

    private static Guid[] Watchers(CampaignState state, Encounter e, Guid actor)
    {
        var team = CombatValidation.Participant(e, actor).Profile.Team;
        return [.. e.Participants.Where(p => p.Profile.CharacterId != actor && (team is null || p.Profile.Team != team) && CombatValidation.Living(CombatValidation.Sheet(state, p.Profile.CharacterId))
            && !(p.Conditions ?? []).Any(c => c.DefinitionId is "blind" or "unconscious")).Select(p => p.Profile.CharacterId)];
    }
    public static bool Hidden(Encounter e, Guid id) => (CombatValidation.Participant(e, id).Conditions ?? []).Any(c => c.DefinitionId == "hidden");
    // Some do mapa para quem não é do mesmo lado, até alguém o ver sem nada no caminho.
    internal static bool Concealed(Encounter e, SpatialScene scene, SpatialToken token, Guid[] observers) => Hidden(e, token.CharacterId)
        && !scene.Tokens.Any(o => observers.Contains(o.CharacterId) && (o.Team is not null && o.Team == token.Team || SpatialService.Cover(scene, o, token) == 0 && SpatialService.Ray(scene, o, token, true)
            && !(CombatValidation.Participant(e, o.CharacterId).Conditions ?? []).Any(c => c.DefinitionId is "blind" or "unconscious")));
    internal static Result<bool> ValidateHide(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; if (Hidden(e, actor)) return Result<bool>.Fail("already_hidden");
        // Às claras não se esconde: contra cada adversário é preciso cobertura ou estar fora da linha de visão.
        if (ArenaRules.Attached(state, e) && Watchers(state, e, actor).Any(id => SpatialCombat.Cover(state, e, id, actor) == 0 && SpatialCombat.LineOfEffect(state, e, id, actor))) return Result<bool>.Fail("hide_requires_cover");
        return CombatValidation.Cost(e.Turn!, CombatValidation.Participant(state, e, actor), CombatCost.Main);
    }
    // Furtividade contra a percepção passiva de cada adversário, como em D&D: 10 mais o bônus.
    internal static void Hide(CombatSession s, Guid actor)
    {
        s.Spend(CombatCost.Main); var natural = s.Dice.Draw(20); var total = natural + CheckRules.Bonus(s.State, s.Sheet(actor), "stealth", AttributeKind.Speed, null);
        var passed = Watchers(s.State, s.Encounter, actor).All(id => total >= 10 + CheckRules.Bonus(s.State, s.Sheet(id), "perception", AttributeKind.Will, null)); if (passed) s.AddCondition(actor, CombatSession.BuiltIn("hidden", actor));
        s.Event("hide", actor, message: passed ? "Escondeu-se." : "Não conseguiu se esconder.", details: new(0, s.CommandId, s.Time, "hide", Natural: natural, AttackTotal: total, Hit: passed));
    }
    // Atacar revela. O acerto com Mirar não, para quem tem o talento e ainda está fora de vista ou com cobertura.
    public static void Attacked(CombatSession s, Guid actor, bool aimed, bool hit, Guid target)
    {
        if (!Hidden(s.Encounter, actor)) return;
        if (aimed && hit && TalentEffects.Has(s.State, s.Sheet(actor), TalentEffectKind.HiddenShot) && (!ArenaRules.Attached(s.State, s.Encounter) || SpatialCombat.Cover(s.State, s.Encounter, target, actor) > 0)) return;
        s.SetParticipant(actor, p => p with { Conditions = [.. (p.Conditions ?? []).Where(c => c.DefinitionId != "hidden")] }); s.Event("revealed", actor, message: "O ataque revelou a posição.");
    }
}
