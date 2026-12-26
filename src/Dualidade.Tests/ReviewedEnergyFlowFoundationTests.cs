using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ReviewedEnergyFlowFoundationTests
{
    private static readonly Guid Character = Guid.NewGuid();

    private static SheetState Sheet(decimal balance = 4000, decimal stock = 100000)
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: stock), CurrentEnergy = balance, CurrentHp = 23 };
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = 10, NaturalBudgetCost = 0 }).ToArray() };
        return sheet with { Resources = new(ControlLevel: 4, Health: HealthRules.Initialize(sheet), Passive: [], Policies: [], Counters: []) };
    }

    private static CampaignState Prospective(SheetState sheet, string acquired = "EN06,EN07,EN08,EN09", string? revoked = null, bool legacy = false, string? altered = null)
    {
        var definitions = ReviewedEnergyFlow.Definitions();
        var ids = acquired.Split(',', StringSplitOptions.RemoveEmptyEntries);
        sheet = sheet with { Talents = definitions.Where(d => ids.Contains(d.Id)).Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray() };
        // Synthetic authority for isolated executor regressions. Public import/authorization/acquisition
        // are exercised separately by the PostgreSQL manual-promotion tests.
        return new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [new(Character, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new()) with
        {
            TalentCatalog = definitions.Select(d => d.Id == altered ? d with { Description = "altered" } : d).ToArray(),
            TalentRevisionHistory = [],
            TalentExecutorAuthorizations = legacy ? null : definitions.Where(d => d.Id != revoked)
                .Select(d => new TalentExecutorAuthorization(new(d.Id, d.Version), TalentExecutorRules.Fingerprint(d), Character, "Prospective fixture")).ToArray()
        };
    }

    private static SheetState CharacterSheet(CampaignState state) => state.Characters.Single().Sheet!;
    private static EnergyPolicy Policy(decimal cost, string id = "fixture") => new(id, "Fixture", "test-1", EnergyCategory.Conventional, cost, true, Source: "fixture");

    [Fact]
    public void ExactRevisionsAreManuallyImportableAndAuthorizableButNotInGenerationPolicies()
    {
        var definitions = ReviewedEnergyFlow.Definitions();
        Assert.Equal(new[] { "EN06", "EN07", "EN08", "EN09" }, definitions.Select(d => d.Id));
        Assert.Equal(new[] { "EN06" }, definitions[1].Prerequisites);
        Assert.Equal(new[] { "EN06" }, definitions[2].Prerequisites);
        Assert.Equal(new[] { "EN07" }, definitions[3].Prerequisites);
        Assert.All(definitions, d => Assert.True(ReviewedEnergyFlow.IsExact(d)));
        var state = Prospective(Sheet());
        Assert.True(SheetCatalog.ValidateTalents(definitions).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([definitions[1]]).IsSuccess);
        foreach (var definition in definitions)
        {
            Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
            Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Effects = [] }).IsSuccess);
            var altered = definition with { Description = "changed" };
            Assert.False(SheetCatalog.ValidateStandaloneTalent(altered).IsSuccess);
            Assert.False(ReviewedEnergyFlow.IsExact(altered));
            var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Character, "Fixture", true);
            Assert.True(authorized.IsSuccess, authorized.Error);
            var approval = Assert.Single(authorized.Value!.TalentExecutorAuthorizations!, a => a.Definition.Id == definition.Id);
            Assert.Equal(TalentExecutorRules.Fingerprint(definition), approval.Fingerprint);
        }
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => definitions.Any(d => d.Id == p.Definition.Id));
        Assert.DoesNotContain(Dualidade.Rules.Generation.ReviewedMobilityGenerationPilot.Policies(state), p => definitions.Any(d => d.Id == p.Definition.Id));
    }

    [Theory]
    [InlineData("", 0, 1000)]
    [InlineData("EN06", 10, 1100)]
    [InlineData("EN06,EN07", 20, 1200)]
    [InlineData("EN06,EN07,EN09", 35, 1350)]
    [InlineData("EN06,EN07,EN08,EN09", 35, 1350)]
    [InlineData("EN07,EN08,EN09", 0, 1000)]
    [InlineData("EN06,EN09", 10, 1100)]
    public void IncrementsShareOriginalAndDoNotChangeOtherResources(string acquired, int percent, int limit)
    {
        var state = Prospective(Sheet(), acquired);
        var sheet = CharacterSheet(state);
        var original = EnergyRules.Derive(sheet).Value!;
        var before = JsonSerializer.Serialize(state);
        Assert.Equal(1000, original.Limit);
        Assert.Equal(percent / 100m, ReviewedEnergyFlow.Fraction(state, sheet));
        var derived = ReviewedEnergyFlow.Derive(state, sheet).Value!;
        Assert.Equal(original with { Limit = limit }, derived);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData("EN06", 0, 0)]
    [InlineData("EN07", 10, 3)]
    [InlineData("EN08", 35, 0)]
    [InlineData("EN09", 20, 3)]
    public void RevokedNodeAndDescendantsLoseOnlyTheirContribution(string revoked, int percent, int resistance)
    {
        var state = Prospective(Sheet(), revoked: revoked);
        var sheet = CharacterSheet(state);
        Assert.Equal(percent / 100m, ReviewedEnergyFlow.Fraction(state, sheet));
        Assert.Equal(resistance, ReviewedEnergyFlow.ResistanceBonus(state, sheet, ReviewedCheckContext.EnergyInterferenceResistance));
        Assert.Equal(0, ReviewedEnergyFlow.ResistanceBonus(state, sheet, ReviewedCheckContext.EnergyAnalysis));
    }

    [Fact]
    public void LegacyAlterationAndDuplicateAcquisitionCannotEnableFlow()
    {
        var legacy = Prospective(Sheet(), legacy: true);
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(legacy, CharacterSheet(legacy)));
        var altered = Prospective(Sheet(), altered: "EN06");
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(altered, CharacterSheet(altered)));
        var state = Prospective(Sheet());
        var sheet = CharacterSheet(state);
        var root = sheet.Talents.Single(t => t.DefinitionId == "EN06");
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(state, sheet with { Talents = [.. sheet.Talents, root] }));
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(state, sheet with { Talents = sheet.Talents.Select(t => t == root ? t with { Cost = 2 } : t).ToArray() }));
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(state, sheet with { Talents = sheet.Talents.Select(t => t == root ? t with { Version = "other" } : t).ToArray() }));
        var wrong = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Select(a => a.Definition.Id == "EN06" ? a with { Fingerprint = "other" } : a).ToArray() };
        Assert.Equal(0, ReviewedEnergyFlow.Fraction(wrong, sheet));
    }

    [Fact]
    public void ResistanceBonusRequiresExistingExplicitContextAndNeverChangesSkills()
    {
        var state = Prospective(Sheet());
        var sheet = CharacterSheet(state);
        Assert.Equal(3, ReviewedEnergyFlow.ResistanceBonus(state, sheet, ReviewedCheckContext.EnergyInterferenceResistance));
        Assert.All(Enum.GetValues<ReviewedCheckContext>().Where(c => c != ReviewedCheckContext.EnergyInterferenceResistance),
            c => Assert.Equal(0, ReviewedEnergyFlow.ResistanceBonus(state, sheet, c)));
        Assert.Equal(CombatMath.Skill(sheet, "manipulation"), CombatMath.Skill(sheet, "manipulation", state));
        var row = Assert.Single(ReviewedStarterTalents.ContextualBonuses(state, sheet)!);
        Assert.Equal("EN08", row.TalentId);
        Assert.Equal(3, row.Bonus);
        Assert.Null(row.SkillId);
        Assert.Null(row.SkillTotal);
        var missing = Prospective(Sheet(), acquired: "EN08");
        Assert.Equal(0, ReviewedEnergyFlow.ResistanceBonus(missing, CharacterSheet(missing), ReviewedCheckContext.EnergyInterferenceResistance));
    }

    [Theory]
    [InlineData(null, false, null, "EN06,EN08", 3)]
    [InlineData("EN06", false, null, "EN06,EN08", 0)]
    [InlineData("EN08", false, null, "EN06,EN08", 0)]
    [InlineData("EN07", false, null, "EN06,EN07,EN08", 3)]
    [InlineData(null, true, null, "EN06,EN08", 0)]
    [InlineData(null, false, "EN08", "EN06,EN08", 0)]
    [InlineData(null, false, "EN06", "EN06,EN08", 0)]
    [InlineData(null, false, null, "EN08", 0)]
    public void ContextualResistanceUsesCurrentTransitiveAuthority(string? revoked, bool legacy, string? altered, string acquired, int expected)
    {
        var state = Prospective(Sheet(), acquired, revoked, legacy, altered);
        var sheet = CharacterSheet(state);
        var before = JsonSerializer.Serialize(state);
        var context = ReviewedCheckContext.EnergyInterferenceResistance;
        Assert.Equal(expected, ReviewedStarterTalents.ContextBonus(state, sheet, context, null));
        Assert.Equal(expected, ReviewedStarterTalents.ContextBonus(state, sheet, context, "manipulation"));
        Assert.Equal(CombatMath.Skill(sheet, "manipulation", state) + expected,
            CombatMath.Skill(sheet, "manipulation", state, context));
        Assert.All(Enum.GetValues<ReviewedCheckContext>().Where(c => c != context),
            c => Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, sheet, c, null)));
        Assert.Null(ReviewedStarterTalents.SkillBonuses(state, sheet));
        Assert.Null(SheetRules.Project(sheet, false).ContextualTalentBonuses);
        foreach (var gm in new[] { true, false })
        {
            var view = SheetRules.Project(sheet, gm, campaign: state);
            if (expected == 0)
                Assert.Null(view.ContextualTalentBonuses);
            else
            {
                var row = Assert.Single(view.ContextualTalentBonuses!);
                Assert.Equal("EN08", row.TalentId);
                Assert.Equal(context, row.Context);
                Assert.Equal(expected, row.Bonus);
                Assert.Null(row.SkillId);
                Assert.Null(row.SkillTotal);
            }
        }
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ContextualResistanceRejectsDuplicatePinsWrongCostAndForgedAuthority()
    {
        var state = Prospective(Sheet(), acquired: "EN06,EN08");
        var sheet = CharacterSheet(state);
        var context = ReviewedCheckContext.EnergyInterferenceResistance;
        foreach (var talent in sheet.Talents)
        {
            var duplicate = sheet with { Talents = [.. sheet.Talents, talent] };
            var wrongCost = sheet with { Talents = sheet.Talents.Select(t => t == talent ? t with { Cost = 2 } : t).ToArray() };
            var wrongVersion = sheet with { Talents = sheet.Talents.Select(t => t == talent ? t with { Version = "other" } : t).ToArray() };
            foreach (var invalid in new[] { duplicate, wrongCost, wrongVersion })
            {
                Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, invalid, context, null));
                Assert.Null(ReviewedStarterTalents.ContextualBonuses(state, invalid));
            }
            var forged = state with
            {
                TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Select(a => a.Definition.Id == talent.DefinitionId
                    ? a with { Fingerprint = "other" } : a).ToArray()
            };
            Assert.Equal(0, ReviewedStarterTalents.ContextBonus(forged, sheet, context, null));
            Assert.Null(ReviewedStarterTalents.ContextualBonuses(forged, sheet));
        }
    }

    [Fact]
    public void ContextualResistanceProjectionDoesNotExposeUncontrolledSheet()
    {
        var gm = Guid.NewGuid(); var controller = Guid.NewGuid(); var observer = Guid.NewGuid();
        var state = Prospective(Sheet(), acquired: "EN06,EN08") with
        {
            Members = [new(gm, CampaignRole.GameMaster), new(controller, CampaignRole.Player), new(observer, CampaignRole.Player)],
            Access = [new(Character, controller, true)],
            Grants = [new(Character, observer)]
        };
        var master = Dualidade.Application.AccessPolicy.Project(state, gm)!;
        var player = Dualidade.Application.AccessPolicy.Project(state, controller)!;
        var spectator = Dualidade.Application.AccessPolicy.Project(state, observer)!;
        Assert.Equal(3, Assert.Single(Assert.Single(master.Characters).Sheet!.ContextualTalentBonuses!).Bonus);
        Assert.Equal(3, Assert.Single(Assert.Single(player.Characters).Sheet!.ContextualTalentBonuses!).Bonus);
        Assert.Null(Assert.Single(player.Characters).Sheet!.Private);
        Assert.Null(Assert.Single(spectator.Characters).Sheet);
        var revoked = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Id != "EN06").ToArray() };
        Assert.Null(Assert.Single(Dualidade.Application.AccessPolicy.Project(revoked, controller)!.Characters).Sheet!.ContextualTalentBonuses);
    }

    [Fact]
    public void PaymentUsesSameFlowForIndividualAndSimultaneousLimitsWithoutDiscount()
    {
        var state = Prospective(Sheet());
        var sheet = CharacterSheet(state);
        var original = JsonSerializer.Serialize(state);
        var derived = ReviewedEnergyFlow.Derive(state, sheet).Value!;
        Assert.Equal(1350, derived.Limit);
        var cost = Policy(1250);
        Assert.Equal(1250, EnergyRules.Cost(cost, derived, 0));
        Assert.Equal("energy_limit_exceeded", EnergyRules.Pay(sheet, [cost], false, 0).Error);
        var result = ReviewedEnergyFlow.Pay(state, sheet, [cost], false, 0);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(1250, result.Value!.OwnCost);
        Assert.Equal(2750, result.Value.Sheet.CurrentEnergy);
        Assert.Equal(sheet.CurrentHp, result.Value.Sheet.CurrentHp);
        Assert.Equal(sheet.Secrets, result.Value.Sheet.Secrets);
        Assert.Equal("energy_limit_exceeded", ReviewedEnergyFlow.Pay(state, sheet, [Policy(1351)], false, 0).Error);
        var pair = new[] { Policy(675, "a"), Policy(675, "b") };
        Assert.Equal(1350, ReviewedEnergyFlow.Pay(state, sheet, pair, true, 0).Value!.OwnCost);
        Assert.Equal("energy_limit_exceeded", ReviewedEnergyFlow.Pay(state, sheet, [Policy(675, "a"), Policy(676, "b")], true, 0).Error);
        Assert.Equal(1351, ReviewedEnergyFlow.Pay(state, sheet, [Policy(675, "a"), Policy(676, "b")], false, 0).Value!.OwnCost);
        Assert.Equal(original, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ReserveBalanceAndAmbientAuthorizationStayIndependent()
    {
        var state = Prospective(Sheet(balance: 200));
        var sheet = CharacterSheet(state);
        Assert.Equal("insufficient_energy", ReviewedEnergyFlow.Pay(state, sheet, [Policy(300)], false, 0).Error);
        var ambient = Policy(5000) with { Origin = EnergyOrigin.Ambient, AmbientApproved = true };
        var payment = ReviewedEnergyFlow.Pay(state, sheet, [ambient], true, 0);
        Assert.True(payment.IsSuccess, payment.Error);
        Assert.Equal(5000, payment.Value!.AmbientCost);
        Assert.Equal(200, payment.Value.Sheet.CurrentEnergy);
        Assert.Equal("ambient_payment_requires_approval", ReviewedEnergyFlow.Pay(state, sheet, [ambient with { AmbientApproved = false }], true, 0).Error);
    }

    [Fact]
    public void DoskonaloscAmplifiesCombinedOriginalAndDoesNotChangeCostOrControlSemantics()
    {
        var original = Sheet() with { RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture") };
        original = original with { Resources = original.Resources! with { ControlLevel = 2, Arsenal = new([new("active", new("dosk", "fixture"), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]) } };
        var state = Prospective(original);
        var sheet = CharacterSheet(state);
        Assert.True(RacialCapabilityRules.Doskonalosc(sheet));
        var baseline = EnergyRules.Derive(sheet).Value!;
        Assert.Equal(1500, baseline.Limit);
        Assert.Equal(.95m, baseline.Control);
        Assert.Equal(1.25m, baseline.CapabilityCostMultiplier);
        var derived = ReviewedEnergyFlow.Derive(state, sheet).Value!;
        Assert.Equal(baseline with { Limit = 2025 }, derived);
        Assert.Equal(EnergyRules.Cost(Policy(1000), baseline, 0), EnergyRules.Cost(Policy(1000), derived, 0));
        var ended = sheet with { Resources = sheet.Resources! with { Arsenal = null } };
        Assert.Equal(1350, ReviewedEnergyFlow.Derive(state, ended).Value!.Limit);
        Assert.Equal(.8m, ReviewedEnergyFlow.Derive(state, ended).Value!.Control);
        Assert.Equal(sheet.CurrentEnergy, ended.CurrentEnergy);
        var zero = sheet with { Resources = sheet.Resources! with { ControlLevel = 0 } };
        Assert.Equal(0, ReviewedEnergyFlow.Derive(state, zero).Value!.Control);
        Assert.Equal("control_resolution_required", ReviewedEnergyFlow.Pay(state, zero, [Policy(1)], false, 0).Error);
    }

    [Fact]
    public void OverloadAndControlStillDetermineCostWithoutDiscount()
    {
        var original = Sheet();
        original = original with { Resources = original.Resources! with { ControlLevel = 1, ManifestationOverloads = [new("fixture", 1)] } };
        var state = Prospective(original);
        var sheet = CharacterSheet(state);
        var policy = Policy(500);
        Assert.Equal(1250, EnergyRules.Cost(policy, ReviewedEnergyFlow.Derive(state, sheet).Value!, 1));
        Assert.Equal("energy_limit_exceeded", EnergyRules.Pay(sheet, [policy], false, 0).Error);
        var paid = ReviewedEnergyFlow.Pay(state, sheet, [policy], false, 0);
        Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal(1250, paid.Value!.OwnCost);
        Assert.Equal(2, EnergyRules.OverloadFor(paid.Value.Sheet.Resources!, policy));
        Assert.Equal(.5m, EnergyRules.Derive(paid.Value.Sheet).Value!.Control);
        Assert.Equal(100000, paid.Value.Sheet.Secrets.EnergyStock);
    }

    [Fact]
    public void FractionalBaseFloorsOnceAfterCombinedAmplification()
    {
        var state = Prospective(Sheet(balance: 100, stock: 10100));
        var sheet = CharacterSheet(state);
        Assert.Equal(101, EnergyRules.Derive(sheet).Value!.Limit);
        Assert.Equal(136, ReviewedEnergyFlow.Derive(state, sheet).Value!.Limit);
        var divine = sheet with
        {
            RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"),
            Resources = sheet.Resources! with { Arsenal = new([new("active", new("dosk", "fixture"), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]) }
        };
        Assert.Equal(151, EnergyRules.Derive(divine).Value!.Limit);
        Assert.Equal(204, ReviewedEnergyFlow.Derive(state, divine).Value!.Limit);
    }

    [Theory]
    [InlineData(null, 1350, true)]
    [InlineData("EN06", 1000, false)]
    [InlineData("EN07", 1100, false)]
    [InlineData("EN09", 1200, false)]
    public void CampaignResourceProjectionAndManualPaymentAgree(string? revoked, int limit, bool affordable)
    {
        var policy = Policy(1250);
        var sheet = Sheet();
        sheet = sheet with { Resources = sheet.Resources! with { Policies = [policy] } };
        var state = Prospective(sheet, revoked: revoked);
        sheet = CharacterSheet(state);
        var original = JsonSerializer.Serialize(state);
        var gm = SheetRules.Project(sheet, true, campaign: state).Resources!;
        var controller = SheetRules.Project(sheet, false, campaign: state).Resources!;
        Assert.Equal(limit, gm.Limit);
        Assert.Equal(gm.Limit, controller.Limit);
        Assert.Equal(1000, EnergyRules.Project(sheet, true).Limit);
        Assert.Equal(1250, Assert.Single(controller.Policies).EffectiveCost);
        Assert.Null(controller.Private);
        var paid = ResourceEngine.Apply(state, Guid.NewGuid(), Character, new(ResourceAction.Pay, PolicyIds: [policy.Id]));
        Assert.Equal(affordable, paid.IsSuccess);
        if (affordable)
        {
            var after = CharacterSheet(paid.Value!);
            Assert.Equal(2750, after.CurrentEnergy);
            Assert.Equal(sheet.Resources!.LimitAdjustment, after.Resources!.LimitAdjustment);
            Assert.Equal(sheet.Secrets, after.Secrets);
        }
        else Assert.Equal("energy_limit_exceeded", paid.Error);
        Assert.Equal(original, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void TimedGroupRechecksAuthorityAndPausesWithoutPartialDebit()
    {
        var a = Policy(675, "a") with { Maintenance = true, SurchargeApplies = false };
        var b = Policy(675, "b") with { Maintenance = true, SurchargeApplies = false };
        var state = Prospective(Sheet());
        state = state with { Timeline = new(Effects: [new("upkeep", Character, TimedEffectKind.Maintenance, 30, 5, 10, PinnedPolicy: a, MaintenanceGroup: [a, b])]) };
        var first = ResourceTime.Advance(state, 5, Guid.NewGuid());
        Assert.True(first.IsSuccess, first.Error);
        Assert.Null(first.Value!.Timeline!.Decision);
        Assert.Equal(2650, CharacterSheet(first.Value).CurrentEnergy);
        Assert.Equal(15, Assert.Single(first.Value.Timeline.Effects!).NextMaintenanceAt);
        Assert.Equal(4000, CharacterSheet(state).CurrentEnergy);
        var revoked = first.Value with { TalentExecutorAuthorizations = first.Value.TalentExecutorAuthorizations!.Where(x => x.Definition.Id != "EN06").ToArray() };
        var second = ResourceTime.Advance(revoked, 15, Guid.NewGuid());
        Assert.True(second.IsSuccess, second.Error);
        Assert.Equal("energy_limit_exceeded", second.Value!.Timeline!.Decision!.Reason);
        Assert.Equal(2650, CharacterSheet(second.Value).CurrentEnergy);
        Assert.Equal(15, Assert.Single(second.Value.Timeline.Effects!).NextMaintenanceAt);
        Assert.Equal(2650, CharacterSheet(revoked).CurrentEnergy);
    }

    [Fact]
    public void DivineMaintenanceRecomputesOfferAfterRevocationWithoutChangingFrozenHealth()
    {
        var a = Policy(675, "a") with { Maintenance = true, SurchargeApplies = false };
        var b = Policy(675, "b") with { Maintenance = true, SurchargeApplies = false };
        var state = Prospective(TrwanieTests.Begin(Sheet()));
        var sheet = CharacterSheet(state);
        var before = JsonSerializer.Serialize(state);
        var offer = DivineMaintenanceRules.Preview(state, sheet, a, b, 10);
        Assert.True(offer.IsSuccess, offer.Error);
        Assert.True(offer.Value!.CanKeepBoth);
        var both = DivineMaintenanceRules.Prepare(state, sheet, a, b, 10);
        Assert.True(both.IsSuccess, both.Error);
        Assert.Equal(2650, both.Value!.Sheet.CurrentEnergy);
        Assert.Equal(sheet.Resources!.Health, both.Value.Sheet.Resources!.Health);
        var revoked = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(x => x.Definition.Id != "EN06").ToArray() };
        var changed = DivineMaintenanceRules.Preview(revoked, sheet, a, b, 10);
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.True(changed.Value!.RequiresChoice);
        Assert.Equal("divine_maintenance_choice_required", DivineMaintenanceRules.Prepare(revoked, sheet, a, b, 10).Error);
        var one = DivineMaintenanceRules.Prepare(revoked, sheet, a, b, 10, DivineMaintenancePriority.Hartowanie);
        Assert.True(one.IsSuccess, one.Error);
        Assert.True(one.Value!.KeepHartowanie);
        Assert.False(one.Value.KeepTrwanie);
        Assert.Equal(3325, one.Value.Sheet.CurrentEnergy);
        Assert.Equal(sheet.Resources.Health, one.Value.Sheet.Resources!.Health);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    internal static CampaignState CombatFlow(CampaignState state, decimal cost = 1250)
    {
        var a = CombatEngineTests.A;
        var sheet = CombatEngineTests.Character(state, a);
        sheet = sheet with { CurrentEnergy = 4000, Resources = sheet.Resources! with { Policies = [Policy(cost)] } };
        var authority = Prospective(sheet);
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == a ? c with { Sheet = CharacterSheet(authority) } : c).ToList(),
            TalentCatalog = authority.TalentCatalog,
            TalentRevisionHistory = authority.TalentRevisionHistory,
            TalentExecutorAuthorizations = authority.TalentExecutorAuthorizations,
            Encounters = [CombatEngineTests.Encounter(state) with
            {
                Participants = CombatEngineTests.Encounter(state).Participants.Select(p => p.Profile.CharacterId == a ? p with
                {
                    Profile = p.Profile with { Attacks = p.Profile.Attacks.Select(attack => attack with { EnergyPolicyIds = ["fixture"] }).ToArray() }
                } : p).ToArray()
            }]
        };
    }

    internal static CampaignState RevokeFlow(CampaignState state, string id) => state with
    {
        TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(x => x.Definition.Id != id).ToArray()
    };

    [Theory]
    [InlineData("EN06")]
    [InlineData("EN07")]
    [InlineData("EN09")]
    public void PendingAttackRechecksAvailabilityEvenWhenCostIsUnchanged(string revokedId)
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = CombatFlow(CombatEngineTests.Setup());
        var sheet = CombatEngineTests.Character(state, a);
        var attack = CombatValidation.Participant(CombatEngineTests.Encounter(state), a).Profile.Attacks.Single();
        var fingerprint = CombatValidation.PaymentFingerprint(sheet, attack, false, state);
        Assert.NotEqual("unavailable", fingerprint);
        Assert.Equal("unavailable", CombatValidation.PaymentFingerprint(sheet, attack, false));
        Assert.Equal(2750, CombatValidation.Payment(sheet, attack.EnergyPolicyIds, false, state).Value!.CurrentEnergy);
        var pending = CombatEngineTests.Do(state, new(CombatAction.Attack, ActorId: a, TargetId: b, AttackId: attack.Id));
        Assert.Equal(fingerprint, CombatEngineTests.Encounter(pending).Pending!.Plan.PaymentApproval);
        var revoked = RevokeFlow(pending, revokedId);
        var current = CombatEngineTests.Character(revoked, a);
        Assert.Equal(1250, EnergyRules.KnownCost(state, sheet, Policy(1250)));
        Assert.Equal(1250, EnergyRules.KnownCost(revoked, current, Policy(1250)));
        Assert.Equal("unavailable", CombatValidation.PaymentFingerprint(current, attack, false, revoked));
        var before = JsonSerializer.Serialize(revoked);
        var response = new CombatChange(CombatAction.React, ActorId: b, PhysicalRolls: [new(20, 20)]);
        Assert.Equal("energy_limit_exceeded", CombatEngine.Apply(revoked, Guid.NewGuid(), response).Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
        Assert.Equal(4000, current.CurrentEnergy);
        Assert.True(CombatEngineTests.Encounter(revoked).Turn!.MainAvailable);
        var paid = CombatEngineTests.Do(pending, response);
        Assert.Equal(2750, CombatEngineTests.Character(paid, a).CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(paid).Turn!.MainAvailable);
    }

    [Fact]
    public void AffordableAttackKeepsApprovalWhenOnlyLimitChanges()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = CombatFlow(CombatEngineTests.Setup(), 900);
        var pending = CombatEngineTests.Do(state, new(CombatAction.Attack, ActorId: a, TargetId: b, AttackId: "hit"));
        var revoked = RevokeFlow(pending, "EN06");
        var actor = CombatValidation.Participant(CombatEngineTests.Encounter(revoked), a);
        var sheet = CombatEngineTests.Character(revoked, a);
        Assert.Equal(1000, EnergyRules.Derive(revoked, sheet).Value!.Limit);
        Assert.Equal(CombatEngineTests.Encounter(pending).Pending!.Plan.PaymentApproval,
            CombatValidation.PaymentFingerprint(sheet, actor.Profile.Attacks.Single(), false, revoked));
        var paid = CombatEngineTests.Do(revoked, new(CombatAction.React, ActorId: b, PhysicalRolls: [new(20, 20)]));
        Assert.Equal(3100, CombatEngineTests.Character(paid, a).CurrentEnergy);
    }

    [Fact]
    public void TeleportRechecksFlowBeforeSpendingActionOrMovement()
    {
        var a = CombatEngineTests.A;
        var state = CombatFlow(ArenaExecutionTests.SetupArena());
        var arena = state.Arena!;
        var map = arena.Instance!;
        state = state with
        {
            Arena = arena with
            {
                Instance = map with
                {
                    Profiles = map.Profiles.Select(p => p.CharacterId == a ? p with
                    {
                        TeleportRange = 10,
                        TeleportCost = 2,
                        TeleportActionCost = CombatCost.Main,
                        TeleportEnergyPolicyIds = ["fixture"]
                    } : p).ToArray()
                }
            }
        };
        var change = new ArenaChange(ArenaAction.Teleport, ActorId: a, Destination: new(8, 5));
        var plan = ArenaExecutionTests.Plan(state, change);
        var revoked = RevokeFlow(state, "EN06");
        var before = JsonSerializer.Serialize(revoked);
        Assert.Equal("spatial_teleport_unavailable", ArenaRules.Plan(revoked, change, Dualidade.Application.ArenaProjection.Scene(revoked, a)).Error);
        Assert.Equal("spatial_teleport_unavailable", SpatialExecution.Apply(revoked, Guid.NewGuid(), change with { PlanFingerprint = plan.Fingerprint }, plan, "fixture").Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
        var paid = ArenaExecutionTests.Execute(state, change);
        Assert.Equal(2750, CombatEngineTests.Character(paid, a).CurrentEnergy);
        Assert.Equal(2, CombatEngineTests.Encounter(paid).Turn!.MovementSpent);
        Assert.False(CombatEngineTests.Encounter(paid).Turn!.MainAvailable);
    }

    [Fact]
    public void MoveAndAttackRevalidatesFlowAtReactionBoundary()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = CombatFlow(ArenaExecutionTests.SetupArena());
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: a, TargetId: b, AttackId: "hit");
        Assert.True(ArenaExecutionTests.Plan(state, change).CanComplete);
        var revoked = RevokeFlow(state, "EN09");
        Assert.Equal("energy_limit_exceeded", ArenaRules.Plan(revoked, change, Dualidade.Application.ArenaProjection.Scene(revoked, a)).Error);
        var moved = ArenaExecutionTests.Execute(state, change);
        Assert.Equal("attack", CombatEngineTests.Encounter(moved).Pending!.Kind);
        Assert.Equal(4000, CombatEngineTests.Character(moved, a).CurrentEnergy);
        Assert.True(CombatEngineTests.Encounter(moved).Turn!.MovementSpent > 0);
        revoked = RevokeFlow(moved, "EN09");
        var before = JsonSerializer.Serialize(revoked);
        Assert.Equal("energy_limit_exceeded", CombatEngine.Apply(revoked, Guid.NewGuid(), new(CombatAction.React, ActorId: b, PhysicalRolls: [new(20, 20)])).Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
        var paid = CombatEngineTests.Do(moved, new(CombatAction.React, ActorId: b, PhysicalRolls: [new(20, 20)]));
        Assert.Equal(2750, CombatEngineTests.Character(paid, a).CurrentEnergy);
    }

    [Fact]
    public void CombatHealRevalidatesFlowBeforeChargingOrHealing()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var profile = CombatEngineTests.Profile(a) with { Heals = [new("cure", "Cura de teste", "fixture", 10, EnergyPolicyIds: ["fixture"])] };
        var state = CombatFlow(CombatEngineTests.Setup(pa: profile));
        var damage = HealthRules.Damage(CombatEngineTests.Character(state, b), new(HealthAction.Damage, 20, Origin: "fixture"), "fixture", 0).Value!;
        state = state with { Characters = state.Characters.Select(c => c.Id == b ? c with { Sheet = damage } : c).ToList() };
        var change = new CombatChange(CombatAction.Heal, ActorId: a, TargetId: b, HealId: "cure", ParcelIds: ["fixture"]);
        Assert.True(CombatEngine.Validate(state, change).IsSuccess);
        var revoked = RevokeFlow(state, "EN07");
        var before = JsonSerializer.Serialize(revoked);
        Assert.Equal("energy_limit_exceeded", CombatEngine.Apply(revoked, Guid.NewGuid(), change).Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
        var paid = CombatEngineTests.Do(state, change);
        Assert.Equal(2750, CombatEngineTests.Character(paid, a).CurrentEnergy);
        Assert.Equal(damage.CurrentHp + 10, CombatEngineTests.Character(paid, b).CurrentHp);
    }

    [Fact]
    public void ArenaFingerprintBindsConventionalCostEvenIfBothQuotesAreAffordable()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = CombatFlow(ArenaExecutionTests.SetupArena(), 900);
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: a, TargetId: b, AttackId: "hit");
        var old = ArenaExecutionTests.Plan(state, change);
        var changed = CombatFlow(state, 950);
        var fresh = ArenaExecutionTests.Plan(changed, change);
        Assert.Equal(old.Path, fresh.Path);
        Assert.Equal(old.Cost, fresh.Cost);
        Assert.NotEqual(old.Fingerprint, fresh.Fingerprint);
        var before = JsonSerializer.Serialize(changed);
        Assert.Equal("spatial_plan_changed", SpatialExecution.Apply(changed, Guid.NewGuid(), change with { PlanFingerprint = old.Fingerprint }, fresh, "fixture").Error);
        Assert.Equal(before, JsonSerializer.Serialize(changed));
    }

    [Fact]
    public void HeadlessOpportunityPreviewRejectsRevokedFlowBeforeReaction()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = CombatFlow(CombatEngineTests.Setup());
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: a));
        state = CombatEngineTests.Do(state, new(CombatAction.Move, ActorId: b, Destination: new(5)));
        Assert.Equal("movement", CombatEngineTests.Encounter(state).Pending!.Kind);
        var reaction = new CombatChange(CombatAction.React, ActorId: a, Defense: DefenseChoice.Opportunity, AttackId: "hit");
        Assert.True(CombatEngine.Validate(state, reaction).IsSuccess);
        var revoked = RevokeFlow(state, "EN06");
        Assert.Equal("energy_limit_exceeded", CombatEngine.Validate(revoked, reaction).Error);
        var before = JsonSerializer.Serialize(revoked);
        Assert.Equal("energy_limit_exceeded", CombatEngine.Apply(revoked, Guid.NewGuid(), reaction).Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManifestationAndKnownVoxRecomputeAuthorityWithoutChangingNominalCost(bool vox)
    {
        const string id = "flow-manifestation";
        var definition = new ManifestationDefinition(id, "v1", "Fixture", "Fixture", "Fixture",
            vox ? ManifestationCategory.Vox : ManifestationCategory.Special, new(EntityKind.Character),
            new([], MasteryId: vox ? "vox" : null, Eligible: true, Known: !vox),
            new(ActivationKind.Active, ActionCost: "main", Recitation: vox ? "Fixture" : ""), new(), new(), [], "Fixture", true,
            Visibility: vox ? AssetVisibility.Campaign : AssetVisibility.MasterOnly, EnergyPolicyIds: ["flow-cost"], VoxGrade: vox ? 1 : null);
        var policy = new EnergyPolicy("flow-cost", "Fixture", "v1", vox ? EnergyCategory.Vox : EnergyCategory.Conventional,
            1250, Source: "Fixture", ManifestationId: id);
        var sheet = Sheet();
        sheet = sheet with
        {
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            VoxKnowledge = vox ? new([new(id, "v1")]) : null,
            Resources = sheet.Resources! with { Policies = [policy] }
        };
        var state = Prospective(sheet);
        var imported = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [definition])));
        Assert.True(imported.IsSuccess, imported.Error);
        var scoped = AssetEngine.Apply(imported.Value!, Guid.NewGuid(), new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        Assert.True(scoped.IsSuccess, scoped.Error);
        state = scoped.Value!;
        var change = new AssetChange(vox ? AssetAction.CastKnownVox : AssetAction.RecordManifestation, Id: "instance", Reason: "Fixture",
            CharacterId: Character, DefinitionId: id, DefinitionVersion: "v1", ScopeId: "scope", Targets: [Character]);
        var snapshot = JsonSerializer.Serialize(state);
        var command = Guid.NewGuid();
        var result = AssetEngine.Apply(state, command, change);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(2750, CharacterSheet(result.Value!).CurrentEnergy);
        var instance = Assert.Single(result.Value!.Assets!.Instances!);
        Assert.Equal(1250, instance.OwnCostPaid);
        Assert.Equal(command, instance.ActivationTrace!.CommandId);
        Assert.Equal(policy, Assert.Single(instance.ActivationTrace!.PaymentPolicies));
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        foreach (var revoked in new[] { "EN06", "EN07", "EN09" })
        {
            var next = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Id != revoked).ToArray() };
            var before = JsonSerializer.Serialize(next);
            var failed = AssetEngine.Apply(next, command, change);
            Assert.Equal("energy_limit_exceeded", failed.Error);
            Assert.Null(failed.Value);
            Assert.Equal(4000, CharacterSheet(next).CurrentEnergy);
            Assert.Empty(next.Assets!.Instances ?? []);
            Assert.Equal(before, JsonSerializer.Serialize(next));
        }
    }

    [Fact]
    public void ManifestationGroupSharesLimitAndSpecializedExecutorsRemainRequired()
    {
        var definition = new ManifestationDefinition("flow-group", "v1", "Fixture", "Fixture", "Fixture",
            ManifestationCategory.Special, new(EntityKind.Character), new([], Eligible: true, Known: true),
            new(ActivationKind.Active), new(), new(), [], "Fixture", true, EnergyPolicyIds: ["a", "b"]);
        var sheet = Sheet();
        var state = Prospective(sheet with { Resources = sheet.Resources! with { Policies = [Policy(675, "a"), Policy(675, "b")] } });
        sheet = CharacterSheet(state);
        var snapshot = JsonSerializer.Serialize(state);
        Assert.Equal("energy_limit_exceeded", ManifestationPaymentRules.Prepare(sheet, definition, 0).Error);
        var result = ManifestationPaymentRules.Prepare(state, sheet, definition, 0);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(1350, result.Value!.Outcome.OwnCost);
        Assert.Equal(2650, result.Value.Outcome.Sheet.CurrentEnergy);
        var revoked = state with { TalentExecutorAuthorizations = [] };
        Assert.Equal("energy_limit_exceeded", ManifestationPaymentRules.Prepare(revoked, sheet, definition, 0).Error);
        var free = ManifestationPaymentRules.Prepare(revoked, sheet, definition with { EnergyPolicyIds = [] }, 0);
        Assert.True(free.IsSuccess, free.Error);
        Assert.Same(sheet, free.Value!.Outcome.Sheet);
        Assert.Equal("trwanie_executor_required", ManifestationPaymentRules.Prepare(state, sheet, definition with { Targeting = new(Trwanie: true) }, 0).Error);
        Assert.Equal("hartowanie_executor_required", ManifestationPaymentRules.Prepare(state, sheet, definition with { Targeting = new(Hartowanie: true) }, 0).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    internal static CampaignState AttachRacialFlow(CampaignState state, SheetState sheet)
    {
        var authority = Prospective(sheet);
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == CombatEngineTests.A ? c with { Sheet = CharacterSheet(authority) } : c).ToList(),
            TalentCatalog = authority.TalentCatalog,
            TalentRevisionHistory = authority.TalentRevisionHistory,
            TalentExecutorAuthorizations = authority.TalentExecutorAuthorizations
        };
    }

    [Fact]
    public void RacialActivationRecomputesFlowBeforeSpendingActionOrCreatingCapability()
    {
        var actor = CombatEngineTests.A;
        var state = RacialArsenalTests.Ready();
        var original = CombatEngineTests.Character(state, actor);
        var sheet = Sheet(balance: 3000, stock: 31000) with { RacialIdentity = original.RacialIdentity, Masteries = original.Masteries };
        sheet = sheet with { Resources = sheet.Resources! with { Policies = original.Resources!.Policies } };
        state = AttachRacialFlow(state, sheet);
        sheet = CombatEngineTests.Character(state, actor);
        Assert.Equal(310, EnergyRules.Derive(sheet).Value!.Limit);
        Assert.Equal(418, EnergyRules.Derive(state, sheet).Value!.Limit);
        var change = RacialArsenalTests.Use(RacialCapabilityKind.Cisza);
        var command = Guid.NewGuid();
        var snapshot = JsonSerializer.Serialize(state);
        var result = RacialArsenalCommands.Prepare(state, CombatEngineTests.Encounter(state), change, command);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(400, result.Value!.EnergyCost);
        var paid = CombatEngineTests.Character(result.Value.State, actor);
        Assert.Equal(2600, paid.CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(result.Value.State).Turn!.BonusAvailable);
        Assert.Equal(RacialCapabilityKind.Cisza, Assert.Single(paid.Resources!.Arsenal!.Active).Kind);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        foreach (var id in new[] { "EN06", "EN07", "EN09" })
        {
            var revoked = RevokeFlow(state, id);
            var before = JsonSerializer.Serialize(revoked);
            var failed = RacialArsenalCommands.Prepare(revoked, CombatEngineTests.Encounter(revoked), change, command);
            Assert.Equal("energy_limit_exceeded", failed.Error);
            Assert.Null(failed.Value);
            Assert.Equal(before, JsonSerializer.Serialize(revoked));
        }
    }

    [Theory]
    [InlineData(null, 90, 135)]
    [InlineData("EN06", 66, 99)]
    [InlineData("EN07", 73, 110)]
    [InlineData("EN09", 80, 120)]
    public void RegenerationQuoteAndCombatPaymentShareCurrentFlow(string? revoked, int hp, int cost)
    {
        var actor = CombatEngineTests.A;
        var state = RegenerationTests.Ready();
        var sheet = CombatEngineTests.Character(state, actor);
        sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = -.99m } };
        state = AttachRacialFlow(state, sheet);
        if (revoked is not null) state = RevokeFlow(state, revoked);
        var change = new CombatChange(CombatAction.Regenerate, ActorId: actor, Regeneration: new(100, ["wound"], []), Reason: "Fixture");
        var quote = RegenerationCombatRules.Quote(state, CombatEngineTests.Encounter(state), change);
        Assert.True(quote.IsSuccess, quote.Error);
        Assert.Equal(hp, quote.Value!.HealedHp);
        Assert.Equal(cost, quote.Value.EnergyCost);
        var before = JsonSerializer.Serialize(state);
        var result = CombatEngine.Apply(state, Guid.NewGuid(), change);
        Assert.True(result.IsSuccess, result.Error);
        var paid = CombatEngineTests.Character(result.Value!, actor);
        Assert.Equal(500 + hp, paid.CurrentHp);
        Assert.Equal(5000 - cost, paid.CurrentEnergy);
        Assert.Equal(JsonSerializer.Serialize(quote.Value), JsonSerializer.Serialize(Assert.Single(paid.Resources!.Regeneration!.Receipts!).Quote));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(false, 90, 135)]
    [InlineData(true, 66, 99)]
    public void AutomaticRegenerationEndTurnUsesCurrentFlow(bool revoke, int hp, int cost)
    {
        var actor = CombatEngineTests.A;
        var state = RegenerationTests.Ready(4);
        var sheet = CombatEngineTests.Character(state, actor);
        sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = -.99m } };
        state = AttachRacialFlow(state, sheet);
        if (revoke) state = RevokeFlow(state, "EN06");
        var before = JsonSerializer.Serialize(state);
        var result = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
        Assert.True(result.IsSuccess, result.Error);
        var paid = CombatEngineTests.Character(result.Value!, actor);
        Assert.Equal(500 + hp, paid.CurrentHp);
        Assert.Equal(5000 - cost, paid.CurrentEnergy);
        var receipt = Assert.Single(paid.Resources!.Regeneration!.Receipts!);
        Assert.Equal(RegenerationMode.Automatic, receipt.Quote.Mode);
        Assert.Equal(hp, receipt.Quote.HealedHp);
        Assert.Equal(cost, receipt.Quote.EnergyCost);
        Assert.Single(CombatEngineTests.Encounter(result.Value!).Events!, e => e.Kind == "regeneration_automatic");
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ExpertWindowRechecksAuthorityAfterReloadBeforeSpendingReaction()
    {
        var a = CombatEngineTests.A;
        var b = CombatEngineTests.B;
        var state = RegenerationTests.Ready(4);
        var sheet = CombatEngineTests.Character(state, a);
        sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = -.16m } };
        state = AttachRacialFlow(state, sheet);
        var encounter = CombatEngineTests.Encounter(state);
        state = state with
        {
            Encounters = [encounter with
            {
                Turn = new(b), NextIndex = 2,
                Participants = encounter.Participants.Select(p => p.Profile.CharacterId == b ? p with
                {
                    Profile = p.Profile with { Attacks = [CombatEngineTests.Attack(damage: 600, bonus: 50) with { Recovery = RecoveryOrigin.Conventional }] }
                } : p).ToArray()
            }]
        };
        state = CombatEngineTests.Do(state, new(CombatAction.Attack, ActorId: b, TargetId: a, AttackId: "hit"));
        state = CombatEngineTests.Do(state, new(CombatAction.React, ActorId: a, PhysicalRolls: [new(20, 15)]));
        var window = Assert.IsType<RegenerationWindow>(CombatEngineTests.Encounter(state).RegenerationWindow);
        Assert.Equal(RegenerationMode.Expert, window.Mode);
        var response = new CombatChange(CombatAction.ResolveRegeneration, ActorId: a, RegenerationWindowId: window.Id,
            RegenerationAccepted: true, Regeneration: new(180, ["wound", window.ImpactId + ":0"], []), Reason: "Fixture");
        var quote = RegenerationCombatRules.Quote(state, CombatEngineTests.Encounter(state), response);
        Assert.True(quote.IsSuccess, quote.Error);
        Assert.True(quote.Value!.HealedHp > 100);
        var revoked = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(RevokeFlow(state, "EN06")))!;
        var before = JsonSerializer.Serialize(revoked);
        Assert.Equal("regeneration_expert_insufficient", RegenerationCombatRules.Quote(revoked, CombatEngineTests.Encounter(revoked), response).Error);
        Assert.Equal("regeneration_expert_insufficient", CombatEngine.Apply(revoked, Guid.NewGuid(), response).Error);
        Assert.Equal(before, JsonSerializer.Serialize(revoked));
        var paid = CombatEngineTests.Do(state, response);
        var result = CombatEngineTests.Character(paid, a);
        Assert.Equal(quote.Value.HealedHp - 100, result.CurrentHp);
        Assert.Equal(5000 - quote.Value.EnergyCost, result.CurrentEnergy);
        Assert.Equal(1, CombatEngineTests.Encounter(paid).Participants.Single(p => p.Profile.CharacterId == a).ReactionsUsed);
        Assert.Single(result.Resources!.Regeneration!.Receipts!);
    }

    [Fact]
    public void VitalWindowAfterRevocationFallsBackToOneSaveWithoutPartialFixedPayment()
    {
        var actor = CombatEngineTests.A;
        var state = SurvivalRulesTests.Survivors(RegenerationTests.Ready(5, 0));
        var sheet = CombatEngineTests.Character(state, actor);
        sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = -.157m } };
        state = AttachRacialFlow(state, sheet);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: actor));
        var window = Assert.IsType<RegenerationWindow>(CombatEngineTests.Encounter(state).RegenerationWindow);
        Assert.Equal(RegenerationMode.Vital, window.Mode);
        var response = new CombatChange(CombatAction.ResolveRegeneration, ActorId: actor, RegenerationWindowId: window.Id,
            RegenerationAccepted: true, Regeneration: new(100, ["wound"], []), Reason: "Fixture");
        var quote = RegenerationCombatRules.Quote(state, CombatEngineTests.Encounter(state), response);
        Assert.True(quote.IsSuccess, quote.Error);
        Assert.True(quote.Value!.HealedHp > 0);
        var revoked = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(RevokeFlow(state, "EN06")))!;
        Assert.Equal("regeneration_fixed_cost_unaffordable", RegenerationCombatRules.Quote(revoked, CombatEngineTests.Encounter(revoked), response).Error);
        var declined = CombatEngineTests.Do(revoked, response with { PhysicalRolls = [new(20, 12)] });
        var unpaid = CombatEngineTests.Character(declined, actor);
        Assert.Equal(0, unpaid.CurrentHp);
        Assert.Equal(5000, unpaid.CurrentEnergy);
        Assert.Null(unpaid.Resources!.Regeneration);
        Assert.Null(CombatEngineTests.Encounter(declined).RegenerationWindow);
        Assert.Single(CombatEngineTests.Encounter(declined).Events!, e => e.Kind == "death_save");
        var paid = CombatEngineTests.Do(state, response);
        var restored = CombatEngineTests.Character(paid, actor);
        Assert.Equal(quote.Value.HealedHp, restored.CurrentHp);
        Assert.Equal(5000 - quote.Value.EnergyCost, restored.CurrentEnergy);
        Assert.Single(restored.Resources!.Regeneration!.Receipts!);
        Assert.DoesNotContain(CombatEngineTests.Encounter(paid).Events!, e => e.Kind == "death_save");
    }

    [Fact]
    public void StrahlFingerprintAndVitalPaymentIgnoreConventionalFlowWithoutDiscount()
    {
        var state = Prospective(StrahlCombatTests.Caster());
        var sheet = CharacterSheet(state);
        var attack = StrahlCombatTests.Strahl with { EnergyPolicyIds = [StrahlCombatTests.PolicyId] };
        var fingerprint = CombatValidation.PaymentFingerprint(sheet, attack, false, state);
        Assert.NotEqual("unavailable", fingerprint);
        var prepared = StrahlRules.Prepare(sheet, attack, false, 0);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(4000, prepared.Value!.OwnCost);
        Assert.True(prepared.Value.VitalCost > 0);
        Assert.Equal(sheet.CurrentHp, prepared.Value.Sheet.CurrentHp);
        foreach (var id in new[] { "EN06", "EN07", "EN09" })
        {
            var revoked = RevokeFlow(state, id);
            Assert.True(EnergyRules.Derive(state, sheet).Value!.Limit > EnergyRules.Derive(revoked, sheet).Value!.Limit);
            Assert.Equal(fingerprint, CombatValidation.PaymentFingerprint(sheet, attack, false, revoked));
        }
        var variant = new EnergyPolicy("variant", "Fixture", "v1", EnergyCategory.Strahl, 5000,
            IgnoreLimit: true, Source: "Fixture");
        Assert.Equal("insufficient_energy", EnergyRules.Pay(state, sheet, [variant], false, 0).Error);
        var funded = sheet with { CurrentEnergy = 8000 };
        var paid = EnergyRules.Pay(state, funded, [variant], false, 0);
        Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal(6250, paid.Value!.OwnCost);
        Assert.Equal(0, paid.Value.VitalCost);
        Assert.Equal(1750, paid.Value.Sheet.CurrentEnergy);
    }

    [Fact]
    public void StrahlVariantAndSalvoKeepTheirOwnLimitExceptionAndNeverPayVital()
    {
        var variant = new EnergyPolicy("variant", "Fixture", "v1", EnergyCategory.Strahl, 6500,
            IgnoreLimit: true, Source: "Fixture", ManifestationId: "variant");
        var salvo = new EnergyPolicy("salvo", "Fixture", "v1", EnergyCategory.Strahl, 5000,
            IgnoreLimit: true, Source: "Fixture", ManifestationId: "salvo");
        var sheet = StrahlCombatTests.Caster(energy: 20000);
        sheet = sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 1000000 },
            Resources = sheet.Resources! with { LimitAdjustment = -.99m, Policies = [variant, salvo] }
        };
        var state = Prospective(sheet);
        sheet = CharacterSheet(state);
        Assert.True(EnergyRules.Derive(state, sheet).Value!.Limit < 6250);
        var preparedVariant = StrahlVariantRules.Prepare(sheet, StrahlVariantKind.Lebensraubstrahl, variant.Id, variant.Id, 0);
        var preparedSalvo = StrahlSalvoRules.Prepare(sheet, StrahlSalvoKind.Salvenstrahl, Character, [Guid.NewGuid()], salvo.Id, salvo.Id, 0);
        Assert.True(preparedVariant.IsSuccess, preparedVariant.Error);
        Assert.True(preparedSalvo.IsSuccess, preparedSalvo.Error);
        Assert.Equal(8125, preparedVariant.Value!.Payment.OwnCost);
        Assert.Equal(6250, preparedSalvo.Value!.Payment.OwnCost);
        foreach (var current in new[] { state, RevokeFlow(state, "EN06") })
        {
            var paidVariant = EnergyRules.Pay(current, sheet, [variant], false, 0);
            var paidSalvo = EnergyRules.Pay(current, sheet, [salvo], false, 0);
            Assert.True(paidVariant.IsSuccess, paidVariant.Error);
            Assert.True(paidSalvo.IsSuccess, paidSalvo.Error);
            Assert.Equal(JsonSerializer.Serialize(preparedVariant.Value.Payment), JsonSerializer.Serialize(paidVariant.Value));
            Assert.Equal(JsonSerializer.Serialize(preparedSalvo.Value.Payment), JsonSerializer.Serialize(paidSalvo.Value));
        }
        var poor = sheet with { CurrentEnergy = 1 };
        Assert.Equal("insufficient_energy", StrahlVariantRules.Prepare(poor, StrahlVariantKind.Lebensraubstrahl, variant.Id, variant.Id, 0).Error);
        Assert.Equal("insufficient_energy", StrahlSalvoRules.Prepare(poor, StrahlSalvoKind.Salvenstrahl, Character, [Guid.NewGuid()], salvo.Id, salvo.Id, 0).Error);
    }

}
