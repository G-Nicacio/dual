using Dualidade.Domain;

namespace Dualidade.Rules;

// O que os talentos autorizados mudam numa conta de Energy. Nunca é gravado: cada conta relê a campanha.
internal readonly record struct EnergyAdjustment(decimal Flow, EnergySavings? Savings, bool PreparationLost, decimal? Perfection = null);

// Talentos de Energy. Os números vêm da definição, e a mesma leitura serve à prévia e à cobrança.
public static class EnergyTalents
{
    public const decimal CommonSurcharge = .25m;

    internal static EnergySavings? Savings(CampaignState state, SheetState sheet)
    {
        if (sheet.Talents.Length == 0 || state.TalentExecutorAuthorizations is null) return null;
        var best = new Dictionary<TalentEffectKind, decimal>();
        foreach (var (_, effect) in TalentEffects.All(state, sheet))
            if (effect.Kind is >= TalentEffectKind.TechniqueSaving and <= TalentEffectKind.SurchargeRelief && effect.Value is { } value)
                // Na sobretaxa, melhor é a menor; no resto, o maior desconto.
                best[effect.Kind] = !best.TryGetValue(effect.Kind, out var known) ? value
                    : effect.Kind is TalentEffectKind.SurchargeStep or TalentEffectKind.VoxSurchargeStep ? Math.Min(known, value) : Math.Max(known, value);
        if (best.Count == 0) return null;
        decimal Of(TalentEffectKind kind) => best.GetValueOrDefault(kind);
        decimal? Step(TalentEffectKind kind) => best.TryGetValue(kind, out var value) ? value : null;
        // A política comum não diz que é de técnica inata; quem diz é a definição da manifestação.
        var innate = Of(TalentEffectKind.TechniqueSaving) == 0 ? "" : string.Concat((state.Assets?.Catalog?.Manifestations ?? [])
            .Where(d => d.Category == ManifestationCategory.Innate).SelectMany(d => (d.EnergyPolicyIds ?? []).Append(d.Id)).Distinct().Order(StringComparer.Ordinal).Select(id => $"\n{id}\n"));
        return new(Of(TalentEffectKind.TechniqueSaving), Of(TalentEffectKind.VoxSaving), Step(TalentEffectKind.SurchargeStep), Step(TalentEffectKind.VoxSurchargeStep),
            Of(TalentEffectKind.UpkeepSaving), Of(TalentEffectKind.VoxUpkeepSaving), (int)Of(TalentEffectKind.SurchargeRelief), innate);
    }

    // Manutenção tem talento próprio: o desconto do uso não entra nela, e o dela não entra no uso.
    internal static decimal CostShare(EnergySavings? savings, EnergyPolicy policy)
    {
        if (savings is null) return 1;
        var vox = policy.Category == EnergyCategory.Vox;
        if (policy.Maintenance) return 1 - (vox ? Math.Max(savings.Upkeep, savings.VoxUpkeep) : savings.Upkeep);
        return 1 - (vox ? savings.Vox : policy.Category == EnergyCategory.Relic || Innate(savings, policy) ? savings.Technique : 0);
    }
    private static bool Innate(EnergySavings savings, EnergyPolicy policy) => policy.Category == EnergyCategory.Conventional
        && (savings.InnateIds.Contains($"\n{policy.Id}\n", StringComparison.Ordinal) || policy.ManifestationId is { } id && savings.InnateIds.Contains($"\n{id}\n", StringComparison.Ordinal));

    internal static decimal SurchargeStep(EnergySavings? savings, EnergyPolicy policy) =>
        Math.Min(savings?.Step ?? CommonSurcharge, policy.Category == EnergyCategory.Vox ? savings?.VoxStep ?? CommonSurcharge : CommonSurcharge);

    internal static bool Preparable(TalentEffectKind kind) => kind is TalentEffectKind.SurchargeWaiver or TalentEffectKind.VoxSurchargeWaiver or TalentEffectKind.DoubleLimit;
    internal static bool Waives(EnergyPreparation? prepared, EnergyPolicy policy) => !policy.Maintenance && policy.Origin == EnergyOrigin.Own && policy.SurchargeApplies
        && (prepared?.Effect == TalentEffectKind.SurchargeWaiver || prepared?.Effect == TalentEffectKind.VoxSurchargeWaiver && policy.Category == EnergyCategory.Vox);

