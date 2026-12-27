using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed partial class StrahlVariantCombatTests
{
    private static CampaignState LearnedVariant(CampaignState s) => s with
    {
        Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A
            ? p with { Profile = p.Profile with { StrahlVariants = [Pin] } } : p).ToArray() }]
    };
    private static CombatChange DeclareDrain(string[]? parcels = null) => new(CombatAction.DeclareStrahlVariant, ActorId: A, Variant: new(Pin, B, DrainParcels: parcels));
    private static CombatChange DeclareCylinder(Position3 aim) => new(CombatAction.DeclareStrahlVariant, ActorId: A, Variant: new(Pin, Aim: aim));
    private static CombatChange VariantReply(CampaignState s, DefenseChoice defense = DefenseChoice.None, params int[] rolls) => new(CombatAction.React,
        ActorId: Encounter(s).Pending!.ReactorId, Defense: defense, VariantWindowId: Encounter(s).Pending!.Plan.Id,
        PhysicalRolls: rolls.Length == 0 ? null : rolls.Select(n => new DiceRoll(20, n)).ToArray());

    [Fact]
    public void VariantWindowRequiresIndividualBindingAndPreapprovedDrainAllocation()
    {
        var original = Wound(Fixture());
        Assert.Equal("strahl_variant_not_learned", CombatEngine.Validate(original, DeclareDrain(["wound"])).Error);
        var s = LearnedVariant(original); var frozen = JsonSerializer.Serialize(s);
        Assert.True(CombatValidation.Profiles(s, Encounter(s).Participants.Select(p => p.Profile).ToArray()).IsSuccess);
        Assert.Equal("healing_allocation_required", CombatEngine.Validate(s, DeclareDrain()).Error);
        Assert.Equal("healing_allocation_required", CombatEngine.Validate(s, DeclareDrain(["forged"])).Error);
        Assert.True(CombatEngine.Validate(s, DeclareDrain(["wound"])).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }

    // Marca da finta contra o alvo: ele não é perguntado, e o disparo pago a consome.
    [Fact]
    public void CheckmateDeniesTheVariantTargetAndIsSpent()
    {
        var s = LearnedVariant(Wound(Fixture())); var e = Encounter(s);
        s = s with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Talents = new(Openings: [new(TalentOpeningKind.Unanswered, B, e.Round + 5)]) } : p)] }] };
        s = Do(s, DeclareDrain(["wound"])); Assert.Null(Encounter(s).Pending); Assert.Equal(21875, Character(s, A).CurrentEnergy);
        Assert.Empty(Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Talents?.Openings ?? []); Assert.Equal(0, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
    }

    [Fact]
    public void VariantWindowReconnectsAndCommitsDrainExactlyOnce()
    {
        var original = LearnedVariant(Wound(Fixture())); var cursor = Encounter(original).RandomCursor;
        var s = Do(original, DeclareDrain(["wound"]));
        Assert.Equal(30000, Character(s, A).CurrentEnergy);
        Assert.Equal(600, Character(s, A).CurrentHp);
        Assert.True(Encounter(s).Turn!.MainAvailable); Assert.Equal(cursor, Encounter(s).RandomCursor);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        var response = VariantReply(s, DefenseChoice.None, 15);
        Assert.Equal("reaction_window_unavailable", CombatEngine.Validate(s, response with { VariantWindowId = "forged" }).Error);
        Assert.Equal("parry_requires_stance", CombatEngine.Validate(s, response with { Defense = DefenseChoice.Parry }).Error);
        var command = Guid.NewGuid(); var resolved = CombatEngine.Apply(s, command, response);
        Assert.True(resolved.IsSuccess, resolved.Error); var next = resolved.Value!;
        Assert.Null(Encounter(next).Pending); Assert.False(Encounter(next).Turn!.MainAvailable);
        Assert.Equal(21875, Character(next, A).CurrentEnergy); Assert.Equal(900, Character(next, A).CurrentHp);
        Assert.Equal(400, Character(next, B).CurrentHp); Assert.Equal(cursor + 1, Encounter(next).RandomCursor);
        Assert.Single(Encounter(next).Events!, x => x.Kind == "strahl_energy_committed");
        Assert.Single(Encounter(next).Events!, x => x.Kind == "strahl_drain_settled");
        Assert.False(CombatEngine.Apply(next, command, response).IsSuccess);
    }

    [Fact]
    public void VariantWindowAmplificationIsNotSpentUntilTheShot()
    {
        var s = LearnedVariant(Wound(StrahlSpecializationTests.Talents(Fixture(defender: Profile(B, x: 1.5m)), 15)));
        var declaration = DeclareDrain(["wound"]) with { StrahlAmplified = true };
        var planned = Do(s, declaration);
        int? Uses(CampaignState x) => Character(x, A).Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses;
        Assert.Equal(2, Uses(planned));
        Assert.Equal(2, Uses(Do(planned, new(CombatAction.CancelPending))));
        var next = Do(planned, VariantReply(planned, DefenseChoice.None, 15));
        Assert.Equal(1, Uses(next)); Assert.Equal(17812, Character(next, A).CurrentEnergy);
        Assert.Equal(1000, Character(next, A).CurrentHp);
    }

    [Fact]
    public void VariantWindowChangedCostAndCancellationKeepResourcesUncommitted()
    {
        var s = Do(LearnedVariant(Wound(Fixture())), DeclareDrain(["wound"]));
        var changed = WithCaster(s, sheet => sheet with { Resources = sheet.Resources! with { ControlLevel = 1 } });
        var frozen = JsonSerializer.Serialize(changed);
        Assert.Equal("strahl_variant_resolution_unavailable", CombatEngine.Apply(changed, Guid.NewGuid(), VariantReply(changed)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(changed));
        var cancelled = Do(s, new(CombatAction.CancelPending));
        Assert.Null(Encounter(cancelled).Pending); Assert.Equal(30000, Character(cancelled, A).CurrentEnergy);
        Assert.True(Encounter(cancelled).Turn!.MainAvailable); Assert.Equal(Encounter(s).RandomCursor, Encounter(cancelled).RandomCursor);
    }

    [Fact]
    public void VariantCylinderRevalidatesAuthoritativeSetBeforePayment()
    {
        var s = Arena(LearnedVariant(Fixture(StrahlVariantKind.Vernichtungsstrahl)), 8);
        s = Do(s, DeclareCylinder(new(61, 5, .5m)));
        Assert.Equal(B, Encounter(s).Pending!.ReactorId);
        var blocked = s with { Arena = s.Arena! with { Instance = s.Arena.Instance! with { DynamicEntities = [SpatialTests.Wall() with { Position = new(5, 5) }] } } };
        Assert.Equal("strahl_variant_resolution_unavailable", CombatEngine.Apply(blocked, Guid.NewGuid(), VariantReply(blocked)).Error);
        var next = Do(s, VariantReply(s, DefenseChoice.Block, 1));
        Assert.Equal(17500, Character(next, A).CurrentEnergy);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), B).ReactionsUsed);
    }

    [Fact]
    public void VariantCylinderMultipleDefensesArePersistedBeforeSingleCommit()
    {
        var s = Arena(LearnedVariant(Fixture(StrahlVariantKind.Vernichtungsstrahl)), 8);
        var ally = Guid.Parse("00000000-0000-4000-8000-000000000013");
        var e = Encounter(s);
        s = s with
        {
            Characters = [.. s.Characters, s.Characters.Single(c => c.Id == B) with { Id = ally, Name = "Aliado" }],
            Encounters = [e with { Participants = [.. e.Participants, new Participant(Profile(ally) with { Position = new(4, 6) })], Order = [.. e.Order, ally] }],
            Arena = s.Arena! with { Instance = s.Arena.Instance! with { Profiles = [.. s.Arena.Instance.Profiles, new(ally, SpatialTests.Body, [NavigationMode.Walk], "Fixture")] } }
        };
        s = Do(s, DeclareCylinder(new(61, 5, .5m)));
        var first = VariantReply(s, DefenseChoice.Block);
        var cursor = Encounter(s).RandomCursor;
        s = Do(s, first);
        Assert.Equal(ally, Encounter(s).Pending!.ReactorId);
        Assert.Equal(30000, Character(s, A).CurrentEnergy);
        Assert.Equal(0, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
        Assert.Equal(cursor, Encounter(s).RandomCursor);
        Assert.False(CombatEngine.Validate(s, first).IsSuccess);
        var next = Do(s, VariantReply(s, DefenseChoice.None, 1, 1));
        Assert.Null(Encounter(next).Pending);
        Assert.Equal(17500, Character(next, A).CurrentEnergy);
        Assert.Equal(1, CombatValidation.Participant(Encounter(next), B).ReactionsUsed);
        Assert.Equal(0, CombatValidation.Participant(Encounter(next), ally).ReactionsUsed);
        Assert.Equal(2, Encounter(next).Events!.Count(x => x.Kind == "attack"));
    }

    [Fact]
    public void VariantWindowProjectionDoesNotExposePrivateDeclarationOrCasterPins()
    {
        var player = Guid.NewGuid(); var caster = Guid.NewGuid();
        var original = LearnedVariant(Wound(Fixture()));
        var s = original with { Members = [new(player, CampaignRole.Player), new(caster, CampaignRole.Player)], Access = [new(B, player, true), new(A, caster, true)] };
        s = Do(s, DeclareDrain(["wound"]));
        var view = CombatProjection.Project(s, player).Single();
        Assert.Null(view.Private); Assert.NotNull(view.Reaction); Assert.Equal(B, view.Reaction!.ReactorId);
        Assert.DoesNotContain(DefenseChoice.Parry, view.Reaction.Choices);
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(view));
        Assert.DoesNotContain("wound", JsonSerializer.Serialize(view));
        var casterView = CombatProjection.Project(s, caster).Single();
        Assert.Null(casterView.Reaction); Assert.Null(casterView.Profiles.Single().StrahlVariants);
    }

    [Fact]
    public void EmptyCylinderCommitsWithoutReactionOrRoll()
    {
        var s = Arena(LearnedVariant(Fixture(StrahlVariantKind.Vernichtungsstrahl)));
        var next = Do(s, DeclareCylinder(new(1, 10, .5m)));
        Assert.Null(Encounter(next).Pending); Assert.Equal(17500, Character(next, A).CurrentEnergy);
        Assert.False(Encounter(next).Turn!.MainAvailable);
        Assert.Equal(Encounter(s).RandomCursor, Encounter(next).RandomCursor);
        Assert.DoesNotContain(Encounter(next).Events!, x => x.Kind == "attack");
    }
}
