using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record CandidateCapabilityChoice(DefinitionPin Pin, EquipmentPreference Preference = EquipmentPreference.Neutral,
    double Weight = 1, bool Locked = false, bool Recite = false, bool RequireUsable = false);
public sealed record CandidateCapabilityRecipe(IReadOnlyList<CandidateCapabilityChoice> Choices, int? MaximumNewVox = null);

public sealed record VerifiedCapabilityOffer(DefinitionPin Pin, string Source, bool Known, bool? LegitimateAccess,
    bool AuthorizedToLearn = false, bool ExecutorImplemented = false, bool? RequirementsSatisfied = null,
    int? RemainingUses = null, IReadOnlyList<DefinitionPin>? RequiredEquipped = null, IReadOnlyList<EnergyPolicy>? Policies = null);

public enum NarrativeCapabilityKind { Innate, Relic }
public enum NarrativeOrientation { Offense, Defense, Control, Mobility, Support, Energy, Properties }
public sealed record VerifiedNarrativeProfile(NarrativeCapabilityKind Kind, string Source,
    IReadOnlyList<NarrativeOrientation> Orientations);

public sealed record VerifiedCapabilityContext(CampaignState Campaign, string CandidateId, string EligibilityContext,
    IReadOnlyList<CatalogGateEvidence> Evidence, IReadOnlyList<VerifiedCapabilityOffer> Offers,
    VoxKnowledge? Knowledge = null, IReadOnlyList<VerifiedNarrativeProfile>? Profiles = null);

public sealed record CandidateEnergyAssessment(CandidateCheck Status, decimal? Cost, string? Diagnostic);
public sealed record CandidateCapabilityAssessment(DefinitionPin Pin, ManifestationCategory? Category, int? Grade, bool Selected,
    bool ExistsNarratively, bool Known, bool Learned, bool? LegitimateAccess, int? MasteryRank, bool ExecutorImplemented,
    bool AutomaticGeneration, CandidateCheck Status, string? Diagnostic, CandidateEnergyAssessment Energy, string? Source,
    IReadOnlyDictionary<CatalogGate, CatalogGateState>? Gates = null)
{
    public bool Active => false;
    public bool Required { get; init; }
    public bool UsabilityRequired { get; init; }
    public bool DeliberatelyExcluded { get; init; }
}

public sealed record CandidateNarrativeCapability(NarrativeCapabilityKind Kind, CandidateTechniqueFacts Facts,
    VerifiedNarrativeProfile? Profile);

public sealed record CandidateCapabilityResult(VoxKnowledge? Knowledge, int LearningSlots,
    IReadOnlyList<CandidateCapabilityAssessment> Capabilities, IReadOnlyList<CandidateNarrativeCapability> Narrative,
    bool RequiredSatisfied, bool PermanentAssimilation);

