using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;
using static Dualidade.Tests.StrahlSalvoCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlSalvoWindowTests
{
    private static CampaignState Learned(CampaignState s) => s with
    {
        Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A
            ? p with { Profile = p.Profile with { StrahlSalvos = [Pin] } } : p).ToArray() }]
    };
    private static CombatChange DeclareSalvo(params Guid[] targets) => new(CombatAction.DeclareStrahlSalvo, ActorId: A, Salvo: new(Pin, targets));
    private static CombatChange Reply(CampaignState s, DefenseChoice defense = DefenseChoice.None, params int[] rolls) => new(CombatAction.React,
        ActorId: Encounter(s).Pending!.ReactorId, Defense: defense, SalvoWindowId: Encounter(s).Pending!.Plan.Id,
        PhysicalRolls: rolls.Length == 0 ? null : rolls.Select(n => new DiceRoll(20, n)).ToArray());

    [Fact]
    public void IndividualProfileBindingIsRequiredAndValidated()
    {
        var s = Fixture(); var before = JsonSerializer.Serialize(s);
        Assert.Equal("strahl_salvo_not_learned", CombatEngine.Validate(s, DeclareSalvo(B)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var learned = Learned(s);
        var profiles = Encounter(learned).Participants.Select(p => p.Profile).ToArray();
        Assert.True(CombatValidation.Profiles(learned, profiles).IsSuccess);
        Assert.False(CombatValidation.Profiles(learned, [profiles[0] with { StrahlSalvos = [Pin, Pin] }, profiles[1]]).IsSuccess);
        var wrong = WithCaster(learned, sheet => sheet with { Resources = sheet.Resources! with { Policies = sheet.Resources!.Policies!.Where(p => p.Id != Cost).ToArray() } });
        Assert.Equal("strahl_policy_unavailable", CombatEngine.Validate(wrong, DeclareSalvo(B)).Error);
    }

    [Fact]
    public void PersistentWindowReservesOneBeamOnlyAndCommitsOnce()
    {
        var original = Learned(Fixture()); var frozen = JsonSerializer.Serialize(original);
        var cursor = Encounter(original).RandomCursor;
        var declaration = DeclareSalvo(B, B, B);
        Assert.True(CombatEngine.Validate(original, declaration).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(original));
        var s = Do(original, declaration);
        var first = Reply(s);
        Assert.Equal(500000, Character(s, A).CurrentEnergy);
        Assert.True(Encounter(s).Turn!.MainAvailable);
        Assert.Equal(cursor, Encounter(s).RandomCursor);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        s = Do(s, first);
        var second = Reply(s, DefenseChoice.Block, 1, 1, 1);
        Assert.NotEqual(first.SalvoWindowId, second.SalvoWindowId);
        Assert.Equal("reaction_window_unavailable", CombatEngine.Validate(s, first).Error);
        Assert.Equal(500000, Character(s, A).CurrentEnergy);
        Assert.Equal(0, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
        var command = Guid.NewGuid(); var result = CombatEngine.Apply(s, command, second);
        Assert.True(result.IsSuccess, result.Error);
        var resolved = result.Value!;
        Assert.Null(Encounter(resolved).Pending);
        Assert.Equal(500000 - 29688, Character(resolved, A).CurrentEnergy);
        Assert.False(Encounter(resolved).Turn!.MainAvailable);
        Assert.Equal(1, CombatValidation.Participant(Encounter(resolved), B).ReactionsUsed);
        Assert.Equal(cursor + 3, Encounter(resolved).RandomCursor);
        Assert.Equal(3, Encounter(resolved).Events!.Count(x => x.Kind == "attack"));
        Assert.Single(Encounter(resolved).Events!, x => x.Kind == "strahl_energy_committed");
        Assert.False(CombatEngine.Apply(resolved, command, second).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(original));
    }

    [Fact]
    public void ChangedCostInvalidDiceAndCancellationLeaveAllResourcesUncommitted()
    {
        var s = Do(Learned(Fixture()), DeclareSalvo(B, B));
        var before = JsonSerializer.Serialize(s);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(s, Guid.NewGuid(), Reply(s, DefenseChoice.None, 1)).Error);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(s, Guid.NewGuid(), Reply(s, DefenseChoice.Block, 1)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var changed = WithCaster(s, sheet => sheet with { Resources = sheet.Resources! with { ControlLevel = 1 } });
        Assert.Equal("strahl_salvo_resolution_unavailable", CombatEngine.Apply(changed, Guid.NewGuid(), Reply(changed, DefenseChoice.Block)).Error);
        var paused = s with { Table = new(Paused: true) };
        Assert.Equal("session_paused", CombatEngine.Validate(paused, Reply(paused)).Error);
        var cancelled = Do(s, new(CombatAction.CancelPending));
        Assert.Null(Encounter(cancelled).Pending);
        Assert.Equal(500000, Character(cancelled, A).CurrentEnergy);
        Assert.True(Encounter(cancelled).Turn!.MainAvailable);
        Assert.Equal(Encounter(s).RandomCursor, Encounter(cancelled).RandomCursor);
        Assert.Equal(0, CombatValidation.Participant(Encounter(cancelled), B).ReactionsUsed);
    }

    [Fact]
    public void SplitterWindowsExposeOnlyOwnBeamAndNoPrivateSelection()
    {
        var s = Learned(Fixture(StrahlSalvoKind.Splitterstrahl));
        var c = Guid.NewGuid(); var player = Guid.NewGuid(); var other = Guid.NewGuid();
        var e = Encounter(s);
        s = s with
        {
            Members = [new(player, CampaignRole.Player), new(other, CampaignRole.Player)],
            Access = [new(B, player, true), new(c, other, true)],
            Characters = [.. s.Characters, s.Characters.Single(x => x.Id == B) with { Id = c, Name = "C", CampaignVisible = false }],
            Encounters = [e with { Participants = [.. e.Participants, new Participant(Profile(c, x: 10))], Order = [.. e.Order, c] }]
        };
        s = Do(s, DeclareSalvo(B, c, B));
        var first = CombatProjection.Project(s, player).Single();
        Assert.NotNull(first.Reaction); Assert.Null(first.Private);
        Assert.DoesNotContain(c.ToString(), JsonSerializer.Serialize(first));
        Assert.Null(CombatProjection.Project(s, other).Single().Reaction);
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(first));
        s = Do(s, Reply(s, DefenseChoice.Block));
        Assert.Null(CombatProjection.Project(s, player).Single().Reaction);
        var next = CombatProjection.Project(s, other).Single();
        Assert.NotNull(next.Reaction); Assert.Equal(c, next.Reaction!.ReactorId);
        Assert.DoesNotContain("PaymentApproval", JsonSerializer.Serialize(next));
        s = Do(s, Reply(s, DefenseChoice.None, 1, 1, 1));
        Assert.Equal(500000 - 26719, Character(s, A).CurrentEnergy);
        Assert.Equal(1, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
        Assert.Equal(0, CombatValidation.Participant(Encounter(s), c).ReactionsUsed);
    }

    [Fact]
    public void ACheckmateMarkIsSpentByTheNextSalvoWhoeverItHits()
    {
        // A salva é o próximo ataque: gasta a marca seja quem for o alvo. Quem caiu na finta não é perguntado; os outros se defendem.
        var third = Guid.NewGuid();
        CampaignState Marked(Guid against, StrahlSalvoKind kind = StrahlSalvoKind.Salvenstrahl)
        {
            var s = Learned(Fixture(kind)); var e = Encounter(s);
            return s with
            {
                Characters = [.. s.Characters, s.Characters.Single(x => x.Id == B) with { Id = third, Name = "C" }],
                Encounters = [e with { Order = [.. e.Order, third], Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A
                    ? p with { Talents = new(Openings: [new(TalentOpeningKind.Unanswered, against, e.Round + 5)]) } : p), new Participant(Profile(third, x: 10))] }]
            };
        }
        TalentOpening[] Marks(CampaignState s) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Talents?.Openings ?? [];
        // Só o enganado na mira: não sobra ninguém para responder, e os feixes saem na hora.
        var alone = Do(Marked(B), DeclareSalvo(B, B)); Assert.Null(Encounter(alone).Pending); Assert.Empty(Marks(alone)); Assert.Equal(2, Encounter(alone).Events!.Count(x => x.Kind == "attack")); Assert.Equal(0, CombatValidation.Participant(Encounter(alone), B).ReactionsUsed);
        // Mira dividida: a janela é só do outro alvo, e cancelar antes de pagar preserva a marca.
        var split = Do(Marked(B, StrahlSalvoKind.Splitterstrahl), DeclareSalvo(B, third, B)); Assert.Equal(third, Encounter(split).Pending!.ReactorId); Assert.Single(Marks(split)); Assert.Single(Marks(Do(split, new(CombatAction.CancelPending))));
        split = Do(split, Reply(split)); Assert.Null(Encounter(split).Pending); Assert.Empty(Marks(split));
        // Contra outra pessoa a marca é gasta sem tirar a defesa de ninguém.
        var other = Do(Marked(third), DeclareSalvo(B, B)); Assert.Equal(B, Encounter(other).Pending!.ReactorId); while (Encounter(other).Pending is not null) other = Do(other, Reply(other)); Assert.Empty(Marks(other));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArenaRevalidatesGeometryBeforeCommit(bool obstruct)
    {
        var s = Arena(Learned(Fixture()));
        s = Do(s, DeclareSalvo(B));
        if (obstruct) s = s with { Arena = s.Arena! with { Instance = s.Arena.Instance! with { DynamicEntities = [SpatialTests.Wall() with { Position = new(5, 5) }] } } };
        var before = JsonSerializer.Serialize(s);
        var result = CombatEngine.Apply(s, Guid.NewGuid(), Reply(s, DefenseChoice.None, 1));
        Assert.Equal(!obstruct, result.IsSuccess);
        if (obstruct) Assert.Equal("strahl_salvo_resolution_unavailable", result.Error);
        else Assert.Equal(0, Encounter(result.Value!).Turn!.MovementSpent);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void NoAvailableReactionResolvesImmediately()
    {
        var s = Learned(Fixture(defender: Profile(B, x: 60) with { ReactionCapacity = 0 }));
        var result = CombatEngine.Apply(s, Guid.NewGuid(), DeclareSalvo(B, B) with { PhysicalRolls = [new(20, 1), new(20, 1)] });
        Assert.True(result.IsSuccess, result.Error);
        Assert.Null(Encounter(result.Value!).Pending);
        Assert.Equal(500000 - 15625, Character(result.Value!, A).CurrentEnergy);
    }
}
