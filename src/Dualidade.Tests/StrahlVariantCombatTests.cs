using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed partial class StrahlVariantCombatTests
{
    internal static readonly DefinitionPin Pin = new("fixture-strahl-variant", "test-1");
    internal const string Cost = "fixture-variant-cost";
    internal static ManifestationDefinition Variant(StrahlVariantKind kind) => Definition with
    {
        Id = Pin.Id,
        EnergyPolicyIds = [Cost],
        Targeting = Definition.Targeting with
        {
            StrahlVariant = kind,
            LineOfEffect = true,
            Area = kind == StrahlVariantKind.Vernichtungsstrahl ? "cylinder" : "",
            Targets = kind == StrahlVariantKind.Vernichtungsstrahl ? "multiple" : "one"
        },
        Effects = [Definition.Effects[0] with { Amount = kind == StrahlVariantKind.Vernichtungsstrahl ? 1200 : 600 }]
    };
    private static CampaignState Fixture(StrahlVariantKind kind = StrahlVariantKind.Lebensraubstrahl, CombatProfile? defender = null)
    {
        var s = Ready(1000, 4000, defender ?? Profile(B, x: 5));
        s = WithCaster(s, sheet => sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 1000000 },
            CurrentEnergy = 30000,
            Resources = sheet.Resources! with
            {
                Policies = [.. sheet.Resources!.Policies!, new(Cost, "Variante fixture", "test-1", EnergyCategory.Strahl,
                    kind == StrahlVariantKind.Vernichtungsstrahl ? 10000 : 6500, IgnoreLimit: true, Source: "Fixture", ManifestationId: Pin.Id)]
            }
        });
        return s with
        {
            Assets = s.Assets! with
            {
                Catalog = new(Manifestations: [Definition, Variant(kind)]),
                Scopes = s.Assets!.Scopes!.Select(scope => scope with { Pins = [.. scope.Pins, Pin] }).ToArray()
            }
        };
    }
    private static CampaignState Wound(CampaignState s, HealingRestriction restriction = HealingRestriction.None) => WithCaster(s, sheet =>
        HealthRules.Damage(sheet, new(HealthAction.Damage, 400, Origin: "Fixture", Restrictions: restriction), "wound", 0).Value!);
    private static Result<CampaignState> FireDrain(CampaignState s, int natural, string[]? parcels = null, bool amplified = false) =>
        StrahlVariantCombatRules.Resolve(s, s.Revision, Guid.NewGuid(), Encounter(s).Id, A, Pin, B, null,
            new Dictionary<Guid, DefenseChoice> { [B] = DefenseChoice.None }, amplified, parcels, [new(20, natural)]);
    private static Result<CampaignState> FireArea(CampaignState s, Dictionary<Guid, DefenseChoice> defenses, int[] rolls, Position3? aim = null) =>
        StrahlVariantCombatRules.Resolve(s, s.Revision, Guid.NewGuid(), Encounter(s).Id, A, Pin, null, aim ?? new(61, 5, .5m), defenses,
            physical: rolls.Select(n => new DiceRoll(20, n)).ToArray());

    [Theory]
    [InlineData(15, 1000, 300, 400)]
    [InlineData(20, 1000, 400, 100)]
    [InlineData(15, 101, 50, 0)]
    [InlineData(1, 1000, 0, 1000)]
    public void DrainUsesRealImpactAndDoesNotRefundMiss(int natural, decimal hp, decimal restored, decimal targetRemaining)
    {
        var s = Wound(Fixture());
        s = s with
        {
            Characters = s.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with
                { CurrentHp = hp, Resources = c.Sheet!.Resources! with { Health = HealthRules.Initialize(c.Sheet! with { CurrentHp = hp }) } }
            } : c).ToList()
        };
        var original = JsonSerializer.Serialize(s); var cursor = Encounter(s).RandomCursor;
        var result = FireDrain(s, natural, ["wound"]); Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        Assert.Equal(600 + restored, Character(next, A).CurrentHp); Assert.Equal(targetRemaining, Character(next, B).CurrentHp);
        Assert.Equal(21875, Character(next, A).CurrentEnergy); Assert.False(Encounter(next).Turn!.MainAvailable);
        Assert.Equal(cursor + 1, Encounter(next).RandomCursor);
        var shot = Assert.Single(Encounter(next).Events!, e => e.Kind == "attack");
        Assert.False(shot.Echo); Assert.Null(shot.EchoDie);
        Assert.True(Assert.Single(Encounter(next).Events!, e => e.Kind == "strahl_energy_committed").Sequence < shot.Sequence);
        if (restored > 0) Assert.True(shot.Sequence < Assert.Single(Encounter(next).Events!, e => e.Kind == "strahl_drain_settled").Sequence);
        Assert.Equal(original, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void DrainHonorsResistanceRestrictionsAndAllocationFailureIsAtomic()
    {
        var s = Wound(Fixture(defender: Profile(B, x: 5) with { Traits = [new(DamageType.Cursed, Resistant: true)] }));
        var before = JsonSerializer.Serialize(s);
        Assert.Equal("healing_allocation_required", FireDrain(s, 15).Error);
        Assert.Equal("healing_allocation_required", FireDrain(s, 15, ["forged"]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var next = FireDrain(s, 15, ["wound"]).Value!;
        Assert.Equal(750, Character(next, A).CurrentHp); Assert.Equal(700, Character(next, B).CurrentHp);
        var restricted = FireDrain(Wound(Fixture(), HealingRestriction.NoCure), 15);
        Assert.True(restricted.IsSuccess, restricted.Error); Assert.Equal(600, Character(restricted.Value!, A).CurrentHp);
    }

    [Fact]
    public void CylinderIncludesBodyNotCentreAndUsesFlatCaps()
    {
        var side = Guid.NewGuid(); var tangent = Guid.NewGuid(); var outside = Guid.NewGuid(); var behind = Guid.NewGuid();
        var cap = Guid.NewGuid(); var beyond = Guid.NewGuid();
        var scene = new SpatialScene(new(new(-100, -100, -100), new(100, 100, 100)), new(.5m), [],
            [new(A, new(0), new(1, 1, 2), "ally"), new(side, new(10, 3.4m), new(1, 1, 2), "ally"),
                new(tangent, new(20, 3.5m), new(1, 1, 2), null), new(outside, new(10, 3.6m), new(1, 1, 2), null),
                new(behind, new(-1), new(1, 1, 2), null), new(cap, new(60.5m), new(1, 1, 2), null),
                new(beyond, new(61), new(1, 1, 2), null)]);
        var selected = StrahlCylinderRules.Targets(scene, A, new(1, 0, 1)); Assert.True(selected.IsSuccess, selected.Error);
        Assert.Equal(new[] { side, tangent, cap }.Order().ToArray(), selected.Value!);
        Assert.Equal("invalid_strahl_direction", StrahlCylinderRules.Targets(scene, A, new(0, 0, 1)).Error);
    }

    [Fact]
    public void CylinderWorksInThreeDimensionsAndRespectsWalls()
    {
        var vertical = new SpatialScene(new(new(-100, -100, -100), new(100, 100, 100)), new(.5m), [],
            [new(A, new(0), new(1, 1, 2), null), new(B, new(0, 0, 10), new(1, 1, 1), null)]);
        Assert.Equal(B, Assert.Single(StrahlCylinderRules.Targets(vertical, A, new(0, 0, 2)).Value!));
        var wall = new SpatialEntity("wall", "Fixture", new(0, 0, 5), new(8, 8, 1));
        Assert.Empty(StrahlCylinderRules.Targets(vertical with { Entities = [wall] }, A, new(0, 0, 2)).Value!);
        var diagonal = vertical with { Tokens = [vertical.Tokens[0], vertical.Tokens[1] with { Position = new(10, 10, 10) }] };
        Assert.Equal(B, Assert.Single(StrahlCylinderRules.Targets(diagonal, A, new(1, 1, 2)).Value!));
    }

    [Fact]
    public void AreaUsesOnePaymentAndIndividualDefensesIncludingAlly()
    {
        var s = Arena(Fixture(StrahlVariantKind.Vernichtungsstrahl), 8);
        var ally = Guid.Parse("00000000-0000-4000-8000-000000000013"); var e = Encounter(s);
        s = s with
        {
            Characters = [.. s.Characters, s.Characters.Single(c => c.Id == B) with { Id = ally, Name = "Aliado" }],
            Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Team = "ally" } } : p),
                new Participant(Profile(ally) with { Position = new(4, 6), Team = "ally" })], Order = [.. e.Order, ally] }],
            Arena = s.Arena! with { Instance = s.Arena.Instance! with { Profiles = [.. s.Arena.Instance.Profiles, new(ally, SpatialTests.Body, [NavigationMode.Walk], "Fixture")] } }
        };
        var before = JsonSerializer.Serialize(s);
        var result = FireArea(s, new() { [B] = DefenseChoice.None, [ally] = DefenseChoice.Block }, [1, 2]);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var attacks = Encounter(next).Events!.Where(evt => evt.Kind == "attack").ToArray();
        Assert.Equal(new Guid?[] { B, ally }, attacks.Select(evt => evt.TargetId));
        Assert.False(attacks[0].Hit); Assert.True(attacks[1].Hit); Assert.True(attacks[1].Damage!.Blocked > 0);
        Assert.Equal(17500, Character(next, A).CurrentEnergy); Assert.False(Encounter(next).Turn!.MainAvailable);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), ally).ReactionsUsed);
        Assert.Equal(1, Assert.Single(Character(next, A).Resources!.ManifestationOverloads!).Accumulations);
        Assert.Single(Encounter(next).Events!, evt => evt.Kind == "strahl_energy_committed");
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void AreaRejectsParryAndForgedTargetsAndAllowsEmptyShot()
    {
        var s = Arena(Fixture(StrahlVariantKind.Vernichtungsstrahl)); var before = JsonSerializer.Serialize(s);
        Assert.Equal("parry_requires_stance", FireArea(s, new() { [B] = DefenseChoice.Parry }, [15]).Error);
        Assert.Equal("invalid_strahl_defenses", FireArea(s, new() { [Guid.NewGuid()] = DefenseChoice.None }, [15]).Error);
        Assert.Equal("invalid_physical_rolls", FireArea(s, new() { [B] = DefenseChoice.None }, [15, 20]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var empty = FireArea(s, new(), [], new(1, 10, .5m)); Assert.True(empty.IsSuccess, empty.Error);
        Assert.Equal(17500, Character(empty.Value!, A).CurrentEnergy); Assert.DoesNotContain(Encounter(empty.Value!).Events!, evt => evt.Kind == "attack");
    }

    [Fact]
    public void RealDrainAmplificationConsumesExactlyOneUseAndNoVital()
    {
        var s = Wound(StrahlSpecializationTests.Talents(Fixture(defender: Profile(B, x: 1.5m)), 15));
        var result = FireDrain(s, 15, ["wound"], true); Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!; var shot = Assert.Single(Encounter(next).Events!, e => e.Kind == "attack");
        Assert.Equal(1350, shot.Damage!.Gross); Assert.Equal(0, Character(next, B).CurrentHp);
        Assert.Equal(1000, Character(next, A).CurrentHp); Assert.Equal(17812, Character(next, A).CurrentEnergy);
        Assert.Equal(1, Character(next, A).Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses);
        Assert.DoesNotContain(Encounter(next).Events!, e => e.Kind == "strahl_vital_settled");
    }

    [Fact]
    public void TypedVariantCannotUseGenericOrConventionalPayment()
    {
        var s = Fixture(); var variant = Variant(StrahlVariantKind.Lebensraubstrahl);
        Assert.True(AssetCatalogRules.ValidManifestation(variant));
        Assert.False(AssetCatalogRules.ValidManifestation(variant with { Targeting = variant.Targeting with { StrahlSalvo = StrahlSalvoKind.Salvenstrahl } }));
        Assert.Equal("strahl_joint_executor_required", ManifestationPaymentRules.Prepare(Character(s, A), variant, 0).Error);
        Assert.Equal("strahl_definition_unavailable", StrahlRules.Bind(s, A, Strahl with { Strahl = Pin }).Error);
        Assert.Equal("strahl_cylinder_requires_arena", FireArea(Fixture(StrahlVariantKind.Vernichtungsstrahl), new(), []).Error);
        var noPin = s with { Assets = s.Assets! with { Scopes = [] } };
        Assert.Equal("manifestation_revision_pinned", FireDrain(noPin, 15).Error);
        var poor = WithCaster(s, sheet => sheet with { CurrentEnergy = 8124 });
        Assert.Equal("insufficient_energy", FireDrain(poor, 15).Error);
    }
}
