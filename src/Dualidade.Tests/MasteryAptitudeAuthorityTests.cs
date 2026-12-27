using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class MasteryAptitudeAuthorityTests
{
    private static readonly Guid Gm = Guid.NewGuid(), Player = Guid.NewGuid(), Observer = Guid.NewGuid(), A = Guid.NewGuid(), B = Guid.NewGuid();
    private static CampaignState State() => new(Guid.NewGuid(), "Fixture", 7,
        [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player), new(Observer, CampaignRole.Player)],
        [new(A, "A", "", "", "", true, null, Sheet: SheetRules.Create()), new(B, "B", "", "", "", true, null, Sheet: SheetRules.Create())],
        [new(A, Player, true)], [], [], [], [], [], []);

    private static CampaignCommand Command(CampaignState state, MasteryLearningAptitude? aptitude = MasteryLearningAptitude.Genius,
        string id = "long-blades", Guid? character = null) => new(Guid.NewGuid(), state.Revision, CampaignAction.SetMasteryAptitude,
        TargetId: character ?? A, Reason: "Fixture aptitude", MasteryAptitude: new(id, aptitude));

    private static CampaignState Apply(CampaignState state, CampaignCommand command)
    {
        var result = MasteryAptitudeAuthority.Apply(state, Gm, command);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Theory]
    [InlineData(MasteryLearningAptitude.Low)]
    [InlineData(MasteryLearningAptitude.Conventional)]
    [InlineData(MasteryLearningAptitude.Talented)]
    [InlineData(MasteryLearningAptitude.Prodigy)]
    [InlineData(MasteryLearningAptitude.Genius)]
    public void ExactScalePersistsOnlyForExplicitSubject(MasteryLearningAptitude aptitude)
    {
        var state = State();
        Assert.Null(MasteryAptitudeAuthority.Resolve(state, Gm, A, "long-blades"));
        var next = Apply(state, Command(state, aptitude));
        var restored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(next))!;
        Assert.Equal(aptitude, MasteryAptitudeAuthority.Resolve(restored, Gm, A, "long-blades"));
        Assert.Null(MasteryAptitudeAuthority.Resolve(restored, Gm, B, "long-blades"));
        Assert.Null(MasteryAptitudeAuthority.Resolve(restored, Gm, A, "short-blades"));
        Assert.Null(MasteryAptitudeAuthority.Resolve(restored, Gm, A, "LONG-BLADES"));
        Assert.Null(state.MasteryAptitudes);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(restored with { MasteryAptitudes = null }));
    }

    [Fact]
    public void OnlyGameMasterCanReadAndChangeEvenForControlledCharacter()
    {
        var state = State();
        var command = Command(state);
        Assert.Equal("forbidden", MasteryAptitudeAuthority.Apply(state, Player, command).Error);
        Assert.Equal("forbidden", MasteryAptitudeAuthority.Apply(state, Observer, command).Error);
        Assert.Equal("not_found", MasteryAptitudeAuthority.Apply(state, Guid.NewGuid(), command).Error);
        var next = Apply(state, command) with { Revision = state.Revision + 1 };
        foreach (var actor in new[] { Player, Observer })
        {
            Assert.Null(MasteryAptitudeAuthority.Resolve(next, actor, A, "long-blades"));
            var before = AccessPolicy.Project(state, actor)!;
            var after = AccessPolicy.Project(next, actor)!;
            Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
            Assert.DoesNotContain("MasteryAptitudes", JsonSerializer.Serialize(after));
            var stream = new ProjectionStream("fixture");
            Assert.NotNull(stream.Next(before));
            Assert.Null(stream.Next(after));
        }
        Assert.Single(AccessPolicy.Project(next, Gm)!.MasteryAptitudes!);
    }

    [Fact]
    public void IndependentAssignmentsReplaceAndClearWithoutTouchingRanksOrPoints()
    {
        var state = State();
        var next = Apply(state, Command(state));
        next = Apply(next, Command(next, MasteryLearningAptitude.Low, character: B));
        next = Apply(next, Command(next, MasteryLearningAptitude.Prodigy, "short-blades"));
        next = Apply(next, Command(next, MasteryLearningAptitude.Talented));
        Assert.Equal(3, next.MasteryAptitudes!.Length);
        Assert.Equal(MasteryLearningAptitude.Talented, MasteryAptitudeAuthority.Resolve(next, Gm, A, "long-blades"));
        next = Apply(next, Command(next, null));
        Assert.Null(MasteryAptitudeAuthority.Resolve(next, Gm, A, "long-blades"));
        Assert.Equal(MasteryLearningAptitude.Low, MasteryAptitudeAuthority.Resolve(next, Gm, B, "long-blades"));
        Assert.Equal(MasteryLearningAptitude.Prodigy, MasteryAptitudeAuthority.Resolve(next, Gm, A, "short-blades"));
        next = Apply(next, Command(next, null, character: B));
        next = Apply(next, Command(next, null, "short-blades"));
        Assert.Null(next.MasteryAptitudes);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(next));
    }

    [Fact]
    public void RejectsStaleRevisionInvalidEnvelopeUnknownCharacterAndInvalidDefinition()
    {
        var state = State();
        var command = Command(state);
        Assert.Equal("stale_revision", MasteryAptitudeAuthority.Apply(state, Gm, command with { ExpectedRevision = 6 }).Error);
        foreach (var invalid in new[] { command with { CommandId = Guid.Empty }, command with { Reason = " " }, command with { Name = "other" },
                     command with { MasteryAptitude = null }, Command(state, (MasteryLearningAptitude)99), Command(state, id: " ") })
            Assert.Equal("invalid_mastery_aptitude", MasteryAptitudeAuthority.Apply(state, Gm, invalid).Error);
        Assert.Equal("invalid_mastery_aptitude_subject", MasteryAptitudeAuthority.Apply(state, Gm, Command(state, character: Guid.NewGuid())).Error);
        Assert.Equal("invalid_mastery_aptitude_definition", MasteryAptitudeAuthority.Apply(state, Gm, Command(state, id: "katana")).Error);
        var noSheet = state with { Characters = [state.Characters[0] with { Sheet = null }, state.Characters[1]] };
        Assert.Equal("invalid_mastery_aptitude_subject", MasteryAptitudeAuthority.Apply(noSheet, Gm, command).Error);
        var duplicate = state with { MasteryCatalog = [SheetCatalog.Masteries.Single(m => m.Id == "long-blades")] };
        Assert.Equal("invalid_mastery_aptitude_definition", MasteryAptitudeAuthority.Apply(duplicate, Gm, command).Error);
    }

    [Fact]
    public void ExactImportedDefinitionAndCampaignAreRequiredForResolution()
    {
        var definition = new MasteryDefinition("fixture-form", "Fixture form", false, Public: true);
        var state = State() with { MasteryCatalog = [definition] };
        var next = Apply(state, Command(state, id: definition.Id));
        Assert.Equal(MasteryLearningAptitude.Genius, MasteryAptitudeAuthority.Resolve(next, Gm, A, definition.Id));
        Assert.Null(MasteryAptitudeAuthority.Resolve(next with { Id = Guid.NewGuid() }, Gm, A, definition.Id));
        Assert.Null(MasteryAptitudeAuthority.Resolve(next with { MasteryCatalog = [definition with { Name = "Changed" }] }, Gm, A, definition.Id));
        var removed = next with { MasteryCatalog = [] };
        Assert.Null(MasteryAptitudeAuthority.Resolve(removed, Gm, A, definition.Id));
        Assert.Null(Apply(removed, Command(removed, null, definition.Id)).MasteryAptitudes);
        Assert.Null(MasteryAptitudeAuthority.Resolve(next with { MasteryAptitudes = [.. next.MasteryAptitudes!, .. next.MasteryAptitudes!] }, Gm, A, definition.Id));
        Assert.Null(MasteryAptitudeAuthority.Resolve(next with { MasteryAptitudes = [next.MasteryAptitudes![0] with { Aptitude = (MasteryLearningAptitude)99 }] }, Gm, A, definition.Id));
    }

    private static CampaignCommand Many(CampaignState state, MasteryAptitudeBatch batch) => new(Guid.NewGuid(), state.Revision, CampaignAction.SetMasteryAptitude, TargetId: A, Reason: "Fixture", MasteryAptitude: new("", null, batch));

    [Fact]
    public void ABatchKeepsWhatExistsTakesTheChosenAndDrawsTheRestOnce()
    {
        var state = Apply(State(), Command(State())); var batch = new MasteryAptitudeBatch([new("bows", MasteryLearningAptitude.Low)], true, [0, 0, 0, 100, 0]);
        var done = MasteryAptitudeAuthority.Apply(state, Gm, Many(state, batch), "aa").Value!; Assert.Equal(SheetCatalog.Masteries.Select(m => m.Id).Order(), done.MasteryAptitudes!.Select(a => a.Definition.Id).Order());
        MasteryLearningAptitude? Of(string id) => MasteryAptitudeAuthority.Resolve(done, Gm, A, id); Assert.Equal(MasteryLearningAptitude.Genius, Of("long-blades")); Assert.Equal(MasteryLearningAptitude.Low, Of("bows")); Assert.Equal(MasteryLearningAptitude.Prodigy, Of("vox"));
        // Salvar de novo não sorteia de novo, e o que já existe só muda um por um.
        Assert.Equal("mastery_aptitude_already_set", MasteryAptitudeAuthority.Apply(done, Gm, Many(done, new(DrawRemaining: true)), "bb").Error); Assert.Equal("mastery_aptitude_already_set", MasteryAptitudeAuthority.Apply(done, Gm, Many(done, batch with { DrawRemaining = false, Weights = null }), "bb").Error);
        // Só o escolhido, sem sorteio.
        Assert.Equal(2, MasteryAptitudeAuthority.Apply(state, Gm, Many(state, new([new("bows", MasteryLearningAptitude.Low)]))).Value!.MasteryAptitudes!.Length);
        foreach (var bad in new MasteryAptitudeBatch[] { new(), new(DrawRemaining: true, Weights: [50, 50]), new(DrawRemaining: true, Weights: [15, 60, 20, 4, 2]), new([new("bows", MasteryLearningAptitude.Low)], false, [15, 60, 20, 4, 1]), new([new("bows", 0), new("bows", 0)]), new([new("bows", (MasteryLearningAptitude)9)]) })
            Assert.Equal("invalid_mastery_aptitude", MasteryAptitudeAuthority.Apply(state, Gm, Many(state, bad), "aa").Error);
        Assert.Equal("forbidden", MasteryAptitudeAuthority.Apply(state, Player, Many(state, batch), "aa").Error); Assert.Equal("invalid_mastery_aptitude", MasteryAptitudeAuthority.Apply(state, Gm, Many(state, batch) with { MasteryAptitude = new("bows", null, batch) }, "aa").Error);
    }

    [Fact]
    public void TheDrawFollowsTheWeightsAndTheRaceDecidesWhatIsPertinent()
    {
        var drawn = MasteryAptitudeDraw.Draw(Enumerable.Range(0, 20_000).Select(i => "m" + i), null, "42"); decimal Share(MasteryLearningAptitude kind) => drawn.Count(d => d.Aptitude == kind) / 200m;
        foreach (var (weight, kind) in MasteryAptitudeDraw.DefaultWeights.Zip(Enum.GetValues<MasteryLearningAptitude>())) Assert.InRange(Share(kind), weight - 1.5m, weight + 1.5m);
        Assert.Equal(drawn, MasteryAptitudeDraw.Draw(Enumerable.Range(0, 20_000).Select(i => "m" + i), null, "42")); Assert.All(MasteryAptitudeDraw.Draw(["a", "b"], [0, 0, 0, 0, 100], "1"), d => Assert.Equal(MasteryLearningAptitude.Genius, d.Aptitude));
        var state = State() with { MasteryCatalog = [new(TrwanieLifecycleTests.Mastery, "Divina", false), new("propria", "De outra pessoa", false, false), new("livre", "Livre", false)], Assets = new(Catalog: new(Manifestations: [TrwanieLifecycleTests.Definition])) };
        string[] For(RacialIdentity? identity) => [.. MasteryAptitudeDraw.Pertinent(state, state.Characters[0].Sheet! with { RacialIdentity = identity }).Select(m => m.Id).Except(SheetCatalog.Masteries.Select(m => m.Id)).Except(RacialKnowledgeRules.Masteries.Select(m => m.Id))];
        Assert.Equal([TrwanieLifecycleTests.Mastery, "livre"], For(new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"))); Assert.Equal(["livre"], For(new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture"))); Assert.Equal(["livre"], For(null));
    }

    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string protectedCode) => protectedCode;
    }

    [PostgresFact]
    public async Task PublicGmCommandPersistsPrivatelyAndReplayDoesNotRestoreClearedAptitude()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"aptitude-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"aptitude-player-{Guid.NewGuid():N}@dualidade.test", "Player", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Aptitude fixture", ct);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        async Task<CampaignState> Read()
        {
            await using var tx = await store.Begin(campaign, ct);
            return tx.State;
        }
        async Task<CampaignAck> Execute(UserIdentity actor, CampaignCommand command)
        {
            var result = await service.Execute(campaign, actor, command, ct);
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var invite = await Execute(gm, new(Guid.NewGuid(), 0, CampaignAction.CreateInvite, Email: player.Email));
        await Execute(player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode));
        var creation = await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateCharacter, Name: "Aptitude subject"));
        var id = creation.CreatedId!.Value;
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ChangeSheet, TargetId: id, SheetChange: new(SheetAction.Initialize)));
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.AssignCharacter, TargetId: id, UserId: player.Id));
        var before = await Read();
        var command = Command(before, character: id);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, command, ct)).Error);
        Assert.Equal("invalid_command", (await service.Execute(campaign, gm, command with { Action = CampaignAction.RenameCampaign, Name = "Unexpected" }, ct)).Error);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await Read()));
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Execute(gm, command)));
        Assert.All(replies, reply => Assert.Equal(replies[0], reply));
        var assigned = await Read();
        Assert.Equal(before.Revision + 1, assigned.Revision);
        Assert.Single(assigned.Audit, a => a.CommandId == command.CommandId);
        Assert.Null(assigned.Audit.Single(a => a.CommandId == command.CommandId).Detail);
        Assert.Equal(MasteryLearningAptitude.Genius, MasteryAptitudeAuthority.Resolve(assigned, gm.Id, id, "long-blades"));
        Assert.Equal(JsonSerializer.Serialize(before.Characters), JsonSerializer.Serialize(assigned.Characters));
        Assert.Equal(JsonSerializer.Serialize(AccessPolicy.Project(before, player.Id)), JsonSerializer.Serialize(AccessPolicy.Project(assigned, player.Id)));
        Assert.Single(AccessPolicy.Project(assigned, gm.Id)!.MasteryAptitudes!);
        var clear = Command(assigned, null, character: id);
        await Execute(gm, clear);
        await Execute(gm, command);
        var cleared = await Read();
        Assert.Equal(assigned.Revision + 1, cleared.Revision);
        Assert.Null(cleared.MasteryAptitudes);
        Assert.Equal(JsonSerializer.Serialize(before.Characters), JsonSerializer.Serialize(cleared.Characters));
        Assert.Equal(JsonSerializer.Serialize(AccessPolicy.Project(before, player.Id)), JsonSerializer.Serialize(AccessPolicy.Project(cleared, player.Id)));
    }
}