public static class CandidateCapabilityGeneration
{
    public static Result<CandidateCapabilityResult> Build(CandidateFoundation foundation, CandidateEquipmentResult equipment,
        CandidateResourcePreview resources, CandidateCapabilityRecipe recipe, VerifiedCapabilityContext authority,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(foundation);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(seed);

        if (!ReferenceEquals(equipment.Source, foundation) || !ReferenceEquals(resources.Source, foundation))
            return Fail("candidate_component_mismatch");
        if (authority.Campaign is null || authority.Campaign.Id != foundation.Talents.SourceCampaignId
            || authority.Campaign.Revision != foundation.Talents.SourceCampaignRevision || authority.CandidateId != foundation.CandidateId
            || !AssetCatalogRules.Text(authority.EligibilityContext) || authority.Offers is null || authority.Evidence is null
            || authority.Evidence.Any(item => item is null) || authority.Knowledge is not null && (!VoxRules.ValidKnowledge(authority.Knowledge)
                || authority.Knowledge.Learned.Length > 28)
            || authority.Offers.Any(item => item?.Pin is null || !AssetCatalogRules.Text(item.Source)
                || item.RemainingUses < 0 || item.Policies?.Any(policy => policy is null || !EnergyRules.ValidatePolicy(policy).IsSuccess) == true
                || item.Policies?.Select(policy => policy.Id).Distinct(StringComparer.Ordinal).Count() != item.Policies?.Count)
            || authority.Offers.Select(item => item.Pin).Distinct().Count() != authority.Offers.Count)
            return Fail("invalid_candidate_capability_evidence");
        if (!CandidateEnergyAuthority.MatchesResources(foundation, resources, authority.Campaign))
            return Fail("candidate_energy_authority_changed");
        if (recipe.MaximumNewVox < 0 || recipe.Choices is null || recipe.Choices.Count > 1000 || recipe.Choices.Any(choice => choice?.Pin is null
            || !AssetCatalogRules.Text(choice.Pin.Id) || !AssetCatalogRules.Text(choice.Pin.Version)
            || !Enum.IsDefined(choice.Preference) || !double.IsFinite(choice.Weight) || choice.Weight < 0
            || choice.Locked && choice.Preference == EquipmentPreference.Excluded)
            || recipe.Choices.Select(choice => choice.Pin.Id).Distinct(StringComparer.Ordinal).Count() != recipe.Choices.Count)
            return Fail("invalid_candidate_capability_recipe");

        try
        {
            return Select(foundation, equipment, resources, recipe, authority, seed.CreateStream(recipeId, slot, "candidate-capabilities"));
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
        catch (ArgumentException error)
        {
            return Fail(error.Message);
        }
        catch (InvalidOperationException error)
        {
            return Fail(error.Message);
        }
    }

    private static Result<CandidateCapabilityResult> Select(CandidateFoundation foundation, CandidateEquipmentResult equipment,
        CandidateResourcePreview resources, CandidateCapabilityRecipe recipe, VerifiedCapabilityContext authority, GenerationRandom random)
    {
        var inventory = CatalogGateRules.Inspect(authority.Campaign, foundation.Talents.ProspectiveEnergy);
        if (!inventory.IsSuccess)
            return Fail(inventory.Error!);
        var entries = inventory.Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Manifestation)
            .ToDictionary(item => new DefinitionPin(item.Entry.Key.Id, item.Entry.Key.Version!), item => item.Entry);
        var definitions = authority.Campaign.Assets?.Catalog?.Manifestations ?? [];
        var scopes = (authority.Campaign.Assets?.Scopes ?? []).Where(scope => scope.End is null).ToArray();
        if (scopes.Length > 1)
            return Fail("candidate_capability_scope_ambiguous");
        var current = (scopes.Length == 0 ? definitions.GroupBy(item => item.Id, StringComparer.Ordinal).Select(group => group.Last())
            : definitions.Where(item => scopes[0].Pins.Contains(new DefinitionPin(item.Id, item.Version))))
            .ToDictionary(item => item.Id, StringComparer.Ordinal);
        var offers = authority.Offers.ToDictionary(offer => offer.Pin);
        var context = VerifiedTalentContext.Scope(authority.Campaign, authority.CandidateId, authority.EligibilityContext);
        var known = authority.Knowledge is { } recorded ? recorded with { Learned = recorded.Learned.ToArray() } : null;
        var sheet = foundation.Project() with
        {
            CurrentHp = resources.CurrentHp,
            CurrentEnergy = resources.CurrentEnergy,
            Resources = resources.InitialState
        };
        var slots = VoxRules.LearningSlots(sheet);
        if (!slots.IsSuccess)
            return Fail(slots.Error!);
        var profiles = Narrative(foundation.Attributes.Identity, authority.Profiles ?? []);
        if (!profiles.IsSuccess)
            return Fail(profiles.Error!);

        var checks = new List<CandidateCapabilityAssessment>();
        var requiredSatisfied = true;
        var newVox = 0;
        foreach (var choice in OrderChoices(recipe.Choices, random))
        {
            var candidate = Evaluate(choice, current.GetValueOrDefault(choice.Pin.Id), entries.GetValueOrDefault(choice.Pin),
                offers.GetValueOrDefault(choice.Pin), authority.Evidence, context, equipment.Selected, resources, sheet,
                known, newVox, recipe.MaximumNewVox);
            checks.Add(candidate.Assessment);
            if (candidate.Assessment.Selected && candidate.Knowledge is not null)
            {
                if (candidate.Knowledge.Learned.Length != known?.Learned.Length)
                    newVox++;
                known = candidate.Knowledge;
            }
            if ((choice.Locked || choice.Preference == EquipmentPreference.Required) && !candidate.Assessment.Selected)
                requiredSatisfied = false;
        }

        return Result<CandidateCapabilityResult>.Success(new(known, slots.Value, Array.AsReadOnly(checks.ToArray()),
            profiles.Value!, requiredSatisfied, resources.PermanentAssimilation));
    }

