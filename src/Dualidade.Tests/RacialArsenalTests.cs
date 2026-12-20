using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    public static readonly RacialCapabilityKind[] Kinds = Enum.GetValues<RacialCapabilityKind>();
    public static string Id(RacialCapabilityKind kind) => "fixture-racial-" + (int)kind;
    public static DefinitionPin Pin(RacialCapabilityKind kind) => new(Id(kind), "l09-test-1");
    public static decimal Reference(RacialCapabilityKind kind) => kind switch
    {
        RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Hollenschrei => 1500,
        RacialCapabilityKind.Blutspur or RacialCapabilityKind.Rozbicie => 300,
        RacialCapabilityKind.Cisza or RacialCapabilityKind.Przeskok or RacialCapabilityKind.Odbicie => 400,
        RacialCapabilityKind.Kotwica => 250,
        RacialCapabilityKind.Zbrojownia => 500,
        RacialCapabilityKind.Bastion => 800,
        RacialCapabilityKind.Klatka => 2500,
        _ => 0
    };
    public static ManifestationDefinition Definition(RacialCapabilityKind kind) => new(Id(kind), Pin(kind).Version, "Fixture " + kind,
        "Fixture sintética, não cânone", "Parâmetros experimentais; fonte original registrada no inventário L09", ManifestationCategory.Racial,
        new(EntityKind.Character), new([], Eligible: true, Known: true, MasteryId: kind is RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct or RacialCapabilityKind.Zbrojownia ? null : Id(kind)),
        new(kind is RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct ? ActivationKind.Passive : ActivationKind.Active,
            ActionCost: kind is RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct ? "free"
                : kind is RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Przeskok ? "movement"
                : kind is RacialCapabilityKind.Blutspur or RacialCapabilityKind.Cisza ? "bonus"
                : kind is RacialCapabilityKind.Kotwica or RacialCapabilityKind.Bastion or RacialCapabilityKind.Hollenschrei or RacialCapabilityKind.Odbicie ? "reaction" : "main"),
        new("self", Resolution: ResolutionKind.Automatic, Racial: new(kind, RequiredRegions: kind == RacialCapabilityKind.Flight ? ["wings"] : null,
            ApprovedDurationSeconds: kind == RacialCapabilityKind.Cisza ? 20 : null, DurationSource: kind == RacialCapabilityKind.Cisza ? "Arbitragem explícita sintética, sem converter turno/rodada" : null,
            Barrier: kind == RacialCapabilityKind.Klatka ? new(new(6, 6, 6), "Geometria sintética aprovada", .1m, false, true, true) : null)),
        new(Unit: "manual"), [], "Fixture L09, originais C43063–46003; não habilita conteúdo", Verified: true, Visibility: AssetVisibility.Controller,
        EnergyPolicyIds: Reference(kind) > 0 ? [Id(kind) + "-pay"] : [], MaintenancePolicyIds: kind == RacialCapabilityKind.Klatka ? [Id(kind) + "-upkeep"] : []);

    public static CampaignState Ready(RacialOrigin origin = RacialOrigin.PureGoddess, int rank = 5, bool map = false)
    {
        var sheet = Sheet(320) with { RacialIdentity = new(origin, origin == RacialOrigin.PureDemon ? RacialEnergyNature.Demonic : RacialEnergyNature.Divine, null, "Fixture"), CurrentEnergy = 9000 };
        sheet = sheet with
        {
            Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 100 } : a).ToArray(),
            Masteries = Kinds.Select(k => new MasteryProgress(Id(k), rank, 0)).ToArray(),
            Resources = sheet.Resources! with
            {
                ControlLevel = 2,
                Policies = Kinds.Where(k => Reference(k) > 0).Select(k => new EnergyPolicy(Id(k) + "-pay", "Fixture", "1", EnergyCategory.Conventional,
                Reference(k), KnownToController: true, Source: "Fixture", ManifestationId: Id(k))).Append(new(Id(RacialCapabilityKind.Klatka) + "-upkeep", "Fixture", "1", EnergyCategory.Conventional, 300,
                    KnownToController: true, Maintenance: true, SurchargeApplies: false, Source: "Fixture", ManifestationId: Id(RacialCapabilityKind.Klatka))).ToArray()
            }
        };
        var state = Setup(sheet, Sheet(320), pa: Profile(A, Attack(bonus: 30)), pb: Profile(B, Attack(bonus: 30), x: 10));
        var e = Encounter(state); var definitions = Kinds.Select(Definition).ToArray();
        state = state with
        {
            Assets = state.Assets! with { Catalog = new(Manifestations: definitions), Scopes = [new(e.ScopeId!, 0, null, definitions.Select(d => new DefinitionPin(d.Id, d.Version)).ToArray())] },
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with
                { Profile = p.Profile with { RacialCapabilities = definitions.Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() }, Anatomy = [new("wings", "Asas sintéticas")] } : p).ToArray() }]
        };
        if (!map) return state;
        var definition = new MapDefinition("racial-map", "1", "Mapa sintético", "Fixture", new(new(-20, -20), new(100, 100, 30)), new(1), []);
        state = ArenaRules.Admin(state, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: definition)).Value!;
        return ArenaRules.Admin(state, new(ArenaAction.OpenMap, Reason: "Fixture", MapId: definition.Id, MapVersion: definition.Version,
            EncounterId: e.Id, Profiles: [new(A, new(1, 1, 2), [NavigationMode.Walk], "Fixture", RacialFlight: Pin(RacialCapabilityKind.Flight)), new(B, new(1, 1, 2), [NavigationMode.Walk], "Fixture")])).Value!;
    }
    public static CombatChange Use(RacialCapabilityKind kind, RacialCapabilityRequest? request = null, Guid? actor = null) =>
        new(CombatAction.UseRacialCapability, ActorId: actor ?? A, Racial: request ?? new(Pin(kind)), Reason: "Fixture");

    [Theory]
    [InlineData(RacialOrigin.PureDemon, 6)]
    [InlineData(RacialOrigin.PureGoddess, 0)]
    [InlineData(RacialOrigin.Human, 0)]
    public void InstinctIsDerivedOutsideBudgetAndNeverAddsAReaction(RacialOrigin origin, decimal bonus)
    {
        var sheet = Sheet() with { RacialIdentity = new(origin, null, null, "Fixture") };
        var spent = SheetRules.Spent(sheet); var original = JsonSerializer.Serialize(sheet);
        Assert.Equal(bonus, CombatMath.Skill(sheet, "instinct")); Assert.Equal(11 + bonus, CombatMath.Defense(sheet, ArmorKind.None).Passive);
        Assert.Equal(spent, SheetRules.Spent(sheet)); Assert.Equal(original, JsonSerializer.Serialize(sheet));
        var state = Setup(sheet); Assert.Equal(1, Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.ReactionCapacity);
        Assert.Equal(0, SheetRules.Project(sheet, false).Skills.Single(s => s.Id == "instinct").ExternalBonus);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void HybridInstinctDependsOnRealFormAndHasNoAccumulation(bool active, decimal expected)
    {
        var sheet = Sheet() with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Coexistence, "Fixture"),
            ConventionalAscensionActive = active,
            AscensionUsage = new(0)
        };
        Assert.Equal(expected, RacialCapabilityRules.InstinctBonus(sheet)); Assert.Equal(expected, RacialCapabilityRules.InstinctBonus(sheet));
    }

    [Fact]
    public void DoskonaloscPaysBeforeBenefitsAndEndsOnlyItsContributionWithoutRefill()
    {
        var state = Ready(); var before = Character(state, A); var derived = EnergyRules.Derive(before).Value!;
        var stable = JsonSerializer.Serialize(state); var quote = RacialArsenalCommands.Prepare(state, Encounter(state), Use(RacialCapabilityKind.Doskonalosc), Guid.NewGuid());
        Assert.True(quote.IsSuccess, quote.Error); Assert.Equal(stable, JsonSerializer.Serialize(state)); Assert.Equal(1875, quote.Value!.EnergyCost);
        var active = Do(state, Use(RacialCapabilityKind.Doskonalosc)); var changed = Character(active, A); var boosted = EnergyRules.Derive(changed).Value!;
        Assert.Equal(.95m, boosted.Control); Assert.Equal(Numbers.Floor(derived.Limit * 1.5m), boosted.Limit); Assert.Equal(derived.Reserve, boosted.Reserve);
        Assert.Equal(before.CurrentEnergy - 1875, changed.CurrentEnergy); Assert.Equal(0, Encounter(active).Turn!.MovementRemaining);
        Assert.True(Encounter(active).Turn!.MainAvailable); Assert.True(Encounter(active).Turn!.BonusAvailable);
        active = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(active))!;
        var entry = Assert.Single(Character(active, A).Resources!.Arsenal!.Active);
        var ended = Do(active, Use(RacialCapabilityKind.Doskonalosc, new(Pin(RacialCapabilityKind.Doskonalosc), End: true, ActiveId: entry.Id)));
        Assert.Equal(.8m, EnergyRules.Derive(Character(ended, A)).Value!.Control); Assert.Equal(derived.Limit, EnergyRules.Derive(Character(ended, A)).Value!.Limit);
        Assert.Equal(changed.CurrentEnergy, Character(ended, A).CurrentEnergy); Assert.True(Encounter(ended).Turn!.BonusAvailable);
    }

    [Fact]
    public void DoskonaloscCannotFinanceItsActivationWithFutureLimitOrPromoteSpecialZero()
    {
        var state = Ready(); var sheet = Character(state, A);
        state = state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet with { Resources = sheet.Resources! with { LimitAdjustment = -.1m } } } : c).ToList() };
        var snapshot = JsonSerializer.Serialize(state); var result = CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Doskonalosc));
        Assert.False(result.IsSuccess); Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        var artificiallyActive = RacialCapabilityRules.Store(Ready(), A, [new("synthetic", Pin(RacialCapabilityKind.Doskonalosc), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]);
        artificiallyActive = artificiallyActive with { Characters = artificiallyActive.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { ControlLevel = 0 } } } : c).ToList() };
        Assert.Equal(0, EnergyRules.Derive(Character(artificiallyActive, A)).Value!.Control);
    }

    [Fact]
    public void FlightUsesVerticalBudgetAndRevalidatesWingsAndNatureWithoutInventingAFall()
    {
        var state = Ready(map: true); var scene = PerceptionService.Scene(state, Encounter(state));
        var command = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(0, 0, 4), Mode: NavigationMode.Fly);
        var plan = ArenaRules.Plan(state, command, scene); Assert.True(plan.IsSuccess, plan.Error); Assert.Equal(4, plan.Value!.Cost);
        var moved = SpatialExecution.Apply(state, Guid.NewGuid(), command with { PlanFingerprint = plan.Value.Fingerprint }, plan.Value, "fixture"); Assert.True(moved.IsSuccess, moved.Error);
        Assert.Equal(new Position3(0, 0, 4), Encounter(moved.Value!).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        Assert.Equal(4, Encounter(moved.Value!).Turn!.MovementSpent); Assert.Equal(9000, Character(moved.Value!, A).CurrentEnergy);
        var e = Encounter(state); var lost = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Anatomy = [new("wings", "Asas", false)] } : p).ToArray() }] };
        Assert.False(ArenaRules.Plan(lost, command, PerceptionService.Scene(lost, Encounter(lost))).IsSuccess);
    }

    [Fact]
    public void PrzeskokHasAtomicCostDestinationAndNoOpportunityOrTerrainCharge()
    {
        var state = Ready(map: true); var use = Use(RacialCapabilityKind.Przeskok, new(Pin(RacialCapabilityKind.Przeskok), Destination: new(18, 0)));
        var moved = Do(state, use); Assert.Equal(new Position3(18), Encounter(moved).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        Assert.Equal(8500, Character(moved, A).CurrentEnergy); Assert.Null(Encounter(moved).Pending); Assert.Equal(0, Encounter(moved).Turn!.MovementRemaining);
        var invalid = Use(RacialCapabilityKind.Przeskok, new(Pin(RacialCapabilityKind.Przeskok), Destination: new(10, 0)));
        var original = JsonSerializer.Serialize(state); Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), invalid).IsSuccess); Assert.Equal(original, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void CommonManualManifestationCannotBypassRacialActionAndPayment()
    {
        var state = Ready(); var stable = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.RecordManifestation, Id: "forged", CharacterId: A,
            DefinitionId: Id(RacialCapabilityKind.Doskonalosc), DefinitionVersion: Pin(RacialCapabilityKind.Doskonalosc).Version, ScopeId: Encounter(state).ScopeId, Reason: "Fixture"));
        Assert.Equal("racial_executor_required", result.Error); Assert.Equal(stable, JsonSerializer.Serialize(state));
    }
}
