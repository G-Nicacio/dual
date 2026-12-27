using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record InitialCandidateRelic(int Slot, string RelicId, string PersonalizedForm, bool Consent, string Source);
public sealed record InitialCandidateRelicPlan(InitialCandidateRelic Choice, string Name, string Fingerprint, CharacterClass Class, int Cap);
public sealed record InitialCandidateRelicAttributes(InitialCandidateRelicPlan Plan, CandidateAttributes Attributes);

// The master explicitly attests the Relic's consent; no automated selection, new soul, transfer or executor.
// Ordinary humans and hybrids; N1–N4 confirmation, N5–N6 require the prospectively validated plan through confirmation.
// No inference of racial form or change to racial state.
public static class InitialCandidateRelicRules
{
    public static bool Valid(InitialCandidateRelic? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.RelicId, 100) && AssetCatalogRules.Text(choice.PersonalizedForm, 1000)
        && choice.Consent && AssetCatalogRules.Text(choice.Source, 1000);

    public static Result<InitialCandidateRelicPlan> Prepare(AssetState? assets, SheetState sheet, InitialCandidateRelic choice)
    {
        if (!Valid(choice)) return Result<InitialCandidateRelicPlan>.Fail("generation_relic_invalid_plan");
        if (!SupportsOrigin(sheet.RacialIdentity) || sheet.Level is < 1 or > 4
            || SheetRules.Class(sheet) != CharacterClass.Martial || sheet.AvatarAcquisition is not null
            || sheet.Secrets.Access is { FirstEcho: true } or { Avatar: true })
            return Result<InitialCandidateRelicPlan>.Fail("generation_relic_origin_unsupported");
        return Assess(assets, choice);
    }

    public static bool SupportsOrigin(RacialIdentity? identity) => identity is { Origin: RacialOrigin.Human }
        or
    {
        Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Demonic or RacialEnergyNature.Divine,
        Stage: HybridStage.Unawareness or HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance or HybridStage.Assimilation
    };

    // A high-level candidate needs its individual Relic plan before allocating points. The
    // evidence below describes prospective access in this preview only, not a persisted bond.
    // Never call the ordinary N1–N4 confirmation adapter with this partial result.
    public static Result<InitialCandidateRelicAttributes> BuildHighLevelAttributes(AssetState? assets,
        CandidateIdentityRequest request, InitialCandidateRelic choice, CandidateGeneticsRecipe genetics,
        GenerationSeed seed, string recipeId, VerifiedCandidateIdentity? originEvidence = null,
        VerifiedNaturalAttributes? naturals = null)
    {
        if (!Valid(choice) || request.CandidateId != $"quick-{choice.Slot}")
            return Result<InitialCandidateRelicAttributes>.Fail("generation_relic_invalid_plan");
        if (request.Level is < 5 or > 6 || request.Class != CharacterClass.Supernatural
            || request.Exceptions != CandidateIdentityException.None
            || !SupportsOrigin(new(request.Origin, request.Nature, request.Stage, "G09")))
            return Result<InitialCandidateRelicAttributes>.Fail("generation_relic_origin_unsupported");

        // Validate the ordinary racial basis independently of the future bond. Do not accept
        // pre-filled technique access, loss history, or a different candidate's stage evidence.
        var basis = CandidateIdentityRules.Resolve(request with { Class = CharacterClass.Martial, Level = 4 },
            evidence: originEvidence);
        if (!basis.IsSuccess)
            return Result<InitialCandidateRelicAttributes>.Fail(basis.Error!);
        if (!CandidateIdentityRules.OrdinaryMartialWithoutPowers(basis.Value!, allowHybrid: true,
            allowAdvancedHybrid: true, allowNarrativeUnawareness: true)
            || originEvidence is { Avatar: not null } or { FirstEcho: not null } or { Immortal: not null } or { Profane: not null })
            return Result<InitialCandidateRelicAttributes>.Fail("generation_relic_origin_unsupported");

        var plan = Assess(assets, choice);
        if (!plan.IsSuccess)
            return Result<InitialCandidateRelicAttributes>.Fail(plan.Error!);
        var evidence = (originEvidence ?? new(request.CandidateId, request.Origin, basis.Value!.RealIdentity.Source)) with
        {
            Relic = ProspectiveFacts(plan.Value!)
        };
        var attributes = CandidateAttributeGeneration.Build(request, genetics, seed, recipeId, (ulong)choice.Slot,
            naturals is null ? IdentitySelection.Ordinary : IdentitySelection.AuthorAssigned, evidence, naturals);
        if (!attributes.IsSuccess)
            return Result<InitialCandidateRelicAttributes>.Fail(attributes.Error!);
        return Result<InitialCandidateRelicAttributes>.Success(new(plan.Value!, attributes.Value!));
    }

