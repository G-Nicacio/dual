using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record VoxGradeBaseline(int Grade, decimal ReferenceEnergy, decimal LearningIntelligence);
public sealed record VoxCastPreparation(bool Known, bool Recites, bool Amplified, int MasteryRank,
    int ExtraDice, decimal AccuracyBonus, decimal MagnitudeMultiplier);

// Políticas puras do L03. Não são comandos, autorizações de catálogo ou executores.
// O chamador futuro resolve a definição/revisão, identidade, conhecimento e evidência no servidor.
public static class VoxRules
{
    public const decimal MinimumOriginalIntelligence = 1000;
    private static readonly decimal[] ReferenceEnergy = [0, 100, 180, 280, 400, 550, 700, 900, 1100, 1300];
    private static readonly decimal[] LearningIntelligence = [1, 10, 20, 40, 70, 120, 200, 330, 550, 900];

    public static Result<VoxGradeBaseline> Baseline(int grade) => grade is >= 0 and <= 9
        ? Result<VoxGradeBaseline>.Success(new(grade, ReferenceEnergy[grade], LearningIntelligence[grade]))
        : Result<VoxGradeBaseline>.Fail("invalid_vox_grade");

    private static bool ValidPin(DefinitionPin? pin) => pin is not null && AssetCatalogRules.Text(pin.Id, 100)
        && AssetCatalogRules.Text(pin.Version, 100);

    private static bool ValidOriginal(VoxOriginal original) => original.CreatorId != Guid.Empty && ValidPin(original.Definition)
        && AssetCatalogRules.Text(original.MasteryId, 100) && original.MasteryId != "vox"
        && AssetCatalogRules.Text(original.ResearchEvidence, 1000);

    public static bool ValidKnowledge(VoxKnowledge? knowledge)
    {
        if (knowledge is null || knowledge.Learned is not { Length: <= ReviewedVoxStudy.MaximumStoredSlots } learned || !learned.All(ValidPin)
            || learned.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != learned.Length) return false;
        return knowledge.Original is not { } original || ValidOriginal(original)
            && learned.All(p => p.Id != original.Definition.Id);
    }

    private static int? MasteryRank(SheetState sheet)
    {
        var ranks = sheet.Masteries.Where(m => m.GroupId == "vox").ToArray();
        return ranks.Length == 0 ? 0 : ranks.Length == 1 && ranks[0].Rank is >= 0 and <= 5 ? ranks[0].Rank : null;
    }

    internal static bool IsMaster(SheetState sheet) => MasteryRank(sheet) == 5;

    public static Result<int> LearningSlots(SheetState sheet, CampaignState? campaign = null)
    {
        var rank = MasteryRank(sheet);
        return sheet.Level is >= 1 and <= 10 && rank is not null
            ? Result<int>.Success(5 + 2 * (sheet.Level - 1) + (rank >= 4 ? 5 : 0)
                + (campaign is null ? 0 : ReviewedVoxStudy.AdditionalSlots(campaign, sheet)))
            : Result<int>.Fail("invalid_vox_progression");
    }

    private static bool Conventional(ManifestationDefinition definition) => definition.Category == ManifestationCategory.Vox
        && definition.VoxGrade is >= 0 and <= 9 && definition.Verified && AssetCatalogRules.ValidManifestation(definition);

    private static bool MeetsLearningIntelligence(SheetState sheet, decimal minimum)
    {
        var derived = SheetRules.Derive(sheet);
        return derived.IsSuccess && derived.Value!.SingleOrDefault(a => a.Kind == AttributeKind.Intelligence)
            is { Available: true } intelligence && intelligence.Base >= minimum;
    }

    public static Result<VoxKnowledge> PrepareLearning(SheetState sheet, VoxKnowledge? knowledge, ManifestationDefinition definition, CampaignState? campaign = null)
    {
        if (!ValidKnowledge(knowledge)) return Result<VoxKnowledge>.Fail("vox_knowledge_unconfirmed");
        if (!Conventional(definition)) return Result<VoxKnowledge>.Fail("vox_definition_unavailable");
        var current = knowledge!;
        if (current.Learned.Any(p => p.Id == definition.Id) || current.Original?.Definition.Id == definition.Id)
            return Result<VoxKnowledge>.Fail("vox_already_registered");
        var slots = LearningSlots(sheet, campaign);
        if (!slots.IsSuccess) return Result<VoxKnowledge>.Fail(slots.Error!);
        if (current.Learned.Length >= slots.Value) return Result<VoxKnowledge>.Fail("vox_slots_full");
        if (!MeetsLearningIntelligence(sheet, LearningIntelligence[definition.VoxGrade!.Value]))
            return Result<VoxKnowledge>.Fail("vox_learning_intelligence_insufficient");
        return Result<VoxKnowledge>.Success(current with { Learned = [.. current.Learned, new(definition.Id, definition.Version)] });
    }

