using Dualidade.Domain;

namespace Dualidade.Rules;

// A aprendizagem convencional é individual, persistida e aprovada pelo mestre.
// Apenas definições públicas independentes são expostas nesta etapa; originais e
// conteúdo reservado não são convertidos em conhecimento por flags do catálogo.
public static class VoxLearningRules
{
    public static bool IsAction(SheetAction action) => action is SheetAction.InitializeVoxKnowledge
        or SheetAction.LearnVox or SheetAction.ReviseVoxKnowledge or SheetAction.RegisterVoxOriginal or SheetAction.ReviseVoxOriginal;

    public static VoxLearningView? Project(SheetState sheet, bool gm = false, CampaignState? campaign = null)
    {
        if (sheet.VoxKnowledge is not { } knowledge || !VoxRules.ValidKnowledge(knowledge)) return null;
        var slots = VoxRules.LearningSlots(sheet, campaign);
        return slots.IsSuccess ? new(slots.Value, knowledge.Learned.ToArray(), VoxRules.IsMaster(sheet) ? !sheet.VoxMasterBonusUsed : null, gm ? knowledge.Original : null) : null;
    }

    public static bool SameKnowledge(VoxKnowledge? a, VoxKnowledge? b) => a is null ? b is null
        : b is not null && a.Original == b.Original && a.Learned.SequenceEqual(b.Learned);

    internal static bool Published(ManifestationDefinition d) => d.Category == ManifestationCategory.Vox
        && d.VoxGrade is >= 0 and <= 9 && d.Verified && d.Visibility == AssetVisibility.Campaign
        && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null
        && d.Origin.SourceId is null && d.InheritsId is null && d.Access.MasteryId == "vox"
        && AssetCatalogRules.ValidManifestation(d);

    public static Result<SheetState> Prepare(CampaignState state, Guid characterId, SheetChange change, bool gm)
    {
        if (!gm) return Result<SheetState>.Fail("forbidden");
        if (!IsAction(change.Action) || !AssetCatalogRules.Text(change.Reason)
            || change != new SheetChange(change.Action, Reason: change.Reason, VoxDefinition: change.VoxDefinition))
            return Result<SheetState>.Fail("invalid_vox_learning_command");
        if (state.Characters.SingleOrDefault(c => c.Id == characterId)?.Sheet is not { } sheet)
            return Result<SheetState>.Fail("sheet_not_initialized");
        if (!TableRules.SafeBoundary(state) || (state.Encounters ?? []).Any(e => e.Started && !e.Ended
            && e.Participants.Any(p => p.Profile.CharacterId == characterId)))
            return Result<SheetState>.Fail("vox_learning_unavailable");
        if (change.Action == SheetAction.InitializeVoxKnowledge)
        {
            if (change.VoxDefinition is not null) return Result<SheetState>.Fail("invalid_vox_learning_command");
            if (sheet.VoxKnowledge is not null) return Result<SheetState>.Fail("vox_knowledge_already_confirmed");
            return Result<SheetState>.Success(sheet with { VoxKnowledge = new([]) });
        }
        if (change.VoxDefinition is not { } pin || !AssetCatalogRules.Text(pin.Id, 100) || !AssetCatalogRules.Text(pin.Version, 100))
            return Result<SheetState>.Fail("invalid_vox_learning_command");
        if (sheet.VoxKnowledge is not { } knowledge || !VoxRules.ValidKnowledge(knowledge))
            return Result<SheetState>.Fail("vox_knowledge_unconfirmed");
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        var scope = (state.Assets?.Scopes ?? []).SingleOrDefault(s => s.End is null);
        var current = scope is null ? definitions.LastOrDefault(d => d.Id == pin.Id)
            : definitions.SingleOrDefault(d => d.Id == pin.Id && scope.Pins.Any(p => p.Id == d.Id && p.Version == d.Version));
        if (change.Action == SheetAction.RegisterVoxOriginal)
            return VoxOriginalRules.Register(state, characterId, sheet, current, pin, change.Reason!);
        if (change.Action == SheetAction.ReviseVoxOriginal)
            return VoxOriginalRules.Revise(state, characterId, sheet, current, pin);
        if (current is null || !Published(current) || current.Version != pin.Version)
            return Result<SheetState>.Fail("vox_definition_unavailable");
        if (change.Action == SheetAction.LearnVox)
        {
            var learned = VoxRules.PrepareLearning(sheet, knowledge, current, state);
            return learned.IsSuccess ? Result<SheetState>.Success(sheet with { VoxKnowledge = learned.Value! })
                : Result<SheetState>.Fail(learned.Error!);
        }
        var previous = knowledge.Learned.SingleOrDefault(p => p.Id == pin.Id);
        if (previous is null || previous == pin) return Result<SheetState>.Fail("vox_revision_unavailable");
        var old = definitions.SingleOrDefault(d => d.Id == previous.Id && d.Version == previous.Version);
        // Revisão editorial de mesma identidade/grau, não uma nova aprendizagem ou troca.
        if (old is null || !Published(old) || old.VoxGrade != current.VoxGrade)
            return Result<SheetState>.Fail("vox_revision_unavailable");
        return Result<SheetState>.Success(sheet with
        {
            VoxKnowledge = knowledge with { Learned = knowledge.Learned.Select(p => p.Id == pin.Id ? pin : p).ToArray() }
        });
    }
}