    private static IEnumerable<CandidateCapabilityChoice> OrderChoices(IReadOnlyList<CandidateCapabilityChoice> choices,
        GenerationRandom random)
    {
        foreach (var group in choices.GroupBy(choice => choice.Locked ? -1 : choice.Preference switch
        {
            EquipmentPreference.Required => -1,
            EquipmentPreference.Favored => 0,
            EquipmentPreference.Neutral => 1,
            EquipmentPreference.Disfavored => 2,
            _ => 3
        }).OrderBy(group => group.Key))
        {
            var pending = group.OrderBy(choice => choice.Pin.Id, StringComparer.Ordinal).ToList();
            while (pending.Count > 0)
            {
                var selectedId = group.Key is -1 or 3 || pending.All(choice => choice.Weight == 0) ? pending[0].Pin.Id
                    : new CategoricalDistribution(pending.Select(option => new WeightedCategory(option.Pin.Id, option.Weight))).Sample(random);
                var selected = pending.Single(choice => choice.Pin.Id == selectedId);
                pending.Remove(selected);
                yield return selected;
            }
        }
    }

    private static (CandidateCapabilityAssessment Assessment, VoxKnowledge? Knowledge) Evaluate(
        CandidateCapabilityChoice choice, ManifestationDefinition? definition, CatalogInventoryEntry? entry,
        VerifiedCapabilityOffer? offer, IReadOnlyList<CatalogGateEvidence> evidence, string context,
        CandidateLoadout? loadout, CandidateResourcePreview resources, SheetState sheet, VoxKnowledge? knowledge,
        int newVox, int? maximumNewVox)
    {
        var learned = knowledge?.Learned.Contains(choice.Pin) == true;
        var known = learned || offer?.Known == true;
        var rank = definition?.Access.MasteryId is { } mastery ? CombatMath.Mastery(sheet, mastery) : (int?)null;
        var generation = false;
        var executor = false;
        var energy = new CandidateEnergyAssessment(CandidateCheck.MissingEvidence, null, "candidate_capability_cost_unknown");
        IReadOnlyDictionary<CatalogGate, CatalogGateState>? gates = null;
        (CandidateCapabilityAssessment, VoxKnowledge?) Report(CandidateCheck status, string? diagnostic,
            bool selected = false, VoxKnowledge? next = null) =>
            (new(choice.Pin, definition?.Category, definition?.VoxGrade, selected, definition is not null || known, known, learned,
                offer?.LegitimateAccess, rank, executor, generation, status, diagnostic, energy, offer?.Source, gates)
            {
                Required = choice.Locked || choice.Preference == EquipmentPreference.Required,
                UsabilityRequired = choice.RequireUsable,
                DeliberatelyExcluded = choice.Preference == EquipmentPreference.Excluded
                    || choice.Weight == 0 && !choice.Locked && choice.Preference != EquipmentPreference.Required
            }, next);
        if (choice.Preference == EquipmentPreference.Excluded || choice.Weight == 0
            && !(choice.Locked || choice.Preference == EquipmentPreference.Required))
            return Report(CandidateCheck.ImpossibleInContext, "candidate_capability_excluded");
        if (definition is null || definition.Version != choice.Pin.Version || entry is null || !definition.Verified)
            return Report(CandidateCheck.MissingEvidence, "candidate_capability_revision_unavailable");
        if (definition.Category == ManifestationCategory.VoxZero || definition.VoxGrade == 0)
            return Report(CandidateCheck.ImpossibleInContext, "candidate_vox_zero_excluded");
        if (offer is null)
            return Report(CandidateCheck.MissingEvidence, "candidate_capability_offer_unverified");

        var assessment = CatalogGateRules.Assess(entry, evidence, context);
        gates = assessment.Gates;
        generation = assessment.HasGenerationEvidence;
        var vox = definition.Category == ManifestationCategory.Vox;
        executor = offer.ExecutorImplemented && (vox
            ? VoxInstantRules.Supported(definition) || VoxInstantRules.SupportedReaction(definition)
            : SupportsKnownRoute(definition));
        sheet = sheet with { Resources = sheet.Resources! with { Policies = offer.Policies?.ToArray() } };
        if (!generation)
            return Report(gates.Values.Contains(CatalogGateState.Blocked) || entry.ManualOnly ? CandidateCheck.ImpossibleInContext
                : CandidateCheck.MissingEvidence, "candidate_capability_generation_gates");
        if (offer.LegitimateAccess != true || !definition.Access.Eligible || definition.Access.RequiresRelease
            || offer.RequirementsSatisfied == false)
            return Report(offer.LegitimateAccess is null ? CandidateCheck.MissingEvidence : CandidateCheck.Incompatible,
                "candidate_capability_access_unavailable");
        if (definition.Access.Requirements.Length > 0 && offer.RequirementsSatisfied is null)
            return Report(CandidateCheck.MissingEvidence, "candidate_capability_requirements_unknown");
        if (offer.RequiredEquipped?.Any(pin => loadout?.Items.Any(item => item.Pin == pin
            && item.Placement != EquipmentPlacement.Carried && item.Integrity > 0) != true) == true)
            return Report(loadout is null ? CandidateCheck.MissingEvidence : CandidateCheck.ImpossibleInContext,
                "candidate_capability_equipment_unavailable");

        if (vox)
        {
            if (!VoxLearningRules.Published(definition))
                return Report(CandidateCheck.MissingEvidence, "vox_definition_unavailable");
            var racial = RacialAccessRules.Inspect(sheet).Vox;
            if (racial != RacialEligibility.Eligible)
                return Report(racial == RacialEligibility.Unknown ? CandidateCheck.MissingEvidence : CandidateCheck.Incompatible,
                    "vox_racial_access_unavailable");
            if (knowledge is null)
                return Report(CandidateCheck.MissingEvidence, "vox_knowledge_unconfirmed");
            if (!learned)
            {
                if (!offer.AuthorizedToLearn)
                    return Report(CandidateCheck.MissingEvidence, "candidate_vox_learning_unverified");
                if (newVox >= maximumNewVox)
                    return Report(CandidateCheck.ImpossibleInContext, "candidate_vox_recipe_limit");
                var next = VoxRules.PrepareLearning(sheet, knowledge, definition);
                if (!next.IsSuccess)
                    return Report(next.Error == "vox_slots_full" ? CandidateCheck.ImpossibleInContext : CandidateCheck.Incompatible, next.Error);
                knowledge = next.Value!;
            }

            energy = QuoteVox(sheet, definition, resources);
            var cast = VoxRules.PrepareCast(sheet, knowledge, definition, choice.Recite);
            if (!cast.IsSuccess || choice.Recite && resources.Conditions.Any(condition => condition.Restrictions.HasFlag(ActionRestriction.Speech)))
                return Retain(CandidateCheck.ImpossibleInContext, cast.Error ?? "candidate_vox_speech_blocked");
            if (definition.MaximumUses is not null && offer.RemainingUses is null)
                return Retain(CandidateCheck.MissingEvidence, "candidate_capability_uses_unknown");
            if (definition.MaximumUses is { } voxMaximum && offer.RemainingUses is { } voxRemaining
                && (voxRemaining == 0 || voxRemaining > voxMaximum))
                return Retain(CandidateCheck.ImpossibleInContext, "candidate_capability_uses_unavailable");
            if (energy.Status != CandidateCheck.Compatible)
                return Retain(energy.Status, energy.Diagnostic);
            if (!executor)
                return Retain(CandidateCheck.MissingEvidence, "candidate_vox_executor_unavailable");
            return Retain(CandidateCheck.Situational, "candidate_vox_requires_cast_context");
        }

        if (definition.Access.RequiresKnowledge && !offer.Known)
            return Report(CandidateCheck.MissingEvidence, "candidate_capability_knowledge_unverified");
        if (definition.Access.MasteryId is not null && rank is < 0 or > 5)
            return Report(CandidateCheck.Incompatible, "candidate_capability_mastery_invalid");

        var racialAccess = RacialAccessRules.Inspect(sheet);
        if (definition.Targeting.Racial is { } spec)
        {
            if (spec.RequiredRegions is { Length: > 0 } && offer.RequirementsSatisfied is null)
                return Retain(CandidateCheck.MissingEvidence, "candidate_racial_anatomy_unverified");
            if (definition.EnergyPolicyIds?.Any(id => offer.Policies?.Any(policy => policy.Id == id) != true) == true)
                return Retain(CandidateCheck.MissingEvidence, "candidate_racial_energy_policy_unavailable");
            if (!RacialCapabilityRules.HasAccess(sheet, definition))
                return Retain(racialAccess.Form == RacialForm.Unknown ? CandidateCheck.MissingEvidence : CandidateCheck.ImpossibleInContext,
                    "candidate_racial_form_unavailable");
            if (executor && spec.Kind is RacialCapabilityKind.Instinct or RacialCapabilityKind.Flight)
            {
                energy = new(CandidateCheck.Compatible, 0, null);
                return Retain(CandidateCheck.Compatible, null);
            }
        }

        if ((definition.Targeting.Hartowanie || definition.Targeting.Trwanie)
            && racialAccess.DivineEnergy != RacialEligibility.Eligible)
            return Retain(racialAccess.DivineEnergy == RacialEligibility.Unknown ? CandidateCheck.MissingEvidence
                : CandidateCheck.ImpossibleInContext, "candidate_divine_form_unavailable");
        if ((definition.Targeting.StrahlVariant is not null || definition.Targeting.StrahlSalvo is not null
            || offer.Policies?.Any(policy => policy.Category == EnergyCategory.Strahl) == true)
            && racialAccess.DemonicEnergy != RacialEligibility.Eligible)
            return Retain(racialAccess.DemonicEnergy == RacialEligibility.Unknown ? CandidateCheck.MissingEvidence
                : CandidateCheck.ImpossibleInContext, "candidate_demonic_form_unavailable");
        if (definition.MaximumUses is not null && offer.RemainingUses is null)
            return Retain(CandidateCheck.MissingEvidence, "candidate_capability_uses_unknown");
        if (definition.MaximumUses is { } maximum && offer.RemainingUses is { } remaining && (remaining == 0 || remaining > maximum))
            return Retain(CandidateCheck.ImpossibleInContext, "candidate_capability_uses_unavailable");

        if (executor && definition.EnergyPolicyIds is { Length: > 0 } ids && resources.Energy is not null)
        {
            var policies = ids.Select(id => offer.Policies?.SingleOrDefault(policy => policy.Id == id)).ToArray();
            if (policies.All(policy => policy is not null && !policy.Maintenance && policy.Origin == EnergyOrigin.Own
                && EnergyRules.Manifestation(policy) == definition.Id))
            {
                var costs = policies.Select(policy => EnergyRules.KnownCost(sheet, policy!)).ToArray();
                if (costs.All(cost => cost.HasValue))
                    energy = new(CandidateCheck.Situational, costs.Sum(), "candidate_specific_executor_payment_pending");
            }
        }

        return Retain(executor ? CandidateCheck.Situational : CandidateCheck.MissingEvidence,
            executor ? "candidate_capability_requires_specific_executor_context" : "candidate_capability_executor_unavailable");

        (CandidateCapabilityAssessment, VoxKnowledge?) Retain(CandidateCheck status, string? diagnostic)
        {
            var selected = !choice.RequireUsable || status == CandidateCheck.Compatible;
            if (vox && selected)
            {
                learned = knowledge?.Learned.Contains(choice.Pin) == true;
                known |= learned;
            }
            return Report(status, diagnostic, selected, selected && vox ? knowledge : null);
        }
    }