    // O alvo único que exige acerto e o encantamento são talentos diferentes, então somam.
    private static decimal Trained(CampaignState? campaign, SheetState sheet, ManifestationDefinition definition, bool known, bool recite) => campaign is null || !known ? 0
        : (recite ? TalentEffects.Value(campaign, sheet, TalentEffectKind.VoxRecited) : 0)
            + (definition.Targeting is { Resolution: ResolutionKind.Attack } target && string.IsNullOrWhiteSpace(target.Area) ? TalentEffects.Value(campaign, sheet, TalentEffectKind.VoxStrike) : 0);
    public static Result<VoxCastPreparation> PrepareCast(SheetState sheet, VoxKnowledge? knowledge,
        ManifestationDefinition definition, bool recite, CampaignState? campaign = null)
    {
        if (!ValidKnowledge(knowledge)) return Result<VoxCastPreparation>.Fail("vox_knowledge_unconfirmed");
        if (!Conventional(definition)) return Result<VoxCastPreparation>.Fail("vox_definition_unavailable");
        if (RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible)
            return Result<VoxCastPreparation>.Fail("vox_racial_access_unavailable");
        var pin = knowledge!.Learned.SingleOrDefault(p => p.Id == definition.Id);
        if (pin is not null && pin.Version != definition.Version)
            return Result<VoxCastPreparation>.Fail("vox_knowledge_revision_pending");
        var known = pin is not null;
        if (!known && !recite) return Result<VoxCastPreparation>.Fail("vox_recitation_required");
        if (recite && string.IsNullOrWhiteSpace(definition.Activation.Recitation))
            return Result<VoxCastPreparation>.Fail("vox_recitation_unavailable");
        var rank = MasteryRank(sheet);
        if (rank is null) return Result<VoxCastPreparation>.Fail("invalid_vox_progression");
        var trick = definition.VoxGrade == 0;
        var amplified = known && recite && !trick;
        // A INT mínima pertence exclusivamente ao aprendizado. A INT efetiva na resolução,
        // os dados, o acerto/CD pertinentes, custo e janela ainda dependem do executor.
        return Result<VoxCastPreparation>.Success(new(known, recite, amplified, rank.Value,
            Math.Min(rank.Value, trick ? 1 : 3), rank.Value + (amplified ? 3 : 0) + Trained(campaign, sheet, definition, known, recite), amplified ? 1.5m : 1m));
    }

    // Pesquisa e originalidade são arbitradas pelo mestre, não inferidas de texto ou geradas.
    // Não transfere/cria manifestação, não importa ficha, não concede maestria nem classe.
    public static Result<VoxKnowledge> PrepareOriginal(SheetState sheet, VoxKnowledge? knowledge, Guid creatorId,
        ManifestationDefinition definition, string masteryId, string researchEvidence)
    {
        if (!ValidKnowledge(knowledge)) return Result<VoxKnowledge>.Fail("vox_knowledge_unconfirmed");
        var current = knowledge!;
        if (current.Original is not null) return Result<VoxKnowledge>.Fail("vox_original_already_registered");
        if (sheet.Level != 10 || MasteryRank(sheet) != 5 || !MeetsLearningIntelligence(sheet, MinimumOriginalIntelligence))
            return Result<VoxKnowledge>.Fail("vox_original_requirements_unmet");
        if (RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible)
            return Result<VoxKnowledge>.Fail("vox_racial_access_unavailable");
        var original = new VoxOriginal(creatorId, new(definition.Id, definition.Version), masteryId, researchEvidence);
        if (definition.Category != ManifestationCategory.VoxZero || definition.VoxGrade is not null || !definition.ManualOnly
            || definition.VoxOriginalCreatorId != creatorId || !AssetCatalogRules.ValidManifestation(definition) || !ValidOriginal(original)
            || definition.Access.MasteryId != masteryId
            || current.Learned.Any(p => p.Id == definition.Id)) return Result<VoxKnowledge>.Fail("invalid_vox_original");
        return Result<VoxKnowledge>.Success(current with { Original = original });
    }
}
