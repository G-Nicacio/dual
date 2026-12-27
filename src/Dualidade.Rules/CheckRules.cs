using Dualidade.Domain;

namespace Dualidade.Rules;

// Testes rolados pelo servidor, dentro ou fora de combate. A repetição de um talento sai sozinha quando o teste falha.
public static class CheckRules
{
    public const int Kept = 50;
    public const decimal SceneSeconds = 3600;
    public static AttributeKind? DefaultAttribute(string? skill) => skill switch
    {
        "athletics" => AttributeKind.Strength,
        "acrobatics" or "stealth" or "reflexes" or "instinct" => AttributeKind.Speed,
        "sleight-of-hand" => AttributeKind.Precision,
        "investigation" or "medicine" or "knowledge" or "manipulation" => AttributeKind.Intelligence,
        "perception" or "insight" or "persuasion" or "deception" or "intimidation" => AttributeKind.Will,
        _ => null
    };

    // ---- Cena

    // A cena é uma só para todos os talentos da pessoa: acaba no fim do combate, no descanso ou uma hora depois de começar, não uma hora depois de cada uso.
    private static bool ByScene(TalentAcquisition t) => t.RestRecharge == RechargeKind.Scene;
    internal static SheetState NewScene(SheetState sheet, decimal now) => !sheet.Talents.Any(ByScene) ? sheet
        : sheet with { SceneStartedAt = now, Talents = [.. sheet.Talents.Select(t => ByScene(t) ? t with { RemainingUses = t.MaxUses } : t)] };
    internal static CampaignState SceneByTime(CampaignState state)
    {
        var now = state.Timeline?.Seconds ?? 0; bool Over(CharacterRecord c) => c.Sheet is { } sheet && sheet.Talents.Any(ByScene) && now - (sheet.SceneStartedAt ?? 0) >= SceneSeconds;
        // Um salto de várias horas passa por várias cenas; a atual começou na última virada.
        SheetState Next(SheetState sheet) { var start = sheet.SceneStartedAt ?? 0; return NewScene(sheet, start + Numbers.Floor((now - start) / SceneSeconds) * SceneSeconds); }
        return !state.Characters.Any(Over) ? state : state with { Characters = [.. state.Characters.Select(c => Over(c) ? c with { Sheet = Next(c.Sheet!) } : c)] };
    }

    // ---- Testes