    private static CandidateEnergyAssessment QuoteVox(SheetState sheet, ManifestationDefinition definition, CandidateResourcePreview resources)
    {
        var policy = VoxInstantRules.ResolvePaymentPolicy(sheet, definition);
        if (!policy.IsSuccess)
            return new(CandidateCheck.MissingEvidence, null, policy.Error);
        if (resources.Energy is not { } energy || resources.CurrentEnergy is not { } current
            || EnergyRules.KnownCost(sheet, policy.Value!) is not { } cost)
            return new(CandidateCheck.MissingEvidence, null, "candidate_capability_cost_unknown");
        if (cost > current)
            return new(CandidateCheck.ImpossibleInContext, cost, "insufficient_energy");
        if (cost > energy.Limit)
            return new(CandidateCheck.ImpossibleInContext, cost, "energy_limit_exceeded");
        return new(CandidateCheck.Compatible, cost, null);
    }

    private static bool SupportsKnownRoute(ManifestationDefinition definition) =>
        definition.Targeting.Racial is not null && RacialCapabilityRules.ValidDefinition(definition)
        || definition.Targeting.Hartowanie && HartowanieLifecycleRules.ValidDefinition(definition)
        || definition.Targeting.Trwanie && TrwanieCombatRules.ValidDefinition(definition)
        || definition.Targeting.StrahlSalvo is not null && StrahlSalvoCombatRules.ValidDefinition(definition)
        || definition.Targeting.StrahlVariant is not null && StrahlVariantCombatRules.ValidDefinition(definition);

