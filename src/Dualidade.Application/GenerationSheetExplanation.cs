using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Como cada escolha da ficha integral foi definida (D09-137). Só o que o pedido e o sorteio demonstram, nunca um motivo narrado.
public enum GenerationSheetChoiceOrigin
{
    Master,      // O mestre pediu exatamente isto.
    Determined,  // Com as escolhas do mestre e o que o candidato pode ter, não havia outro resultado. No catálogo inteiro: saiu da avaliação de todos os possíveis.
    Drawn        // Sorteado, com mais de um resultado possível.
}
// RequiredBy: os talentos desta ficha que exigem este. É um fato da ficha, não a causa do sorteio.
public sealed record GenerationSheetTalentFact(string Id, string Name, bool Present, GenerationSheetChoiceOrigin Origin,
    // Ausente no catálogo inteiro, onde o conjunto é grande demais para a contagem exata.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Chance, string[] RequiredBy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StarterTalentPreference? Preference = null,
    // A preferência é da escolha inteligente, não do mestre.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Suggested = false);
// Maximum = FromLevel + FromConstitution + Other. Current = Maximum - Deficit.
public sealed record GenerationSheetHp(decimal FromLevel, decimal Constitution, decimal FromConstitution, decimal Other, decimal Maximum, decimal Deficit, decimal Current);
// Reserve é a parte do estoque verdadeiro que o personagem acessa; Protected nunca sai. Current = Reserve - Deficit.
public sealed record GenerationSheetEnergy(decimal Stock, decimal Protected, decimal Reserve, decimal Deficit, decimal Current);
// Sem ModelId é a posição que ficou vazia no sorteio. Sem Chance, a peça foi indicada diretamente e não passou por sorteio.
public sealed record GenerationSheetEquipmentFact(EquipmentPlacement Placement, GenerationSheetChoiceOrigin Origin,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Version = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Chance = null);
// Chance é a de este Vox entrar na lista, contada antes do sorteio dela. Sem Chance, o mestre indicou este Vox e não houve sorteio de lista.
public sealed record GenerationSheetSpellFact(string Id, string Version, string Name, GenerationSheetChoiceOrigin Origin,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Chance = null);
// Percent só existe quando o conhecimento inteiro era ocasional: sai, ou não, uma vez por candidato. Known false é quem não foi sorteado.
public sealed record GenerationSheetVoxFact(bool Known, GenerationSheetSpellFact[] Spells,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Percent = null);
public enum GenerationSheetGrantKind { Innate, Relic, Profane, Avatar, FirstEcho, Immortality, Natural, Acceptance }
// Concessões nunca são sorteadas: cada uma só está aqui porque o mestre a digitou para este candidato. Attribute e Value, só no atributo natural.
public sealed record GenerationSheetGrantFact(GenerationSheetGrantKind Kind, string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Source = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Attribute = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Value = null);
// O mesmo resumo que a ficha do personagem mostra, da mesma projeção (D09-190).
public sealed record GenerationSheetSummary(SheetBudget Budget, SheetSpent Spent, AttributeDerived[] Attributes, SkillAllocation[] Skills, MasteryProgress[] Masteries,
    decimal HpMaximum, decimal? CurrentHp, decimal? CurrentEnergy,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, int>? TalentSkillBonuses = null);
public sealed record GenerationSheetExplanationRow(int Slot, GenerationSheetSummary Summary, GenerationSheetTalentFact[] Talents, GenerationSheetHp Hp,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationSheetEnergy? Energy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationSheetEquipmentFact[]? Equipment = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationSheetVoxFact? Vox = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationSheetGrantFact[]? Grants = null);
public sealed record GenerationSheetExplanationRequest([property: JsonRequired] string Seal, [property: JsonRequired] GenerationStarterRequest Selection);
public sealed record GenerationSheetExplanationResult(string Seal, GenerationSheetExplanationRow[] Candidates);

public static class GenerationSheetExplanation
{
    internal sealed record Source(CandidateMasteries Mastery, VerifiedTalentContext Authority, GenerationSeed Seed);

    internal static Result<GenerationSheetExplanationRow> Explain(CampaignState state, GenerationStarterRequest input, GenerationStarterRow row, SheetState sheet, Source source)
    {
        var talents = Talents(state, row, source);
        if (!talents.IsSuccess)
            return Fail(talents.Error!);
        var constitution = SheetRules.Derive(sheet).Value!.Single(item => item.Kind == AttributeKind.Constitution).Effective;
        var (level, maximum) = (SheetRules.LevelHp(sheet.Level), SheetRules.HpMaximum(sheet));
        var hp = new GenerationSheetHp(level, constitution, 3 * constitution, maximum - level - 3 * constitution, maximum, maximum - row.Hp!.Value, row.Hp.Value);
        GenerationSheetEnergy? energy = null;
        if (row.Energy is { } current && EnergyRules.Derive(sheet).Value is { } derived)
            energy = new(derived.Stock, derived.Protected, derived.Reserve, derived.Reserve - current, current);
        var equipment = Equipment(state, input, row, sheet, source);
        if (!equipment.IsSuccess)
            return Fail(equipment.Error!);
        var grants = Grants(row);
        var view = SheetRules.Project(sheet, true, campaign: state);
        var summary = new GenerationSheetSummary(view.Budget, view.Spent, view.Attributes, view.Skills, view.Masteries, view.HpMaximum, view.CurrentHp, view.CurrentEnergy, view.TalentSkillBonuses);
        return Result<GenerationSheetExplanationRow>.Success(new(row.Slot, summary, talents.Value!, hp, energy, equipment.Value!.Length == 0 ? null : equipment.Value,
            Vox(input, row), grants.Length == 0 ? null : grants));
    }

    private static GenerationSheetVoxFact? Vox(GenerationStarterRequest input, GenerationStarterRow row)
    {
        if (input.InitialVox is null)
            return null;
        if (row.Vox is not { } plan)
            return new(false, [], input.VoxPercent);
        return new(true, [.. plan.Learned.Select(item =>
        {
            if (plan.Assisted is not { } assisted)
                return new GenerationSheetSpellFact(item.Pin.Id, item.Pin.Version, item.Name, GenerationSheetChoiceOrigin.Master);
            // A escolha pela função não sorteia: não há chance a dizer.
            if (assisted.Fits is not null)
                return new(item.Pin.Id, item.Pin.Version, item.Name, GenerationSheetChoiceOrigin.Determined);
            // Pesos iguais e sem repetição: a chance de um Vox é a parte do grupo dele que coube na lista. Na preferência, os pagáveis enchem a lista antes.
            var payable = item.Payment.Status == "payable";
            var (taken, group) = assisted.Policy switch
            {
                "only-payable" => (plan.Learned.Length, assisted.InitiallyPayable),
                "prefer-payable" when payable => (Math.Min(plan.Learned.Length, assisted.InitiallyPayable), assisted.InitiallyPayable),
                "prefer-payable" => (plan.Learned.Length - assisted.InitiallyPayable, assisted.Eligible - assisted.InitiallyPayable),
                _ => (plan.Learned.Length, assisted.Eligible)
            };
            return new(item.Pin.Id, item.Pin.Version, item.Name, taken == group ? GenerationSheetChoiceOrigin.Determined : GenerationSheetChoiceOrigin.Drawn, (double)taken / group);
        })], input.VoxPercent);
    }

    private static GenerationSheetGrantFact[] Grants(GenerationStarterRow row)
    {
        var grants = new List<GenerationSheetGrantFact>();
        if ((row.InitialInnate ?? row.InitialProfane?.Choice.Innate) is { } innate)
            grants.Add(new(GenerationSheetGrantKind.Innate, innate.Name));
        if ((row.InitialRelic ?? row.InitialProfane?.RelicPlan ?? row.InitialFirstEcho?.RelicPlan) is { } relic)
            grants.Add(new(GenerationSheetGrantKind.Relic, relic.Name, relic.Choice.Source));
        if (row.InitialProfane is { } profane)
            grants.Add(new(GenerationSheetGrantKind.Profane, "Transformação em Profano", profane.Choice.TransformationSource));
        if (row.AvatarAcquisition is { } avatar)
            grants.Add(new(GenerationSheetGrantKind.Avatar, avatar.Moment, avatar.Source));
        if (row.InitialFirstEcho is { } echo)
            grants.Add(new(GenerationSheetGrantKind.FirstEcho, echo.Choice.Moment, echo.Choice.Source));
        if (row.Immortality is { } immortal)
            grants.Add(new(GenerationSheetGrantKind.Immortality, immortal.Acquisition.Moment, immortal.Acquisition.Source));
        grants.AddRange((row.InitialNaturals ?? []).Select(grant => new GenerationSheetGrantFact(GenerationSheetGrantKind.Natural, "", grant.Source, grant.Kind, grant.Value)));
        grants.AddRange((row.InitialAcceptanceCapacities ?? []).Select(item => new GenerationSheetGrantFact(GenerationSheetGrantKind.Acceptance, item.Name, item.Source)));
        return [.. grants];
    }

    private static Result<GenerationSheetTalentFact[]> Talents(CampaignState state, GenerationStarterRow row, Source source)
    {
        var preferences = row.TalentPlan?.Preferences ?? [];
        if (row.TalentPlan?.Catalog is { } reading)
        {
            var packages = CandidateTalentEligibility.Inspect(source.Mastery, new(), source.Authority);
            if (!packages.IsSuccess)
                return Result<GenerationSheetTalentFact[]>.Fail(packages.Error!);
            var requirements = packages.Value!.Talents.ToDictionary(item => item.Pin.Id, item => item.PrerequisitePackage, StringComparer.Ordinal);
            var own = reading.Chosen.Select(item => item.Id).ToArray();
            // Só os da ficha e os que o mestre marcou: listar os outros duzentos não explica nada.
            return Result<GenerationSheetTalentFact[]>.Success([.. own.Concat(preferences.Select(item => item.Id)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(id =>
            {
                var preference = preferences.SingleOrDefault(item => item.Id == id);
                return new GenerationSheetTalentFact(id, state.TalentCatalog!.Single(item => item.Id == id).Name, own.Contains(id, StringComparer.Ordinal),
                    preference?.Mode is CandidateTalentPreference.Required or CandidateTalentPreference.Excluded ? GenerationSheetChoiceOrigin.Master
                        : reading.Chosen.Any(item => item.Id == id && item.Utility is not null) ? GenerationSheetChoiceOrigin.Determined : GenerationSheetChoiceOrigin.Drawn, null,
                    own.Contains(id, StringComparer.Ordinal) ? [.. own.Where(other => other != id && requirements[other].Contains(id, StringComparer.Ordinal))] : [], preference);
            })]);
        }
        // Sem preferência a ficha vem de ChooseRecipe, que sorteia com igual chance entre os mesmos pacotes contados aqui.
        var counted = ReviewedStarterTalents.ChoosePreferred(source.Mastery, source.Authority, preferences, source.Seed, (ulong)row.Slot, row.TalentPlan?.Depth, row.TalentPlan?.Pairs);
        if (!counted.IsSuccess)
            return Result<GenerationSheetTalentFact[]>.Fail(counted.Error!);
        var inspected = CandidateTalentEligibility.Inspect(source.Mastery, new(), source.Authority);
        if (!inspected.IsSuccess)
            return Result<GenerationSheetTalentFact[]>.Fail(inspected.Error!);
        var needs = inspected.Value!.Talents.ToDictionary(item => item.Pin.Id, item => item.PrerequisitePackage, StringComparer.Ordinal);
        var present = row.Talents.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        return Result<GenerationSheetTalentFact[]>.Success(ReviewedStarterTalents.Policies(state).Select(policy => policy.Definition.Id).Order(StringComparer.Ordinal).Select(id =>
        {
            var preference = preferences.SingleOrDefault(item => item.Id == id);
            var chance = counted.Value!.Chances.GetValueOrDefault(id);
            return new GenerationSheetTalentFact(id, state.TalentCatalog!.Single(item => item.Id == id).Name, present.Contains(id),
                preference?.Mode is CandidateTalentPreference.Required or CandidateTalentPreference.Excluded ? GenerationSheetChoiceOrigin.Master
                    : chance is 0 or 1 ? GenerationSheetChoiceOrigin.Determined : GenerationSheetChoiceOrigin.Drawn,
                chance, present.Contains(id) ? [.. present.Where(other => other != id && needs[other].Contains(id, StringComparer.Ordinal)).Order(StringComparer.Ordinal)] : [], preference, row.TalentPlan?.Suggested?.Contains(id, StringComparer.Ordinal) == true);
        }).ToArray());
    }

    private static Result<GenerationSheetEquipmentFact[]> Equipment(CampaignState state, GenerationStarterRequest input, GenerationStarterRow row, SheetState sheet, Source source)
    {
        if (row.Equipment is not { } plan || input.Equipment is not { Length: > 0 } requested)
            return Result<GenerationSheetEquipmentFact[]>.Success([]);
        var choices = requested.Where(choice => choice.Percent is null).ToArray();
        GenerationSheetEquipmentFact Chosen(ManualEquipmentRow item) => item.Placement == EquipmentPlacement.Carried && plan.Occasional?.SingleOrDefault(piece => piece.Fits && piece.ModelId == item.ModelId && piece.Version == item.Version) is { } drawn
            ? new(item.Placement, GenerationSheetChoiceOrigin.Drawn, item.ModelId, item.Version, (double)drawn.Percent / 100)
            : new(item.Placement, GenerationSheetChoiceOrigin.Master, item.ModelId, item.Version);
        if (!input.AssistedEquipment || choices.Length == 0)
            return Result<GenerationSheetEquipmentFact[]>.Success(plan.Items.Select(Chosen).ToArray());
        var chances = AssistedCandidateEquipment.Chances(state, sheet, choices, source.Seed, (ulong)row.Slot, input.AssistedRarityWeights, input.LegendaryEquipment, plan.Advice, input.EquipmentLocks);
        if (!chances.IsSuccess)
            return Result<GenerationSheetEquipmentFact[]>.Fail(chances.Error!);
        return Result<GenerationSheetEquipmentFact[]>.Success([.. plan.Items.Where(item => item.Placement == EquipmentPlacement.Carried).Select(Chosen),
            .. chances.Value!.GroupBy(item => item.Placement).Select(options =>
            {
                var made = plan.Items.SingleOrDefault(item => item.Placement == options.Key);
                // A posição que o mestre travou deixou de ser sorteio.
                if (input.EquipmentLocks?.Any(item => item.Slot == row.Slot && item.Placement == options.Key) == true)
                    return new GenerationSheetEquipmentFact(options.Key, GenerationSheetChoiceOrigin.Master, made?.ModelId, made?.Version);
                var drawn = options.Single(item => item.ModelId == made?.ModelId && item.Version == made?.Version);
                // Só uma opção com chance: não havia outro resultado, mesmo que a soma em ponto flutuante não dê 1 exato.
                return new GenerationSheetEquipmentFact(options.Key, options.Count(item => item.Chance > 0) == 1 ? GenerationSheetChoiceOrigin.Determined : GenerationSheetChoiceOrigin.Drawn,
                    drawn.ModelId, drawn.Version, options.Count(item => item.Chance > 0) == 1 ? 1 : drawn.Chance);
            })]);
    }

    private static Result<GenerationSheetExplanationRow> Fail(string error) => Result<GenerationSheetExplanationRow>.Fail(error);
}
