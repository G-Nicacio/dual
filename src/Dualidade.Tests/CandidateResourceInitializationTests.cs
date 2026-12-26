using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateResourceInitializationTests
{
    [Fact]
    public void NewCandidateStartsWithFullHpAndAccessibleEnergyOnly()
    {
        var preview = Value(Initialize(Skills()));
        var energy = Assert.IsType<EnergyDerived>(preview.Energy);
        Assert.Equal(preview.HpMaximum, preview.CurrentHp);
        Assert.Equal(10_000m, energy.Stock);
        Assert.Equal(500m, energy.Protected);
        Assert.Equal(energy.Reserve, preview.CurrentEnergy);
        Assert.True(energy.Reserve < energy.Stock);
        Assert.Equal(1, preview.ControlCategory);
        Assert.Equal(.5m, preview.Control);
        Assert.Equal(LifeState.Alive, preview.InitialState.Health!.Life);
        Assert.Null(preview.InitialState.Counters);
    }

    [Fact]
    public void ManipulationPurchaseAndLegitimateBonusAffectTheRealReserve()
    {
        var lower = Value(Initialize(Skills(manipulation: 0)));
        var higher = Value(Initialize(Skills(manipulation: 10, bonus: 2)));
        Assert.Equal(1_200m, higher.Energy!.Reserve - lower.Energy!.Reserve);
        Assert.Equal(higher.Energy.Reserve, higher.CurrentEnergy);
        Assert.Equal(lower.HpMaximum, higher.HpMaximum);
    }

    [Fact]
    public void WillAndConstitutionAreRecalculatedFromLegitimateInvestments()
    {
        var basePreview = Value(Initialize(Skills()));
        var preferences = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Will] = new(Fixed: 70) };
        var will = Value(Initialize(Skills(preferences: preferences)));
        preferences = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Constitution] = new(Fixed: 70) };
        var con = Value(Initialize(Skills(preferences: preferences)));
        Assert.True(will.Energy!.Reserve > basePreview.Energy!.Reserve);
        Assert.True(con.Energy!.Limit > basePreview.Energy.Limit);
        Assert.True(con.HpMaximum > basePreview.HpMaximum);
    }

    [Fact]
    public void DeficitsKeepProvenanceWithoutInventingAnatomicalDamageOrEvents()
    {
        var preview = Value(Initialize(Skills(), new(new(5, "author state"), new(10, "recipe state"))));
        Assert.Equal(5m, preview.HpMaximum - preview.CurrentHp);
        Assert.Equal(10m, preview.Energy!.Reserve - preview.CurrentEnergy);
        Assert.Equal("author state", preview.HpSource);
        Assert.Equal("recipe state", preview.EnergySource);
        Assert.Empty(preview.Injuries);
        Assert.Empty(preview.InitialState.Health!.Parcels!);
        Assert.Equal(5m, preview.InitialState.Health.UnattributedDeficit);
        Assert.Equal("initial_hp_deficit_exceeds_maximum", Initialize(Skills(), new(new(1000, "fixture"))).Error);
    }

    [Theory]
    [InlineData(20.5, 18.5)]
    [InlineData(20.25, 18.25)]
    [InlineData(20.75, 18.75)]
    public void AFractionalReserveIsFullAtOneHundredPercentAndRoundingNeverPassesIt(decimal stock, decimal reserve)
    {
        CandidateResourcePreview At(decimal percent) => Value(Initialize(Skills(stock, bonus: 100), new(EnergyShare: new(percent, "recipe state"))));
        var full = At(100);
        Assert.Equal((reserve, reserve), (full.Energy!.Reserve, full.CurrentEnergy));
        Assert.Equal(Math.Min(reserve, decimal.Round(reserve * .99m, 0, MidpointRounding.AwayFromZero)), At(99).CurrentEnergy);
        Assert.Equal(0, At(0).CurrentEnergy);
    }

    [Fact]
    public void ConditionsCountersAndPassivePreferencesAreVerifiedAndRemainInactive()
    {
        var evidence = new VerifiedInitialResources("npc", "verified start", 3,
            Conditions: [new("condition", "fatigue", "author")],
            Counters: [new("counter", "fixture counter", 1, 2, RechargeKind.Long)],
            PassivePreference: [new(AttributeKind.Strength, 1)]);
        var preview = Value(Initialize(Skills(), evidence: evidence));
        Assert.Equal(.95m, preview.Control);
        Assert.Equal("verified start", preview.ControlSource);
        Assert.Single(preview.Conditions);
        Assert.Equal(1, Assert.Single(preview.InitialState.Counters!).Value);
        Assert.Single(preview.PassivePreference);
        Assert.Empty(preview.InitialState.Passive!);
        Assert.Null(preview.InitialState.PassiveWindowRound);
        Assert.Null(preview.InitialState.Health!.Trwanie);
        Assert.Null(preview.InitialState.Arsenal);
        Assert.Null(preview.InitialState.RacialEffects);
        Assert.Equal("invalid_initial_counters", Initialize(Skills(), evidence: evidence with
        {
            Counters = [new("invalid", "invalid", 3, 2, RechargeKind.Long)]
        }).Error);
    }

    [Fact]
    public void UnknownLegacyResourcesAndUnavailableEnergyAreNotInterpretedAsZero()
    {
        var existing = SheetRules.Create() with { CurrentHp = 17, CurrentEnergy = 8 };
        var observed = CandidateResourceInitialization.ObserveExisting(existing);
        Assert.Equal(17m, observed.CurrentHp);
        Assert.Equal(8m, observed.CurrentEnergy);
        Assert.Null(observed.EnergyStock);
        Assert.Null(observed.Counters);
        Assert.Null(observed.Life);
        Assert.Null(existing.Resources);
        var preview = Value(Initialize(Skills(stock: null)));
        Assert.Null(preview.Energy);
        Assert.Null(preview.CurrentEnergy);
        Assert.Equal(.5m, preview.Control);
        Assert.Equal("initial_energy_stock_required", Initialize(Skills(stock: null), new(EnergyDeficit: new(1, "fixture"))).Error);
    }

    [Fact]
    public void InjuryDrawRequiresAnAuthorizedPoolAndAnExplicitRecipe()
    {
        var injury = new VerifiedInitialInjury(new("limb", "arm", "fixture injury"), "author record");
        var evidence = new VerifiedInitialResources("npc", "author", InjuryPool: [injury]);
        Assert.Empty(Value(Initialize(Skills(), evidence: evidence)).Injuries);
        var recipe = new CandidateResourceRecipe(InjuryDraw: [new("limb", 1), new(null, 0)]);
        Assert.Equal("initial_injury_draw_unverified", Initialize(Skills(), recipe).Error);
        var first = Value(Initialize(Skills(), recipe, evidence));
        var second = Value(Initialize(Skills(), recipe, evidence));
        Assert.Equal(injury, Assert.Single(first.Injuries));
        Assert.Equal(first.Injuries, second.Injuries);
        Assert.Equal(first.HpMaximum, first.CurrentHp);
        Assert.Equal("invalid_initial_injury_choice", Initialize(Skills(),
            new(InjuryDraw: [new("unknown", 1)]), evidence).Error);
    }

    [Fact]
    public void LegitimateAssimilationStaysPermanentWithoutCreatingAscensionOrEffects()
    {
        var candidate = new CandidateIdentityRequest("npc", RacialOrigin.Hybrid, CharacterClass.Martial, 1,
            Nature: RacialEnergyNature.Demonic, Stage: HybridStage.Assimilation);
        var authority = new VerifiedCandidateIdentity("npc", RacialOrigin.Hybrid, "author fixture",
            HybridStage: new(new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "author")));
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(candidate, new(1, FixedEnergyStock: 100),
            CandidateAttributeGenerationTests.Seed(), "recipe", 0, identityEvidence: authority));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        var preview = Value(Initialize(skills));
        Assert.True(preview.PermanentAssimilation);
        Assert.Equal(RacialForm.AssimilatedDemonic, skills.Attributes.Identity.RacialAccess.Form);
        Assert.Null(preview.InitialState.AmbientIsolation);
        Assert.Null(preview.InitialState.Arsenal);
    }

    private static CandidateSkills Skills(decimal? stock = 10_000, int manipulation = 0, int bonus = 0,
        IReadOnlyDictionary<AttributeKind, AttributePreference>? preferences = null)
    {
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1, FixedEnergyStock: stock,
            Attributes: preferences)));
        var recipe = new CandidateSkillRecipe(new Dictionary<string, SkillPreference> { ["manipulation"] = new(Fixed: manipulation) });
        var evidence = new VerifiedCandidateSkills("npc", Bonuses: new Dictionary<string, VerifiedSkillBonus>
        {
            ["manipulation"] = new(bonus, "fixture manipulation")
        });
        return CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(recipe, evidence, attributes));
    }

    private static Result<CandidateResourcePreview> Initialize(CandidateSkills build, CandidateResourceRecipe? recipe = null,
        VerifiedInitialResources? evidence = null) => CandidateResourceInitialization.Initialize(build, recipe ?? new(),
            CandidateAttributeGenerationTests.Seed(), "recipe", 0, evidence);

    private static CandidateResourcePreview Value(Result<CandidateResourcePreview> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateResourcePreview>(result.Value);
    }
}
