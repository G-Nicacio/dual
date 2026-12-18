using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlSalvoCombatTests
{
    internal static readonly DefinitionPin Pin = new("fixture-salvo-combat", "test-1");
    internal const string Cost = "fixture-salvo-cost";
    internal static ManifestationDefinition Variant(StrahlSalvoKind kind) => Definition with
    {
        Id = Pin.Id,
        EnergyPolicyIds = [Cost],
        Targeting = Definition.Targeting with { StrahlSalvo = kind, Targets = kind == StrahlSalvoKind.Salvenstrahl ? "one" : "multiple" },
        Effects = [Definition.Effects[0] with { Amount = kind == StrahlSalvoKind.Salvenstrahl ? 800 : 400 }]
    };
    internal static CampaignState Fixture(StrahlSalvoKind kind = StrahlSalvoKind.Salvenstrahl, CombatProfile? defender = null)
    {
        var s = Ready(1000, 4000, defender);
        s = WithCaster(s, sheet => sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 10000000 },
            CurrentEnergy = 500000,
            Resources = sheet.Resources! with
            {
                Policies = [.. sheet.Resources!.Policies!, new(Cost, "Salva fixture", "test-1", EnergyCategory.Strahl,
                    kind == StrahlSalvoKind.Salvenstrahl ? 5000 : 4500, IgnoreLimit: true, Source: "Fixture", ManifestationId: Pin.Id)]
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
    private static Result<CampaignState> FireSalvo(CampaignState s, Guid[] targets, DefenseChoice[] choices, int[] rolls, bool amplified = false, Guid? command = null) =>
        StrahlSalvoCombatRules.Resolve(s, s.Revision, command ?? Guid.NewGuid(), Encounter(s).Id, A, Pin, targets, choices, amplified,
            rolls.Select(n => new DiceRoll(20, n)).ToArray());

    [Fact]
    public void IndependentMissHitAndCriticalUseOnePaymentAndNoEcho()
    {
        var s = Fixture(defender: Profile(B, x: 60) with { Traits = [new(DamageType.Cursed, Resistant: true)] });
        var original = JsonSerializer.Serialize(s); var cursor = Encounter(s).RandomCursor;
        var result = FireSalvo(s, [B, B, B], [DefenseChoice.None, DefenseChoice.None, DefenseChoice.None], [1, 15, 20]);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var shots = Encounter(next).Events!.Where(e => e.Kind == "attack").ToArray();
        Assert.Equal(3, shots.Length); Assert.False(shots[0].Hit); Assert.True(shots[1].Hit); Assert.True(shots[2].Critical);
        Assert.Equal(400, shots[1].Damage!.Final); Assert.Equal(600, shots[2].Damage!.Final);
        Assert.All(shots, shot => { Assert.False(shot.Echo); Assert.Null(shot.EchoDie); Assert.Single(shot.Rolls!); });
        Assert.Equal(500000 - 29688, Character(next, A).CurrentEnergy);
        Assert.Equal(1000, Character(next, A).CurrentHp); Assert.Equal(0, Character(next, B).CurrentHp);
        Assert.False(Encounter(next).Turn!.MainAvailable); Assert.Equal(cursor + 3, Encounter(next).RandomCursor);
        Assert.Equal(Pin.Id, Assert.Single(Character(next, A).Resources!.ManifestationOverloads!).ManifestationId);
        Assert.Equal(1, Assert.Single(Character(next, A).Resources!.ManifestationOverloads!).Accumulations);
        Assert.Single(Encounter(next).Events!, e => e.Kind == "strahl_energy_committed");
        Assert.DoesNotContain(Encounter(next).Events!, e => e.Kind == "strahl_vital_settled");
        Assert.All(Character(next, B).Resources!.Health!.Parcels!, p => Assert.Equal(Pin.Id, p.Impact!.Source!.DefinitionId));
        Assert.Equal(original, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void OneReactionDoesNotProtectAnotherBeam()
    {
        var s = Fixture();
        var result = FireSalvo(s, [B, B], [DefenseChoice.Block, DefenseChoice.None], [2, 15]);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var shots = Encounter(next).Events!.Where(e => e.Kind == "attack").ToArray();
        Assert.True(shots[0].Damage!.Blocked > 0); Assert.Equal(0, shots[1].Damage!.Blocked);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), B).ReactionsUsed);
        Assert.Equal("combat_reaction_unavailable", FireSalvo(s, [B, B], [DefenseChoice.Block, DefenseChoice.Dodge], [2, 15]).Error);
        Assert.Equal("parry_requires_stance", FireSalvo(s, [B], [DefenseChoice.Parry], [15]).Error);
    }

    [Fact]
    public void DyingReceivesSubsequentImpactsButDeadDoesNotRollAgain()
    {
        var s = Fixture(); var cursor = Encounter(s).RandomCursor;
        var result = FireSalvo(s, [B, B, B, B, B], Enumerable.Repeat(DefenseChoice.None, 5).ToArray(), [20, 20, 20]);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var health = Character(next, B).Resources!.Health!;
        Assert.Equal(LifeState.Dead, health.Life); Assert.Equal(4, health.DeathFailures);
        Assert.Equal(cursor + 3, Encounter(next).RandomCursor);
        var shots = Encounter(next).Events!.Where(e => e.Kind == "attack").ToArray();
        Assert.Equal(5, shots.Length); Assert.Equal(2, shots.Count(e => e.Rolls is null));
        Assert.Equal(500000 - 82422, Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void SplitterUsesUpdatedCurveAndAppliesTalentsOnce()
    {
        var s = StrahlSpecializationTests.Talents(Fixture(StrahlSalvoKind.Splitterstrahl, Profile(B, x: 1.5m)), 15);
        var result = FireSalvo(s, [B, B], [DefenseChoice.None, DefenseChoice.None], [15, 1], true);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var shots = Encounter(next).Events!.Where(e => e.Kind == "attack").ToArray();
        Assert.Equal(900, shots[0].Damage!.Gross); Assert.False(shots[1].Hit);
        Assert.Equal(500000 - 21094, Character(next, A).CurrentEnergy);
        Assert.Equal(1, Character(next, A).Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses);
    }

    [Fact]
    public void SplitterDistributesOrderedBeamsAndDefensesByTarget()
    {
        var s = Fixture(StrahlSalvoKind.Splitterstrahl);
        var c = Guid.NewGuid(); var encounter = Encounter(s);
        s = s with
        {
            Characters = [.. s.Characters, s.Characters.Single(x => x.Id == B) with { Id = c, Name = "C" }],
            Encounters = [encounter with { Participants = [.. encounter.Participants, new Participant(Profile(c, x: 10))], Order = [.. encounter.Order, c] }]
        };
        var result = FireSalvo(s, [B, c, B], [DefenseChoice.None, DefenseChoice.Block, DefenseChoice.Dodge], [15, 2, 15]);
        Assert.True(result.IsSuccess, result.Error); var next = result.Value!;
        var shots = Encounter(next).Events!.Where(e => e.Kind == "attack").ToArray();
        Assert.Equal(new Guid?[] { B, c, B }, shots.Select(e => e.TargetId));
        Assert.Equal(400, shots[0].Damage!.Final); Assert.True(shots[1].Damage!.Blocked > 0);
        Assert.Equal(400, shots[2].Damage!.Final); Assert.Equal(200, Character(next, B).CurrentHp);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), c).ReactionsUsed);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), B).ReactionsUsed);
        Assert.Equal(500000 - 26719, Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void TechnicalFailuresDiscardEverythingEvenAfterCandidateImpact()
    {
        var s = Fixture(); var before = JsonSerializer.Serialize(s);
        Assert.Equal("invalid_combat_target", FireSalvo(s, [Guid.NewGuid()], [DefenseChoice.None], [15]).Error);
        Assert.Equal("invalid_physical_rolls", FireSalvo(s, [B, B], [DefenseChoice.None, DefenseChoice.None], [15]).Error);
        Assert.Equal("invalid_physical_rolls", FireSalvo(s, [B], [DefenseChoice.None], [15, 15]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var far = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(61) } } : p).ToArray() }] };
        Assert.Equal("combat_target_out_of_range", FireSalvo(far, [B], [DefenseChoice.None], [15]).Error);
        var poor = WithCaster(s, sheet => sheet with { CurrentEnergy = 6249 });
        Assert.Equal("insufficient_energy", FireSalvo(poor, [B], [DefenseChoice.None], [15]).Error);
    }

    [Fact]
    public void TypedDefinitionCannotFallThroughGenericOrConventionalExecutors()
    {
        var s = Fixture(); var variant = Variant(StrahlSalvoKind.Salvenstrahl);
        Assert.True(AssetCatalogRules.ValidManifestation(variant));
        Assert.False(AssetCatalogRules.ValidManifestation(variant with { Category = ManifestationCategory.Vox }));
        Assert.Equal("strahl_joint_executor_required", ManifestationPaymentRules.Prepare(Character(s, A), variant, 0).Error);
        Assert.Equal("strahl_definition_unavailable", StrahlRules.Bind(s, A, Strahl with { Strahl = Pin }).Error);
        var noPin = s with { Assets = s.Assets! with { Scopes = [] } };
        Assert.Equal("manifestation_revision_pinned", FireSalvo(noPin, [B], [DefenseChoice.None], [15]).Error);
        var sealedState = s with { Assets = s.Assets! with { CapabilitySeals = [new("seal", A, Pin.Id, "fixture", 0, 0, null)] } };
        Assert.Equal("capability_sealed", FireSalvo(sealedState, [B], [DefenseChoice.None], [15]).Error);
    }
}