    private static CandidateTechniqueFacts ProspectiveFacts(InitialCandidateRelicPlan plan) =>
        new($"G09: prospective relic {plan.Choice.RelicId} / {plan.Fingerprint}",
            ExistsNarratively: true, LegitimateAccess: true);

    // Evidence is for ordinary general talents only. Reassess the current asset, not a client claim
    // or the historical Supernatural class on the projected sheet.
    internal static bool MatchesHighLevelPlan(AssetState? assets, CandidateAttributes attributes, InitialCandidateRelicPlan plan)
    {
        var identity = attributes.Identity;
        if (!Valid(plan.Choice) || attributes.CandidateId != $"quick-{plan.Choice.Slot}"
            || identity.Level is < 5 or > 6 || identity.Class != CharacterClass.Supernatural || identity.Cap != 6
            || identity.Relic != ProspectiveFacts(plan) || !SupportsOrigin(identity.RealIdentity)
            || !CandidateIdentityRules.OrdinaryMartialWithoutPowers(WithoutProspectiveRelic(identity),
                allowHybrid: true, allowAdvancedHybrid: true, allowNarrativeUnawareness: true))
            return false;
        var current = Assess(assets, plan.Choice);
        return current.IsSuccess && current.Value == plan;
    }

    internal static ResolvedCandidateIdentity WithoutProspectiveRelic(ResolvedCandidateIdentity identity) =>
        identity with { Class = CharacterClass.Martial, Level = 4, Cap = 4, Relic = null };

    internal static Result<InitialCandidateRelicPlan> Assess(AssetState? assets, InitialCandidateRelic choice)
    {
        if (!Valid(choice)) return Result<InitialCandidateRelicPlan>.Fail("generation_relic_invalid_plan");
        var relics = (assets?.Relics ?? []).Where(r => r.Id == choice.RelicId).ToArray();
        if (relics.Length != 1 || relics[0].Integrity <= 0 || relics[0].Integrity > relics[0].MaximumIntegrity
            || (relics[0].Overlays ?? []).Length != 0 || (assets?.Bonds ?? []).Any(b => b.RelicId == choice.RelicId && b.End is null))
            return Result<InitialCandidateRelicPlan>.Fail("generation_relic_unavailable");
        var relic = relics[0];
        var souls = (assets?.Souls ?? []).Where(s => s.Id == relic.OriginalSoulId).ToArray();
        var ownership = (assets?.Ownership ?? []).Where(o => o.SoulId == relic.OriginalSoulId).ToArray();
        if (souls.Length != 1 || souls[0].CharacterId is not null || souls[0].FrederickException
            || (assets?.Relics ?? []).Count(r => r.OriginalSoulId == relic.OriginalSoulId) != 1 || ownership.Length != 1)
            return Result<InitialCandidateRelicPlan>.Fail("generation_relic_identity_unverified");
        var techniques = (assets?.Techniques ?? []).Where(t => t.Id == ownership[0].TechniqueId).ToArray();
        if (techniques.Length != 1 || (assets?.Ownership ?? []).Count(o => o.TechniqueId == ownership[0].TechniqueId) != 1)
            return Result<InitialCandidateRelicPlan>.Fail("generation_relic_identity_unverified");
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Relic = relic,
            Soul = souls[0],
            Ownership = ownership[0],
            Technique = techniques[0]
        })));
        return Result<InitialCandidateRelicPlan>.Success(new(choice, relic.Name, fingerprint, CharacterClass.Supernatural, 6));
    }

    // Ordinary general talents and the four budgets are invariant under this initial access.
    public static SheetState WithAccess(SheetState sheet) => sheet with
    {
        ManagedAccess = new(false, true),
        HistoricalClass = CharacterClass.Supernatural
    };

    // Only called in the same locked transaction that creates this private character.
    // Rechecks current assets and reuses the same exclusivity rule as the asset engine.
    public static Result<AssetState> Register(AssetState assets, Guid character, InitialCandidateRelicPlan plan, Guid command, decimal at)
    {
        var current = Assess(assets, plan.Choice);
        if (!current.IsSuccess) return Result<AssetState>.Fail(current.Error!);
        if (current.Value != plan || character == Guid.Empty || command == Guid.Empty)
            return Result<AssetState>.Fail("generation_relic_plan_changed");
        var id = $"g09-bond-{character:N}";
        var binding = RelicBindingRules.Prepare(assets, id, plan.Choice.RelicId, character, true, at,
            plan.Choice.PersonalizedForm, [], plan.Choice.Consent, plan.Choice.Source);
        if (!binding.IsSuccess) return Result<AssetState>.Fail(binding.Error!);
        return Result<AssetState>.Success(assets with
        {
            Bonds = [.. assets.Bonds ?? [], binding.Value!],
            History = [.. assets.History ?? [], new(command, AssetAction.BindRelic.ToString(), id, at, plan.Choice.Source)]
        });
    }
}
