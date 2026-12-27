using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ResourceTests
{
    private static readonly Guid Character = Guid.NewGuid(), Second = Guid.NewGuid();
    private static SheetState Fixture(decimal stock = 10000, decimal balance = 0, int level = 1, decimal con = 10, decimal will = 10)
    {
        var sheet = SheetRules.Create() with { Level = level, Experience = SheetRules.ExperienceToReach(level), Secrets = new(EnergyStock: stock), CurrentEnergy = balance, CurrentHp = 23 };
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = a.Kind == AttributeKind.Constitution ? con : a.Kind == AttributeKind.Will ? will : 10, NaturalBudgetCost = 0 }).ToArray() };
        return sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Passive: [], Policies: [], Counters: []) };
    }
    private static CampaignState Campaign(SheetState sheet, SheetState? second = null) => new(Guid.NewGuid(), "Fixture", 0, [],
        second is null ? [new(Character, "Fixture", "", "", "", false, null, Sheet: sheet)] : [new(Character, "A", "", "", "", false, null, Sheet: sheet), new(Second, "B", "", "", "", false, null, Sheet: second)], [], [], [], [], [], [], [], Timeline: new());
    private static CampaignState Apply(CampaignState state, ResourceChange command, Guid? target = null)
    {
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), target ?? Character, command); Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }
    private static SheetState Sheet(CampaignState state, Guid? id = null) => state.Characters.Single(c => c.Id == (id ?? Character)).Sheet!;
    private static EnergyPolicy Policy(decimal cost, string id = "fixture", bool surcharge = false) => new(id, "Fixture", "test-1", EnergyCategory.Conventional, cost, true, SurchargeApplies: surcharge, Source: "fixture");
    private static CampaignState Rest(CampaignState state, decimal seconds, ActivityInterval[]? activities = null, RestEligibility eligibility = RestEligibility.None) =>
        Apply(state, new(ResourceAction.Rest, Rest: new(seconds, [new(Character, activities ?? [new(0, seconds, ActivityKind.Sleep)], Eligibility: eligibility, ApprovalReason: eligibility is RestEligibility.Long or RestEligibility.Short ? "Aprovação fictícia do mestre" : "")]), Reason: "Fixture de descanso"));

    private static CampaignState WithReposeRecovery(SheetState sheet, string condition = "valid")
    {
        var definition = ReviewedReposeRecovery.Definition();
        var state = Campaign(sheet with
        {
            Talents = condition == "missing" ? [] : [new(definition.Id, condition == "wrong-version" ? "wrong" : definition.Version, definition.Cost)]
        });
        state = state with { TalentCatalog = [definition], TalentExecutorAuthorizations = [], TalentRevisionHistory = [] };
        if (condition == "legacy") return state with { TalentExecutorAuthorizations = null };
        if (condition == "unauthorized") return state;
        var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Character, "fixture", true);
        Assert.True(authorized.IsSuccess, authorized.Error);
        state = authorized.Value!;
        if (condition == "revoked")
        {
            var revoked = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Character, "fixture", false);
            Assert.True(revoked.IsSuccess, revoked.Error);
            state = revoked.Value!;
        }
        return state;
    }

    [Theory]
    [InlineData(ActivityKind.Repose, null, 60)]
    [InlineData(ActivityKind.Watch, ActivityKind.Repose, 60)]
    [InlineData(ActivityKind.Watch, ActivityKind.Everyday, 20)]
    [InlineData(ActivityKind.Watch, ActivityKind.Combat, 0)]
    [InlineData(ActivityKind.Combat, null, 0)]
    [InlineData(ActivityKind.Everyday, null, 20)]
    // 10 minutos de entrada como repouso, com os 20% do talento, e 50 de meditação.
    [InlineData(ActivityKind.Meditation, null, 76)]
    [InlineData(ActivityKind.Sleep, null, 125)]
    public void ReviewedEn16AppliesOnlyToExplicitConventionalRepose(ActivityKind activity, ActivityKind? watchAs, int expected)
    {
        var state = Rest(WithReposeRecovery(Fixture()), 3600, [new(0, 3600, activity, watchAs)]);
        Assert.Equal((decimal)expected, Sheet(state).CurrentEnergy);
        Assert.Equal(23, Sheet(state).CurrentHp);
        Assert.Equal(3600, state.Timeline!.Seconds);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong-version")]
    [InlineData("unauthorized")]
    [InlineData("revoked")]
    [InlineData("legacy")]
    public void ReviewedEn16RequiresExactAcquisitionAndCurrentAuthority(string condition)
    {
        var state = Rest(WithReposeRecovery(Fixture(), condition), 3600, [new(0, 3600, ActivityKind.Repose)]);
        Assert.Equal(50, Sheet(state).CurrentEnergy);
    }

    [Fact]
    public void ReviewedEn16PreservesFractionalRecoveryCapAndArbitratedMultiplier()
    {
        var whole = Rest(WithReposeRecovery(Fixture(170)), 3600, [new(0, 3600, ActivityKind.Repose)]);
        var split = WithReposeRecovery(Fixture(170));
        for (var i = 0; i < 60; i++) split = Rest(split, 60, [new(0, 60, ActivityKind.Repose)]);
        Assert.Equal(Sheet(whole).CurrentEnergy, Sheet(split).CurrentEnergy);
        Assert.Equal(Sheet(whole).Resources!.RecoveryRemainder, Sheet(split).Resources!.RecoveryRemainder);
        var mixed = Rest(WithReposeRecovery(Fixture()), 7200, [new(0, 3600, ActivityKind.Everyday), new(3600, 7200, ActivityKind.Repose)]);
        Assert.Equal(80, Sheet(mixed).CurrentEnergy);
        var adjusted = Apply(WithReposeRecovery(Fixture()), new(ResourceAction.Rest,
            Rest: new(3600, [new(Character, [new(0, 3600, ActivityKind.Repose)], RecoveryMultiplier: .5m)]), Reason: "Fixture"));
        Assert.Equal(30, Sheet(adjusted).CurrentEnergy);
        var capped = Rest(WithReposeRecovery(Fixture(balance: 990)), 3600, [new(0, 3600, ActivityKind.Repose)]);
        Assert.Equal(1000, Sheet(capped).CurrentEnergy);
        Assert.Equal(0, Sheet(capped).Resources!.RecoveryRemainder);
    }

    [Fact]
    public void ReviewedEn16DefinitionStaysOutsideAutomaticGeneration()
    {
        var state = WithReposeRecovery(Fixture());
        var definition = ReviewedReposeRecovery.Definition();
        Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Description = "changed" }).IsSuccess);
        Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == definition.Id);
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == definition.Id);
    }

    [Fact]
    public void E001_ProtectedReserveLimitAndPassiveBaseAreSegregated()
    {
        var sheet = Fixture(balance: 9100, level: 10, con: 400, will: 400);
        sheet = sheet with { Skills = sheet.Skills.Select(s => s.Id == "manipulation" ? s with { Points = 10 } : s).ToArray() };
        var derived = EnergyRules.Derive(sheet).Value!; Assert.Equal(500, derived.Protected); Assert.Equal(9100, derived.Reserve); Assert.Equal(1638, derived.Limit);
        var withPassive = sheet with { Resources = sheet.Resources! with { Passive = [new(AttributeKind.Constitution, 50)] } };
        Assert.Equal(derived, EnergyRules.Derive(withPassive).Value); Assert.Equal(450, SheetRules.Derive(withPassive).Value!.Single(a => a.Kind == AttributeKind.Constitution).Effective);
        var frozen = JsonSerializer.Serialize(sheet); _ = EnergyRules.Project(sheet, false); Assert.Equal(frozen, JsonSerializer.Serialize(sheet)); Assert.DoesNotContain("10000", JsonSerializer.Serialize(EnergyRules.Project(sheet, false)));
    }
    [Fact]
    public void E002_E003_E004_CostOverloadSequentialAndSimultaneousValidation()
    {
        var sheet = Fixture(balance: 9100, level: 10, con: 400, will: 400);
        sheet = sheet with { Skills = sheet.Skills.Select(s => s.Id == "manipulation" ? s with { Points = 10 } : s).ToArray(), Resources = sheet.Resources! with { ControlOverride = .8m } };
        var vox = Policy(1300, surcharge: true) with { Category = EnergyCategory.Vox };
        Assert.Equal(1625, EnergyRules.Cost(vox, EnergyRules.Derive(sheet).Value!, 0)); Assert.Equal(2032, EnergyRules.Cost(vox, EnergyRules.Derive(sheet).Value!, 1));
        Assert.True(EnergyRules.Pay(sheet, [vox], false, 0).IsSuccess); Assert.Equal("energy_limit_exceeded", EnergyRules.Pay(sheet with { Resources = sheet.Resources with { ManifestationOverloads = [new(vox.Id, 1)] } }, [vox], false, 0).Error);
        var conventional = Fixture(100000, 4000) with { Resources = Fixture().Resources! with { LimitAdjustment = .05m } };
        Assert.Equal(1500, EnergyRules.Derive(conventional).Value!.Limit); Assert.Equal(2000, EnergyRules.Pay(conventional, [Policy(1000), Policy(1000)], false, 0).Value!.Sheet.CurrentEnergy);
        Assert.Equal("energy_limit_exceeded", EnergyRules.Pay(conventional, [Policy(1000), Policy(1000)], true, 0).Error);
        var poor = Fixture(100000, 25); var before = JsonSerializer.Serialize(poor); Assert.Equal("insufficient_energy", EnergyRules.Pay(poor, [Policy(40) with { EcoEligible = true }], false, 0).Error);
        Assert.Equal(before, JsonSerializer.Serialize(poor)); Assert.Equal("insufficient_energy", EnergyRules.Pay(Fixture(100000, 0), [Policy(1)], false, 0).Error);
    }
    [Fact]
    public void StrahlFoundationPaysDeficitWithoutTouchingProtectedEnergy()
    {
        var sheet = Fixture(100000, 4000, con: 320) with { CurrentHp = 500 };
        sheet = sheet with { Resources = sheet.Resources! with { ControlOverride = .8m, LimitAdjustment = -.025m, VitalPaymentEligible = true, Health = HealthRules.Initialize(sheet) } };
        Assert.Equal(1500, EnergyRules.Derive(sheet).Value!.Limit);
        var strahl = Policy(5000) with { Category = EnergyCategory.Strahl, IgnoreLimit = true, VitalPayment = true }; var result = EnergyRules.Pay(sheet, [strahl], false, 0);
        Assert.True(result.IsSuccess, result.Error); Assert.Equal(4000, result.Value!.OwnCost); Assert.Equal(450, result.Value.VitalCost); Assert.Equal(0, result.Value.Sheet.CurrentEnergy); Assert.Equal(50, result.Value.Sheet.CurrentHp);
        Assert.Equal(LifeState.Alive, result.Value.Sheet.Resources!.Health!.Life); Assert.Equal(HealthParcelKind.VitalCost, result.Value.Sheet.Resources.Health.Parcels!.Single().Kind);
        Assert.Equal(450, result.Value.Sheet.Resources.Health.Parcels!.Single().Applied); Assert.Equal(100000, result.Value.Sheet.Secrets.EnergyStock);
        Assert.False(EnergyRules.Pay(sheet, [strahl with { Category = EnergyCategory.Vox }], false, 0).IsSuccess);
        var frozen = sheet with { CurrentEnergy = 10000, Resources = sheet.Resources with { Health = sheet.Resources.Health! with { Frozen = true } } };
        Assert.Equal("strahl_blocked_while_frozen", EnergyRules.Pay(frozen, [strahl with { VitalPayment = false }], false, 0).Error);
        var exact = sheet with { CurrentHp = 450 };
        Assert.Equal("vital_payment_boundary_pending", EnergyRules.Pay(exact, [strahl], false, 0).Error);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LethalStandaloneStrahlResourceCommandRejectsWithoutChangingAnyState(bool precedingPayment)
    {
        var strahl = Policy(5000, "strahl") with { Category = EnergyCategory.Strahl, IgnoreLimit = true, VitalPayment = true };
        var sheet = Fixture(100000, 4000, con: 320) with { CurrentHp = 400 };
        sheet = sheet with
        {
            Resources = sheet.Resources! with
            {
                ControlLevel = 2,
                VitalPaymentEligible = true,
                Health = HealthRules.Initialize(sheet),
                Policies = [Policy(50, "other"), strahl]
            }
        };
        var state = Campaign(sheet); var before = JsonSerializer.Serialize(state);
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), Character,
            new(ResourceAction.Pay, PolicyIds: precedingPayment ? ["other", "strahl"] : ["strahl"]));
        Assert.False(result.IsSuccess);
        Assert.Equal("lethal_strahl_requires_joint_resolution", result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal(400, Sheet(state).CurrentHp); Assert.Equal(4000, Sheet(state).CurrentEnergy);
        Assert.Equal(LifeState.Alive, Sheet(state).Resources!.Health!.Life);
    }
    [Theory]
    [InlineData(28800, ActivityKind.Sleep, 1000)]
    [InlineData(36000, ActivityKind.Sleep, 1000)]
    [InlineData(14400, ActivityKind.Meditation, 315)]
    public void E005_E006_SleepAndMeditationCap(decimal seconds, ActivityKind activity, decimal expected)
    {
        var state = Rest(Campaign(Fixture()), seconds, [new(0, seconds, activity)]); Assert.Equal(expected, Sheet(state).CurrentEnergy); Assert.Equal(23, Sheet(state).CurrentHp); Assert.Equal(seconds, state.Timeline!.Seconds);
    }
    [Fact]
    public void E007_E008_E014_IntervalsFractionsAndNoStoredOverflow()
    {
        var state = Rest(Campaign(Fixture()), 14400, [new(0, 7200, ActivityKind.Everyday), new(7200, 14400, ActivityKind.Repose)]); Assert.Equal(140, Sheet(state).CurrentEnergy);
        foreach (var stock in new[] { 10000, 170 })
        {
            var oneHour = Rest(Campaign(Fixture(stock)), 3600, [new(0, 3600, ActivityKind.Everyday)]); var minutes = Campaign(Fixture(stock));
            for (var i = 0; i < 60; i++) minutes = Rest(minutes, 60, [new(0, 60, ActivityKind.Everyday)]);
            Assert.Equal(Sheet(oneHour).CurrentEnergy, Sheet(minutes).CurrentEnergy); Assert.Equal(Sheet(oneHour).Resources!.RecoveryRemainder, Sheet(minutes).Resources!.RecoveryRemainder);
        }
        state = Rest(Campaign(Fixture(balance: 1000)), 3600); Assert.Equal(0, Sheet(state).Resources!.RecoveryRemainder);
        var paid = EnergyRules.Pay(Sheet(state), [Policy(100)], false, state.Timeline!.Seconds).Value!.Sheet; state.Characters[0] = state.Characters[0] with { Sheet = paid };
        state = Rest(state, 1); Assert.Equal(900, Sheet(state).CurrentEnergy); Assert.Equal(125000, Sheet(state).Resources!.RecoveryRemainder);
    }
    [Fact]
    public void E009_GroupClockOnceWatchRequiresExplicitClassification()
    {
        var request = new RestRequest(28800, [new(Character, [new(0, 28800, ActivityKind.Sleep)]), new(Second, [new(0, 14400, ActivityKind.Sleep), new(14400, 28800, ActivityKind.Watch, ActivityKind.Everyday)])]);
        var state = Apply(Campaign(Fixture(), Fixture()), new(ResourceAction.Rest, Rest: request, Reason: "Fixture individual"));
        Assert.Equal(28800, state.Timeline!.Seconds); Assert.Equal(1000, Sheet(state).CurrentEnergy); Assert.Equal(580, Sheet(state, Second).CurrentEnergy); Assert.All(state.Timeline.Rests!.Single().Results, r => Assert.True(r.UsesPending));
        Assert.Equal("watch_activity_requires_ruling", ResourceTime.ValidateRest(request with { Participants = [new(Character, [new(0, 28800, ActivityKind.Watch)])] }).Error);
        Assert.False(ResourceTime.ValidateRest(request with { Participants = [new(Character, [new(0, 28800, ActivityKind.Sleep), new(0, 28800, ActivityKind.Meditation)])] }).IsSuccess);
    }
    [Fact]
    public void E011_MaximumReductionDoesNotReviveOrAddDamageFailures()
    {
        var sheet = Fixture(con: 320) with { CurrentHp = 550 }; sheet = sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } }; Assert.Equal(1000, SheetRules.HpMaximum(sheet));
        var modifier = new AttributeModifier("temporary-con", AttributeKind.Constitution, ModifierLayer.Temporary, ModifierOperation.Add, -200);
        var changed = SheetRules.Change(sheet, new(SheetAction.AddModifier, Modifier: modifier, Reason: "Fixture de teto"), true, [], null); Assert.True(changed.IsSuccess, changed.Error); sheet = changed.Value!;
        Assert.Equal(400, SheetRules.HpMaximum(sheet)); Assert.Equal(0, sheet.CurrentHp); Assert.Equal(LifeState.Dying, sheet.Resources!.Health!.Life); Assert.Equal(0, sheet.Resources.Health.DeathFailures);
        sheet = SheetRules.Change(sheet, new(SheetAction.ExpireModifier, ModifierId: modifier.Id), true, [], null).Value!;
        Assert.Equal(1000, SheetRules.HpMaximum(sheet)); Assert.Equal(0, sheet.CurrentHp); Assert.Equal(LifeState.Dying, sheet.Resources!.Health!.Life); Assert.Empty(sheet.Resources.Health.Parcels!); Assert.Equal(450, sheet.Resources.Health.UnattributedDeficit);
    }
    [Fact]
    public void E012_LongRestRestoresOnlyExplicitCountersNeverHpOrInjuries()
    {
        var sheet = Fixture(); sheet = sheet with
        {
            Resources = sheet.Resources! with
            {
                Counters = [new("ascension", "Contador sintético", 0, 3, RechargeKind.Short), new("expansion", "Contador sintético", 4, 99, RechargeKind.Long, CounterReset.Zero)],
                Health = sheet.Resources.Health! with { Injuries = [new("arm", "braço", "amputado"), new("brain", "cérebro", "lesão", true)] }
            }
        };
        var state = Rest(Campaign(sheet), 28800, eligibility: RestEligibility.Long); var after = Sheet(state); Assert.Equal(23, after.CurrentHp); Assert.Equal(2, after.Resources!.Health!.Injuries!.Length);
        Assert.Equal(3, after.Resources.Counters![0].Value); Assert.Equal(0, after.Resources.Counters[1].Value);
    }
    private static SheetState AscensionFixture(int? spent) => Fixture() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Coexistence, "RESERVED_REST_FIXTURE"),
        AscensionUsage = spent is { } rounds ? new(rounds) : null
    };

    [Fact]
    public void ApprovedRestResetsOnlyKnownAscensionUsage()
    {
        foreach (var eligibility in new[] { RestEligibility.Short, RestEligibility.Long, RestEligibility.None })
        {
            var original = AscensionFixture(5);
            var state = Rest(Campaign(original), 28800, eligibility: eligibility);
            var after = Sheet(state);
            Assert.Equal(eligibility == RestEligibility.None ? 5 : 0, after.AscensionUsage!.SpentRounds);
            Assert.Equal(23, after.CurrentHp);
            Assert.Equal(original.RacialIdentity, after.RacialIdentity);
            Assert.Equal(5, original.AscensionUsage!.SpentRounds);
        }
        Assert.Null(Sheet(Rest(Campaign(AscensionFixture(null)), 3600, eligibility: RestEligibility.Short)).AscensionUsage);
    }

    [Fact]
    public void RestEndsConventionalAscensionBeforeInterruptionWithoutRestoringUses()
    {
        var original = AscensionFixture(4) with { ConventionalAscensionActive = true };
        var state = Apply(Campaign(original), new(ResourceAction.RegisterTimedEffect,
            Effect: new("choice", Character, TimedEffectKind.Decision, 1800, Source: "Fixture"), Reason: "Fixture"));
        state = Rest(state, 3600, eligibility: RestEligibility.Short);
        Assert.Equal(RestStatus.Paused, state.Timeline!.Rests!.Single().Status);
        Assert.False(Sheet(state).ConventionalAscensionActive);
        Assert.Equal(4, Sheet(state).AscensionUsage!.SpentRounds);
        Assert.True(original.ConventionalAscensionActive);
        var cancelled = Apply(state, new(ResourceAction.CancelRest, RestId: state.Timeline.ActiveRestId, Reason: "Fixture"));
        Assert.False(Sheet(cancelled).ConventionalAscensionActive);
        Assert.Equal(4, Sheet(cancelled).AscensionUsage!.SpentRounds);

        var resolved = Apply(state, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Fixture"));
        // Forma reativada durante a interrupção, apenas como fixture.
        resolved = resolved with { Characters = resolved.Characters.Select(c => c with { Sheet = c.Sheet! with { ConventionalAscensionActive = true } }).ToList() };
        var resumed = Apply(resolved, new(ResourceAction.ContinueRest, RestId: state.Timeline.ActiveRestId, Reason: "Fixture"));
        Assert.False(Sheet(resumed).ConventionalAscensionActive);
        Assert.Equal(4, Sheet(resumed).AscensionUsage!.SpentRounds);

        var assimilated = AscensionFixture(null) with { RacialIdentity = original.RacialIdentity! with { Stage = HybridStage.Assimilation } };
        var after = Sheet(Rest(Campaign(assimilated), 3600, eligibility: RestEligibility.Short));
        Assert.Equal(assimilated.RacialIdentity, after.RacialIdentity);
        Assert.Null(after.ConventionalAscensionActive);
        Assert.Equal(AscensionBudgetKind.Unlimited, AscensionBudgetRules.Describe(after).Kind);
    }

    [Fact]
    public void LateRestApprovalResetsAllUsageWithoutEndingLaterAscension()
    {
        var state = Rest(Campaign(AscensionFixture(2)), 3600, eligibility: RestEligibility.Undecided);
        var restId = state.Timeline!.Rests!.Single().Id;
        // Fixture de uso posterior: ainda não existe comando de ativação ou relógio racial.
        var current = Sheet(state) with { AscensionUsage = new(4), ConventionalAscensionActive = true };
        state = state with { Characters = state.Characters.Select(c => c with { Sheet = current }).ToList() };
        var approval = new ResourceChange(ResourceAction.ApproveRestUses, RestId: restId,
            Approvals: [new(Character, RestEligibility.Short, "Fixture")], Reason: "Fixture");
        var after = Apply(state, approval);
        Assert.Equal(current with { AscensionUsage = new(0) }, Sheet(after) with { Resources = current.Resources, Talents = current.Talents });
        Assert.True(Sheet(after).ConventionalAscensionActive);
        Assert.Equal(4, Sheet(state).AscensionUsage!.SpentRounds);
        Assert.False(ResourceEngine.Apply(after, Guid.NewGuid(), null, approval).IsSuccess);
    }

    [Fact]
    public void GroupRestRequiresIndividualApprovalAndRejectsRepeatedApproval()
    {
        var state = Campaign(AscensionFixture(3), AscensionFixture(5));
        var request = new RestRequest(3600,
        [
            new(Character, [new(0, 3600, ActivityKind.Sleep)], Eligibility: RestEligibility.Short, ApprovalReason: "Fixture"),
            new(Second, [new(0, 3600, ActivityKind.Sleep)])
        ]);
        state = Apply(state, new(ResourceAction.Rest, Rest: request, Reason: "Fixture"));
        Assert.Equal(0, Sheet(state).AscensionUsage!.SpentRounds);
        Assert.Equal(5, Sheet(state, Second).AscensionUsage!.SpentRounds);
        Assert.Equal(3600, state.Timeline!.Seconds);
        var approval = new ResourceChange(ResourceAction.ApproveRestUses, RestId: state.Timeline.Rests!.Single().Id,
            Approvals: [new(Second, RestEligibility.Short, "Fixture")], Reason: "Fixture");
        state = Apply(state, approval);
        Assert.Equal(0, Sheet(state, Second).AscensionUsage!.SpentRounds);
        Assert.Equal(3600, state.Timeline!.Seconds);
        Assert.False(ResourceEngine.Apply(state, Guid.NewGuid(), null, approval).IsSuccess);
    }

    [Fact]
    public void InterruptedRestDoesNotRestoreAscensionBeforeApproval()
    {
        var state = Apply(Campaign(AscensionFixture(4)), new(ResourceAction.RegisterTimedEffect,
            Effect: new("choice", Character, TimedEffectKind.Decision, 1800, Source: "Fixture"), Reason: "Fixture"));
        state = Rest(state, 3600, eligibility: RestEligibility.Short);
        Assert.Equal(RestStatus.Paused, state.Timeline!.Rests!.Single().Status);
        Assert.Equal(4, Sheet(state).AscensionUsage!.SpentRounds);
        var restId = state.Timeline.ActiveRestId;
        state = Apply(state, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Fixture"));
        state = Apply(state, new(ResourceAction.ContinueRest, RestId: restId, Reason: "Fixture"));
        Assert.Equal(4, Sheet(state).AscensionUsage!.SpentRounds);
        state = Apply(state, new(ResourceAction.ApproveRestUses, RestId: restId,
            Approvals: [new(Character, RestEligibility.Short, "Fixture")], Reason: "Fixture"));
        Assert.Equal(0, Sheet(state).AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void E013_MaintenanceExpiresBeforeEqualTimestampAndNeverChargesLater()
    {
        var sheet = Fixture(balance: 1000); var upkeep = Policy(10, "upkeep") with { Maintenance = true }; sheet = sheet with { Resources = sheet.Resources! with { Policies = [upkeep] } }; var state = Campaign(sheet);
        state = Apply(state, new(ResourceAction.RegisterTimedEffect, Effect: new("effect", Character, TimedEffectKind.Maintenance, 3600, 600, 600, upkeep.Id, Source: "fixture"), Reason: "Fixture"));
        state = Rest(state, 28800, [new(0, 28800, ActivityKind.Combat)]); Assert.Equal(950, Sheet(state).CurrentEnergy); Assert.Empty(state.Timeline!.Effects!); Assert.Equal(0, Sheet(state).Resources!.Overload);
    }
    [Fact]
    public void DangerousBoundaryPausesPersistsAndContinuesWithoutDoubleRecovery()
    {
        var sheet = Fixture(); sheet = sheet with { Resources = sheet.Resources! with { Counters = [new("charges", "Reservado", 0, 2, RechargeKind.Long)] } };
        var state = Apply(Campaign(sheet), new(ResourceAction.RegisterTimedEffect, Effect: new("choice", Character, TimedEffectKind.Decision, 3600, Source: "PRIVATE_EFFECT"), Reason: "Fixture"));
        state = Rest(state, 28800, eligibility: RestEligibility.Long); Assert.Equal(3600, state.Timeline!.Seconds); Assert.Equal(125, Sheet(state).CurrentEnergy); Assert.Equal(RestStatus.Paused, state.Timeline.Rests!.Single().Status);
        Assert.Equal(0, Sheet(state).Resources!.Counters!.Single().Value); var restId = state.Timeline.ActiveRestId;
        state = Apply(state, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Decisão explícita")); state = Apply(state, new(ResourceAction.ContinueRest, RestId: restId, Reason: "Retomar"));
        Assert.Equal(28800, state.Timeline!.Seconds); Assert.Equal(1000, Sheet(state).CurrentEnergy); Assert.True(state.Timeline.Rests!.Single().Results.Single().UsesPending);
        state = Apply(state, new(ResourceAction.ApproveRestUses, RestId: restId, Approvals: [new(Character, RestEligibility.Long, "Mestre autorizou após interrupção")], Reason: "P05 explícita"));
        Assert.Equal(2, Sheet(state).Resources!.Counters!.Single().Value);
        Assert.False(ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.ApproveRestUses, RestId: restId, Approvals: [new(Character, RestEligibility.Long, "Duplicado")], Reason: "Teste")).IsSuccess);
    }
    [Fact]
    public void DamageLedgerOverkillRestrictionsAndExplicitHealingOrder()
    {
        var sheet = Fixture() with { CurrentHp = 70 }; sheet = sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } };
        sheet = HealthRules.Apply(sheet, new(HealthAction.Damage, 20, HealthParcelKind.Conventional, "Fonte convencional"), "normal", 0).Value!;
        sheet = HealthRules.Apply(sheet, new(HealthAction.Damage, 10, HealthParcelKind.Solar, "PRIVATE_SOLAR_SOURCE"), "solar", 0).Value!;
        Assert.Equal("healing_restricted", HealthRules.Apply(sheet, new(HealthAction.Heal, 10, Method: HealingMethod.Regeneration, ParcelIds: ["solar"]), "heal", 0).Error);
        sheet = HealthRules.Apply(sheet, new(HealthAction.Heal, 50, Method: HealingMethod.Regeneration, ParcelIds: ["normal"]), "heal", 0).Value!;
        Assert.Equal(60, sheet.CurrentHp); Assert.Equal(10, sheet.Resources!.Health!.Parcels!.Single(p => p.Id == "solar").Remaining);
        sheet = HealthRules.Damage(sheet, new(HealthAction.Damage, 1000, Origin: "Excesso sintético"), "overkill", 0).Value!;
        Assert.Equal(60, sheet.Resources!.Health!.Parcels!.Single(p => p.Id == "overkill").Applied); Assert.Equal(LifeState.Dying, sheet.Resources.Health.Life);
        sheet = HealthRules.Apply(sheet, new(HealthAction.MarkDead), "dead", 0).Value!;
        Assert.Equal("dead_no_revival", HealthRules.Apply(sheet, new(HealthAction.Heal, 60, ParcelIds: ["overkill"]), "revive", 0).Error);
    }
    [Fact]
    public void OverloadOnlyDecaysByGlobalRoundsAndPassiveWindowNeedsGmConfirmation()
    {
        var sheet = Fixture(100000, 1000); sheet = sheet with { Resources = sheet.Resources! with { Policies = [Policy(10, surcharge: true)] } };
        var state = Apply(Campaign(sheet), new(ResourceAction.OpenPassiveWindow, Reason: "Mestre confirmou janela")); state = Apply(state, new(ResourceAction.AllocatePassive, Passive: [new(AttributeKind.Strength, 5)]));
        Assert.Equal(15, SheetRules.Derive(Sheet(state)).Value![0].Effective); state = Apply(state, new(ResourceAction.Pay, PolicyIds: ["fixture"])); Assert.Equal(1, EnergyRules.OverloadFor(Sheet(state).Resources!, Policy(10)));
        Assert.False(ResourceEngine.Apply(state, Guid.NewGuid(), Character, new(ResourceAction.AllocatePassive, Passive: [])).IsSuccess);
        state = Apply(state, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Rodada global")); Assert.Equal(1, EnergyRules.OverloadFor(Sheet(state).Resources!, Policy(10)));
        state = Apply(state, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Rodada global sem uso")); Assert.Equal(0, EnergyRules.OverloadFor(Sheet(state).Resources!, Policy(10)));
    }
    [Fact]
    public void CeilingChangesNeverFillEnergyAndFractionalExcessIsDiscarded()
    {
        var sheet = Fixture(balance: 900);
        var raised = sheet with { Secrets = sheet.Secrets with { EnergyStock = 20000 } };
        raised = EnergyRules.Reconcile(sheet, raised, false).Value!; Assert.Equal(900, raised.CurrentEnergy);
        var lowered = raised with { Secrets = raised.Secrets with { EnergyStock = 1000 } };
        lowered = EnergyRules.Reconcile(raised, lowered, false).Value!; Assert.Equal(100, lowered.CurrentEnergy);
        var fractional = Rest(Campaign(Fixture(balance: 999.5m)), 60);
        Assert.Equal(1000, Sheet(fractional).CurrentEnergy); Assert.Equal(0, Sheet(fractional).Resources!.RecoveryRemainder);
    }
    [Fact]
    public void AmbientRequiresApprovalAndDoesNotSpendOrRefundOwnStock()
    {
        var sheet = Fixture(); var policy = Policy(40) with { Origin = EnergyOrigin.Ambient };
        Assert.Equal("ambient_payment_requires_approval", EnergyRules.Pay(sheet, [policy], false, 0).Error);
        var result = EnergyRules.Pay(sheet, [policy with { AmbientApproved = true }], false, 0);
        Assert.True(result.IsSuccess); Assert.Equal(40, result.Value!.AmbientCost); Assert.Equal(0, result.Value.Sheet.CurrentEnergy); Assert.Equal(0, result.Value.Sheet.Resources!.Overload);
        Assert.False(EnergyRules.ValidatePolicy(policy with { EcoEligible = true }).IsSuccess);
    }
    [Fact]
    public void ChronologicalFrontierIsAtomicAndMaintenancePinsApprovedPolicy()
    {
        var sheet = Fixture(balance: 100); var old = Policy(10, "upkeep") with { Maintenance = true };
        sheet = sheet with { Resources = sheet.Resources! with { Policies = [old] } };
        var state = Apply(Campaign(sheet), new(ResourceAction.RegisterTimedEffect, Effect: new("a-upkeep", Character, TimedEffectKind.Maintenance, 30, 10, 10, old.Id, Source: "Fixture"), Reason: "Fixture"));
        state = Apply(state, new(ResourceAction.Configure, Configuration: new(ControlOverride: 1, Policies: [old with { Version = "test-2", ReferenceCost = 90 }]), Reason: "Fixture"));
        state = Apply(state, new(ResourceAction.RegisterTimedEffect, Effect: new("z-choice", Character, TimedEffectKind.Decision, 10, Source: "Fixture"), Reason: "Fixture"));
        state = Apply(state, new(ResourceAction.AdvanceTime, Seconds: 20, Reason: "Fixture"));
        Assert.Equal(10, state.Timeline!.Seconds); Assert.Equal(100, Sheet(state).CurrentEnergy); Assert.Equal("z-choice", state.Timeline.Decision!.EffectId);
        state = Apply(state, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Fixture"));
        state = Apply(state, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture"));
        Assert.Equal(80, Sheet(state).CurrentEnergy); Assert.Equal(0, Sheet(state).Resources!.Overload);
    }
}