    private static TalentEffectKind? Retry(CheckChange c) => c.Kind switch
    {
        CheckKind.Mental => TalentEffectKind.MentalRetry,
        CheckKind.Incantation => TalentEffectKind.IncantationRetry,
        _ => c.Skill switch
        {
            "investigation" or "perception" or "insight" => TalentEffectKind.InsightRetry,
            "persuasion" or "deception" or "intimidation" => TalentEffectKind.SocialRetry,
            _ => null
        }
    };
    public static Result<CheckChange> Normalize(CampaignState state, CheckChange c, bool gm)
    {
        var refused = Result<CheckChange>.Fail("invalid_check");
        if (!Enum.IsDefined(c.Kind) || state.Characters.FirstOrDefault(n => n.Id == c.CharacterId)?.Sheet is not { } sheet) return refused;
        if (c.Attribute is { } a && !Enum.IsDefined(a) || c.OpponentAttribute is { } b && !Enum.IsDefined(b) || c.Context is { } scope && !Enum.IsDefined(scope) || c.Difficulty is < 0 or > 1000 || c.Reason?.Length > 1000
            || c.Skill is not null && !SheetCatalog.Skills.Contains(c.Skill) || c.OpponentSkill is not null && !SheetCatalog.Skills.Contains(c.OpponentSkill)) return refused;
        if (c.OpponentId is { } other && (other == c.CharacterId || state.Characters.FirstOrDefault(n => n.Id == other)?.Sheet is null)) return refused;
        // A dificuldade, a oposição, o segredo e dizer que a situação é a do implante são do mestre.
        if (!gm && (c.Implants || c.Difficulty is not null || c.Secret || c.Context is not null || c.Kind is CheckKind.Mental or CheckKind.Incantation || c.Kind == CheckKind.Skill && (c.OpponentId is not null || c.OpponentSkill is not null || c.OpponentAttribute is not null))) return Result<CheckChange>.Fail("forbidden");
        if (c.Kind == CheckKind.Motivations) return c.OpponentId is null || c.Skill is not null || c.Attribute is not null || c.OpponentSkill is not null || c.OpponentAttribute is not null || c.Difficulty is not null || c.Context is not null ? refused
            : !TalentEffects.Has(state, sheet, TalentEffectKind.MotiveReading) ? Result<CheckChange>.Fail("talent_use_unavailable") : Result<CheckChange>.Success(c);
        if (c.Kind == CheckKind.Skill == (c.Skill is null) || c.Difficulty is not null && c.OpponentId is not null || c.OpponentId is null != (c.OpponentSkill is null)) return refused;
        if (c.Kind != CheckKind.Skill && c.Difficulty is null) return refused;
        var attribute = c.Attribute ?? (c.Kind == CheckKind.Skill ? DefaultAttribute(c.Skill) : AttributeKind.Will); var against = c.OpponentSkill is null ? null : c.OpponentAttribute ?? DefaultAttribute(c.OpponentSkill);
        if (attribute is null || c.OpponentSkill is not null && against is null) return refused;
        return !CombatMath.Available(sheet, attribute.Value) ? Result<CheckChange>.Fail("check_attribute_unavailable")
            : Result<CheckChange>.Success(c with { Attribute = attribute, OpponentAttribute = against, Context = c.Context ?? (c.Kind == CheckKind.Mental ? ReviewedCheckContext.MentalCondition : null) });
    }
    public static decimal Bonus(CampaignState state, SheetState sheet, string? skill, AttributeKind attribute, ReviewedCheckContext? context) => CombatMath.Mod(sheet, attribute)
        + (skill is not null ? CombatMath.Skill(sheet, skill, state, context) : context is { } scope ? ReviewedStarterTalents.ContextBonus(state, sheet, scope, null) : 0);
    public static Result<CampaignState> Apply(CampaignState state, Guid id, CheckChange change, bool gm, string seed)
    {
        var normal = Normalize(state, change, gm); if (!normal.IsSuccess) return Result<CampaignState>.Fail(normal.Error!); var c = normal.Value!;
        var at = state.Timeline?.Seconds ?? 0; var sheet = state.Characters.Single(n => n.Id == c.CharacterId).Sheet!; CheckRecord record;
        if (c.Kind == CheckKind.Motivations)
        {
            var found = state.Characters.Single(n => n.Id == c.OpponentId).Sheet!.Secrets.Motivations; if (string.IsNullOrWhiteSpace(found)) return Result<CampaignState>.Fail("motivations_not_written");
            record = new(id, at, c.CharacterId, c.Kind, null, 0, 0, OpponentId: c.OpponentId, Found: found);
        }
        else
        {
            var dice = new CombatDice(seed, 0); var natural = dice.Draw(20); int? again = null;
            var bonus = Bonus(state, sheet, c.Skill, c.Attribute!.Value, c.Context) + (c.Kind == CheckKind.Incantation ? TalentEffects.Value(state, sheet, TalentEffectKind.IncantationGuard) + RacialTalents.Interruption(state, sheet, at) : 0);
            if (c.Skill is { } trained) bonus += CyberneticsRules.Skill(state, c.CharacterId, trained, c.Implants);
            decimal? difficulty = c.Difficulty; var opposed = c.OpponentId is { } foe ? state.Characters.Single(n => n.Id == foe).Sheet : null;
            if (opposed is not null) difficulty = dice.Draw(20) + Bonus(state, opposed, c.OpponentSkill, c.OpponentAttribute!.Value, null);
            // Contra alguém, o empate é de quem resiste; contra uma dificuldade, alcançar basta.
            bool Beats(int die) => opposed is null ? die + bonus >= difficulty : die + bonus > difficulty;
            if (difficulty is not null && !Beats(natural) && Retry(c) is { } kind && TalentEffects.Usable(state, sheet, kind) is { } own)
            {
                again = dice.Draw(20); if (own.MaxUses is not null) sheet = sheet with { Talents = [.. sheet.Talents.Select(t => t == own ? t with { RemainingUses = t.RemainingUses - 1 } : t)] };
                state = state with { Characters = [.. state.Characters.Select(n => n.Id == c.CharacterId ? n with { Sheet = sheet } : n)] };
            }
            var best = Math.Max(natural, again ?? 0); record = new(id, at, c.CharacterId, c.Kind, c.Skill, natural, best + bonus, again, difficulty, difficulty is null ? null : Beats(best), c.Secret, c.OpponentId);
            if (c.Kind == CheckKind.Incantation && record.Passed == false) state = VoxRecitationRules.InterruptActor(state, id, c.CharacterId);
        }
        return Result<CampaignState>.Success(state with { Checks = [.. (state.Checks ?? []).TakeLast(Kept - 1), record] });
    }
}
