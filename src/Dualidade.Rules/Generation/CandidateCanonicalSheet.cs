using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// First lossless canonical subset. No silent dropping of unrepresented items or powers.
public static class CandidateCanonicalSheet
{
    // Passing a narrative declaration or prospective Relic plan is reserved for the paired asset-registration transaction.
    public static Result<SheetState> Materialize(CandidateBuildPreview preview, CampaignState state, string candidateId,
        InitialNarrativeInnate? initialInnate = null, InitialCandidateRelicPlan? prospectiveRelic = null,
        InitialProfanePlan? prospectiveProfane = null, InitialAvatarPlan? prospectiveAvatar = null,
        Guid? avatarCommand = null, InitialFirstEchoPlan? prospectiveFirstEcho = null,
        InitialImmortalPlan? prospectiveImmortal = null, Guid? immortalCommand = null)
    {
        // Experimental previews cannot enter a confirmation transaction before operational promotion.
        if (preview.Foundation.Talents.ProspectiveEnergy)
            return Fail("generation_materialization_energy_prospective");
        var seal = CandidateReplaySeal.Capture(preview, state.Id, state.Revision, candidateId, state);
        if (!seal.IsSuccess)
            return Fail(seal.Error!);
        var identity = preview.Foundation.Attributes.Identity;
        var resources = preview.Resources;
        // The real acquisition command belongs to the future locked confirmation transaction,
        // never to the deterministic preview correlation. This adapter itself persists nothing.
        if ((prospectiveAvatar is null) != (avatarCommand is null)
            || prospectiveAvatar is not null && (initialInnate is not null || prospectiveRelic is not null || prospectiveProfane is not null))
            return Fail("generation_materialization_unsupported");
        var avatar = prospectiveAvatar is not null && avatarCommand is { } command && command != Guid.Empty
            && command != prospectiveAvatar.ProspectiveAcquisition?.CommandId && identity.Level is >= 1 and <= 6
            && InitialAvatarRules.MatchesPlan(state.Assets, preview.Foundation.Attributes, prospectiveAvatar)
            && (identity.Class == CharacterClass.Martial && preview.Capabilities.Narrative.Count == 0
                || identity.Class == CharacterClass.Supernatural && preview.Capabilities.Narrative.Count == 1
                && preview.Capabilities.Narrative[0].Kind == NarrativeCapabilityKind.Relic
                && preview.Capabilities.Narrative[0].Facts == identity.Relic && preview.Capabilities.Narrative[0].Profile is null);
        if (prospectiveAvatar is not null && !avatar)
            return Fail("generation_materialization_unsupported");
        // Historical Echo is a projection of an attested condition, not a combat event.
        // Pure innate access and the Relic link are still prospective until paired registration.
        if (prospectiveFirstEcho is not null && (initialInnate is not null || prospectiveRelic is not null
            || prospectiveProfane is not null || prospectiveAvatar is not null || avatarCommand is not null))
            return Fail("generation_materialization_unsupported");
        var echoPure = identity.RealIdentity.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess;
        var echo = prospectiveFirstEcho is not null
            && InitialFirstEchoRules.MatchesPlan(state.Assets, preview.Foundation.Attributes, prospectiveFirstEcho)
            && (identity.Class == CharacterClass.Martial && preview.Capabilities.Narrative.Count == 0
                || identity.Class == CharacterClass.Supernatural && preview.Capabilities.Narrative.Count == 1
                && preview.Capabilities.Narrative[0].Kind == (echoPure ? NarrativeCapabilityKind.Innate : NarrativeCapabilityKind.Relic)
                && preview.Capabilities.Narrative[0].Facts == (echoPure ? identity.Innate : identity.Relic)
                && preview.Capabilities.Narrative[0].Profile is null);
        if (prospectiveFirstEcho is not null && !echo)
            return Fail("generation_materialization_unsupported");
        if (echo && (resources.ControlCategory is not (2 or 3 or 4)
            || resources.Control is not >= .8m || resources.Energy?.Control is not >= .8m
            || resources.InitialState.RacialEffects is not null))
            return Fail("generation_materialization_first_echo_control_invalid");
        // Paired registration of the explicitly declared narrative Innate remains the
        // responsibility of the future locked transaction; this adapter writes nothing.
        if ((prospectiveImmortal is null) != (immortalCommand is null)
            || prospectiveImmortal is not null && (prospectiveRelic is not null || prospectiveProfane is not null
                || prospectiveAvatar is not null || avatarCommand is not null || prospectiveFirstEcho is not null))
            return Fail("generation_materialization_unsupported");
        var immortal = prospectiveImmortal is not null && immortalCommand is { } acquisitionCommand && acquisitionCommand != Guid.Empty
            && initialInnate is not null && InitialNarrativeInnateRules.Valid(initialInnate)
            && initialInnate.Slot == prospectiveImmortal.Choice.Slot
            && InitialImmortalRules.MatchesPlan(preview.Foundation.Attributes, prospectiveImmortal)
            && preview.Capabilities.Narrative.Count == 1
            && preview.Capabilities.Narrative[0].Kind == NarrativeCapabilityKind.Innate
            && preview.Capabilities.Narrative[0].Facts == identity.Innate && preview.Capabilities.Narrative[0].Profile is null;
        if (prospectiveImmortal is not null && !immortal)
            return Fail("generation_materialization_unsupported");
        var pure = prospectiveProfane is null && prospectiveRelic is null && initialInnate is not null && InitialNarrativeInnateRules.Valid(initialInnate)
            && CandidateIdentityRules.OrdinaryPureWithUndefinedInnate(identity)
            && preview.Capabilities.Narrative.Count == 1
            && preview.Capabilities.Narrative[0].Kind == NarrativeCapabilityKind.Innate
            && preview.Capabilities.Narrative[0].Facts == identity.Innate
            && preview.Capabilities.Narrative[0].Profile is null;
        var martial = prospectiveProfane is null && prospectiveRelic is null && initialInnate is null && CandidateIdentityRules.OrdinaryMartialWithoutPowers(identity, allowHybrid: true, allowAdvancedHybrid: true, allowNarrativeUnawareness: true)
            && preview.Capabilities.Narrative.Count == 0;
        var relic = prospectiveProfane is null && initialInnate is null && prospectiveRelic is not null
            && InitialCandidateRelicRules.MatchesHighLevelPlan(state.Assets, preview.Foundation.Masteries.Skills.Attributes, prospectiveRelic)
            && preview.Capabilities.Narrative.Count == 1
            && preview.Capabilities.Narrative[0].Kind == NarrativeCapabilityKind.Relic
            && preview.Capabilities.Narrative[0].Facts == identity.Relic
            && preview.Capabilities.Narrative[0].Profile is null;
        var profane = initialInnate is null && prospectiveRelic is null && prospectiveProfane is not null
            && InitialProfaneRules.MatchesPlan(state.Assets, preview.Foundation.Masteries.Skills.Attributes, prospectiveProfane)
            && preview.Capabilities.Narrative.Count == 2
            && preview.Capabilities.Narrative.Count(n => n.Kind == NarrativeCapabilityKind.Innate && n.Facts == identity.Innate && n.Profile is null) == 1
            && preview.Capabilities.Narrative.Count(n => n.Kind == NarrativeCapabilityKind.Relic && n.Facts == identity.Relic && n.Profile is null) == 1;
        if (!(pure || martial || relic || profane || avatar || echo || immortal)
            || preview.Equipment.Selected!.Items.Count != 0
            || preview.Capabilities.Capabilities.Any(c => c.Selected || c.Known || c.Learned)
            || preview.Capabilities.Knowledge is { } knowledge && (knowledge.Learned.Length != 0 || knowledge.Original is not null)
            || resources.Conditions.Count != 0 || resources.PassivePreference.Count != 0 || resources.Energy is null)
            return Fail("generation_materialization_unsupported");

        if (state.MasteryRankCosts is { } costs && !costs.SequenceEqual(new[] { 0, 1, 1, 1, 1, 1 }))
            return Fail("generation_materialization_mastery_policy_changed");
        var definitions = SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).ToArray();
        var foundation = preview.Foundation;
        foreach (var mastery in foundation.Masteries.Masteries)
        {
            var expected = foundation.Masteries.Definitions.SingleOrDefault(d => d.Id == mastery.Progress.GroupId);
            if (expected is null || definitions.Count(d => d == expected) != 1
                || definitions.Count(d => d.Id == expected.Id) != 1)
                return Fail("generation_materialization_mastery_changed");
        }
        var sheet = foundation.Project();
        if (avatar || echo || immortal)
        {
            var authority = CandidateTalentAuthority.Resolve(state, foundation.Masteries, ReviewedStarterTalents.Policies(state),
                prospectiveAvatar: prospectiveAvatar, prospectiveFirstEcho: prospectiveFirstEcho, prospectiveImmortal: prospectiveImmortal);
            if (!authority.IsSuccess)
                return Fail("generation_materialization_talent_changed");
            var available = CandidateTalentEligibility.Inspect(foundation.Masteries, new(), authority.Value!);
            if (!available.IsSuccess || available.Value!.Diagnostics.Count != 0
                || sheet.Talents.Any(t => !available.Value!.Talents.Any(a => a.Eligible && a.Pin.Id == t.DefinitionId && a.Pin.Version == t.Version)))
                return Fail("generation_materialization_talent_changed");
        }
        var talents = state.TalentCatalog ?? [];
        if (!SheetCatalog.ValidateTalents(talents).IsSuccess)
            return Fail("generation_materialization_talent_changed");
        foreach (var acquisition in sheet.Talents)
        {
            var matching = talents.Where(t => t.Id == acquisition.DefinitionId && t.Version == acquisition.Version).ToArray();
            if (matching.Length != 1)
                return Fail("generation_materialization_talent_changed");
            var node = matching[0];
            // Historical or exceptional acquisition will require a dedicated canonical adapter.
            if (foundation.Talents.Talents.Any(t => t.Acquisition == acquisition && t.Historical)
                || !SheetCatalog.IsPublishedTalent(node) || node.MinimumLevel > sheet.Level
                || node.Prerequisites.Any(id => !sheet.Talents.Any(t => t.DefinitionId == id))
                || acquisition != new TalentAcquisition(node.Id, node.Version, node.Cost,
                    node.Effects?.SingleOrDefault(e => e.Kind == TalentEffectKind.AttributeBudgetPotential)?.Value,
                    node.MaxUses, node.MaxUses, node.RestRecharge))
                return Fail("generation_materialization_talent_changed");
        }
        sheet = sheet with
        {
            Profile = sheet.Profile with { ApparentRace = identity.ApparentRace },
            Secrets = sheet.Secrets with { Threat = identity.NarrativeThreat ?? "" },
            CurrentHp = resources.CurrentHp,
            CurrentEnergy = resources.CurrentEnergy,
            Resources = resources.InitialState,
            VoxKnowledge = preview.Capabilities.Knowledge,
            ManagedAccess = immortal ? new(true, false) : echo ? new(echoPure, prospectiveFirstEcho!.RelicPlan is not null)
                : avatar ? new(false, identity.Class == CharacterClass.Supernatural)
                : profane ? new(true, true) : pure ? new(true, false) : relic ? new(false, true) : sheet.ManagedAccess,
            AvatarAcquisition = avatar ? new(avatarCommand!.Value, prospectiveAvatar!.Choice.Moment, prospectiveAvatar!.Choice.Source) : sheet.AvatarAcquisition,
            // New NPC: finite forms start unused. Permanent Assimilation has no finite ledger or fabricated history.
            AscensionUsage = identity.AscensionBudget.Kind == AscensionBudgetKind.Finite ? new(0) : null,
            AllocationPending = false,
            AllocationLocked = false
        };
        if (immortal)
        {
            var choice = prospectiveImmortal!.Choice;
            var recorded = ImmortalityRules.PrepareConventional(sheet,
                new(immortalCommand!.Value, choice.Moment, choice.Source, choice.AgeAtAcquisition, choice.MemoriesSacrificed), definitions);
            if (!recorded.IsSuccess)
                return Fail(recorded.Error!);
            sheet = recorded.Value!;
            if (EnergyRules.ControlLevel(sheet) != resources.ControlCategory
                || EnergyRules.ControlMultiplier(EnergyRules.ControlLevel(sheet)) != resources.Control
                || sheet.Secrets.Access?.FirstEcho == true || resources.InitialState.RacialEffects is not null)
                return Fail("generation_materialization_projection_changed");
        }
        var validation = SheetRules.Validate(sheet, definitions);
        if (!validation.IsSuccess)
            return Fail(validation.Error!);
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet));
        if (SheetRules.Spent(sheet) != new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents)
            || SheetRules.HpMaximum(sheet) != resources.HpMaximum
            || SheetRules.Class(sheet) != identity.Class || SheetRules.Cap(sheet) != identity.Cap)
            return Fail("generation_materialization_projection_changed");
        if (echo && (sheet.Secrets.Access?.FirstEcho != true
            || EnergyRules.ControlLevel(sheet) is not (2 or 3 or 4)
            || EnergyRules.ControlLevel(sheet) != resources.ControlCategory
            || EnergyRules.ControlMultiplier(EnergyRules.ControlLevel(sheet)) != resources.Control))
            return Fail("generation_materialization_first_echo_control_invalid");
        if (EnergyRules.Derive(state, sheet).Value != resources.Energy)
            return Fail("generation_materialization_projection_changed");
        return Result<SheetState>.Success(sheet);
    }

    private static Result<SheetState> Fail(string error) => Result<SheetState>.Fail(error);
}