    // Uma manifestação só: devolve a vazão deste pagamento e a manifestação que gasta o preparo, se alguma aproveita.
    internal static (decimal Limit, string? Covered) Prepared(ResourceState resources, EnergyPolicy[] policies, bool simultaneous, EnergyDerived derived)
    {
        if (resources.Prepared is not { } prepared) return (derived.Limit, null);
        if (prepared.Effect != TalentEffectKind.DoubleLimit)
            return (derived.Limit, policies.Where(p => Waives(prepared, p) && p.ReferenceCost > 0 && EnergyRules.Accumulated(resources, p) > 0).Select(EnergyRules.Manifestation).FirstOrDefault());
        var bound = policies.Where(p => p.Origin == EnergyOrigin.Own && !p.IgnoreLimit && p.ReferenceCost > 0).ToArray();
        if (bound.Length == 0 || bound.Any(p => p.Maintenance) || bound.Select(EnergyRules.Manifestation).Distinct().Count() != 1) return (derived.Limit, null);
        var costs = bound.Select(p => EnergyRules.Cost(p, derived, EnergyRules.Accumulated(resources, p))).ToArray();
        return (simultaneous ? costs.Sum() : costs.Max()) > derived.Limit ? (checked(derived.Limit * 2), EnergyRules.Manifestation(bound[0])) : (derived.Limit, null);
    }
    internal static SheetState SpendPreparation(SheetState sheet) => sheet with
    {
        Resources = sheet.Resources! with { Prepared = null },
        Talents = sheet.Talents.Select(t => t.DefinitionId == sheet.Resources!.Prepared!.TalentId && t.Version == sheet.Resources.Prepared.Version && t.RemainingUses is > 0 ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray()
    };
    internal static bool PreparationLost(CampaignState state, SheetState sheet) => sheet.Resources?.Prepared is { } prepared
        && !TalentEffects.All(state, sheet).Any(x => x.Effect.Kind == prepared.Effect && x.Own.DefinitionId == prepared.TalentId && x.Own.Version == prepared.Version && TalentEffects.Left(x.Own));

    // Turno extra é turno próprio; ação adicional dentro do mesmo turno não chama isto (decisão do CCO de 27/12/2026).
    internal static void BeginTurn(CombatSession s, Guid actor)
    {
        var sheet = s.Sheet(actor); if (sheet.Resources is not { } resources || sheet.Talents.Length == 0 || !TalentEffects.Has(s.State, sheet, TalentEffectKind.SurchargeRelief)) return;
        s.SetSheet(actor, sheet with { Resources = resources with { Rhythm = new(resources.Rhythm?.Last ?? "", OwnTurn: true) } });
    }
    internal static void EndCombat(CombatSession s)
    {
        foreach (var id in s.Encounter.Participants.Select(p => p.Profile.CharacterId))
            if (s.Sheet(id) is { Resources: { Rhythm: { OwnTurn: true } rhythm } resources } sheet) s.SetSheet(id, sheet with { Resources = resources with { Rhythm = rhythm with { OwnTurn = false } } });
    }
    // Trocar de manifestação alivia a anterior em mais uma etapa: uma vez por turno próprio em combate, uma vez a cada 10 segundos fora dele.
    internal static SheetState Alternate(SheetState sheet, string current, int steps, decimal time)
    {
        var resources = sheet.Resources!; var round = decimal.Floor(time / 10); var rhythm = resources.Rhythm;
        if (rhythm?.Last == current) return sheet;
        var spent = rhythm?.ReliefRound is { } at && (rhythm.OwnTurn || at == round);
        var relieved = rhythm is not null && !spent && (resources.ManifestationOverloads ?? []).Any(o => o.ManifestationId == rhythm.Last && o.Accumulations > 0);
        return sheet with
        {
            Resources = resources with
            {
                Rhythm = new(current, relieved ? round : rhythm?.ReliefRound, rhythm?.OwnTurn ?? false),
                ManifestationOverloads = !relieved ? resources.ManifestationOverloads : [.. resources.ManifestationOverloads!.Select(o => o.ManifestationId == rhythm!.Last
                    ? o with { Accumulations = Math.Max(0, o.Accumulations - steps) } : o)]
            }
        };
    }

    internal static EnergyPreparationView[]? Available(CampaignState state, SheetState sheet)
    {
        if (sheet.Talents.Length == 0 || state.TalentExecutorAuthorizations is null) return null;
        var options = TalentEffects.All(state, sheet).Where(x => Preparable(x.Effect.Kind)).Select(x => new EnergyPreparationView(x.Effect.Kind, x.Own.DefinitionId, x.Own.RemainingUses)).ToArray();
        return options.Length == 0 ? null : options;
    }

    internal static decimal RestFactor(CampaignState state, SheetState sheet, ActivityInterval interval) => interval.Activity switch
    {
        ActivityKind.Meditation => (1 + TalentEffects.Value(state, sheet, TalentEffectKind.MeditationRecovery)) * (interval.Renewed ? 2 : 1),
        ActivityKind.Sleep => 1 + TalentEffects.Value(state, sheet, TalentEffectKind.SleepRecovery),
        _ => 1
    };

    // Entrar em meditação leva 10 minutos, que contam como repouso (decisão do CEO de 27/12/2026). Quem já estava meditando não recomeça.
    public const decimal MeditationEntrySeconds = 600;
    internal static RestParticipantPlan[] Settling(CampaignState state, RestParticipantPlan[] plans) => [.. plans.Select(plan =>
    {
        var sheet = state.Characters.Single(c => c.Id == plan.CharacterId).Sheet!; var entry = MeditationEntrySeconds * (1 - TalentEffects.Value(state, sheet, TalentEffectKind.MeditationEntry));
        var activities = new List<ActivityInterval>(); var left = entry;
        foreach (var activity in plan.Activities.OrderBy(a => a.StartOffset))
        {
            if (activity.Activity != ActivityKind.Meditation) { left = entry; activities.Add(activity); continue; }
            var split = Math.Min(activity.EndOffset, activity.StartOffset + left); left -= split - activity.StartOffset;
            if (split > activity.StartOffset) activities.Add(activity with { Activity = ActivityKind.Repose, EndOffset = split });
            if (split < activity.EndOffset) activities.Add(activity with { StartOffset = split });
        }
        return plan with { Activities = [.. activities] };
    })];
    // Os primeiros minutos de meditação do plano rendem em dobro. O uso sai aqui, no começo do descanso.
    internal static Result<RestParticipantPlan[]> Renew(CampaignState state, RestParticipantPlan[] plans)
    {
        var result = plans.ToArray();
        for (var i = 0; i < result.Length; i++)
        {
            if (!result[i].Renewal) continue;
            var index = state.Characters.FindIndex(c => c.Id == result[i].CharacterId); var sheet = state.Characters[index].Sheet!;
            if (TalentEffects.Usable(state, sheet, TalentEffectKind.MeditationRenewal) is not { } own) return Result<RestParticipantPlan[]>.Fail("talent_unavailable");
            var effect = TalentEffects.All(state, sheet).First(x => x.Own == own && x.Effect.Kind == TalentEffectKind.MeditationRenewal).Effect;
            var left = effect.Value!.Value * 60; var activities = new List<ActivityInterval>();
            foreach (var activity in result[i].Activities)
            {
                var length = activity.EndOffset - activity.StartOffset;
                if (activity.Activity != ActivityKind.Meditation || left <= 0) { activities.Add(activity); continue; }
                var renewed = Math.Min(left, length); left -= renewed;
                activities.Add(activity with { EndOffset = activity.StartOffset + renewed, Renewed = true });
                if (renewed < length) activities.Add(activity with { StartOffset = activity.StartOffset + renewed });
            }
            if (!activities.Any(a => a.Renewed)) return Result<RestParticipantPlan[]>.Fail("renewal_requires_meditation");
            result[i] = result[i] with { Activities = [.. activities] };
            state.Characters[index] = state.Characters[index] with { Sheet = sheet with { Talents = sheet.Talents.Select(t => t == own ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray() } };
        }
        return Result<RestParticipantPlan[]>.Success(result);
    }
}