    private static Result<IReadOnlyList<CandidateNarrativeCapability>> Narrative(ResolvedCandidateIdentity identity,
        IReadOnlyList<VerifiedNarrativeProfile> profiles)
    {
        if (profiles.Any(profile => profile is null || !Enum.IsDefined(profile.Kind) || !AssetCatalogRules.Text(profile.Source)
                || profile.Orientations is null || profile.Orientations.Any(value => !Enum.IsDefined(value))
                || (profile.Kind == NarrativeCapabilityKind.Innate ? identity.Innate : identity.Relic)?.ExistsNarratively != true)
            || profiles.Select(profile => profile.Kind).Distinct().Count() != profiles.Count)
            return Result<IReadOnlyList<CandidateNarrativeCapability>>.Fail("candidate_narrative_profile_unverified");

        var result = new List<CandidateNarrativeCapability>();
        Add(NarrativeCapabilityKind.Innate, identity.Innate);
        Add(NarrativeCapabilityKind.Relic, identity.Relic);
        return Result<IReadOnlyList<CandidateNarrativeCapability>>.Success(result.AsReadOnly());

        void Add(NarrativeCapabilityKind kind, CandidateTechniqueFacts? facts)
        {
            if (facts is not { ExistsNarratively: true })
                return;
            var profile = profiles.SingleOrDefault(item => item.Kind == kind);
            if (profile is not null)
                profile = profile with { Orientations = Array.AsReadOnly(profile.Orientations.Distinct().Order().ToArray()) };
            result.Add(new(kind, facts, profile));
        }
    }

    private static Result<CandidateCapabilityResult> Fail(string error) => Result<CandidateCapabilityResult>.Fail(error);
}
