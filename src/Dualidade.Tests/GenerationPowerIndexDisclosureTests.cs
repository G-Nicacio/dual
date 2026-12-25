using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationPowerIndexDisclosureTests
{
    private static readonly Guid Gm = Guid.NewGuid(), Player = Guid.NewGuid(), Other = Guid.NewGuid(), Character = Guid.NewGuid();
    private static readonly string Fingerprint = new('A', 64);

    private static CampaignState State() => new(Guid.NewGuid(), "Fixture", 7,
        [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player), new(Other, CampaignRole.Player)],
        [new(Character, "Own", "", "", "Secret", false, null, Sheet: SheetRules.Create())],
        [new(Character, Player, true)], [new(Character, Other)], [], [], [], [], []);

    private static CampaignCommand Command(CampaignState state, bool enabled = true) => new(Guid.NewGuid(), state.Revision,
        CampaignAction.SetPowerIndexDisclosure, TargetId: Character, UserId: Player, Reason: "Fixture", PowerIndexDisclosure: new(Fingerprint, enabled));

    [Fact]
    public void OnlyMasterMayGrantExactProfileToAssignedPlayer()
    {
        var state = State();
        var command = Command(state);
        Assert.Equal("forbidden", GenerationPowerIndexDisclosures.Apply(state, Player, command).Error);
        Assert.Equal("not_found", GenerationPowerIndexDisclosures.Apply(state, Guid.NewGuid(), command).Error);
        Assert.Equal("invalid_power_index_disclosure_subject", GenerationPowerIndexDisclosures.Apply(state, Gm, command with { UserId = Other }).Error);
        Assert.Equal("invalid_power_index_disclosure", GenerationPowerIndexDisclosures.Apply(state, Gm, command with { Name = "unexpected" }).Error);
        Assert.Equal("stale_revision", GenerationPowerIndexDisclosures.Apply(state, Gm, command with { ExpectedRevision = 6 }).Error);
        var granted = GenerationPowerIndexDisclosures.Apply(state, Gm, command);
        Assert.True(granted.IsSuccess, granted.Error);
        Assert.Null(state.PowerIndexDisclosures);
        Assert.Single(granted.Value!.PowerIndexDisclosures!);
        Assert.NotNull(GenerationPowerIndexDisclosures.Find(granted.Value!, Player, Character, Fingerprint));
        Assert.Null(GenerationPowerIndexDisclosures.Find(granted.Value!, Player, Character, new string('B', 64)));
        Assert.Null(GenerationPowerIndexDisclosures.Find(granted.Value!, Other, Character, Fingerprint));
    }

    [Fact]
    public void PersistedPolicyBindsCurrentSnapshotWithoutExposingPrivateFields()
    {
        var state = State();
        var next = GenerationPowerIndexDisclosures.Apply(state, Gm, Command(state)).Value! with { Revision = 8 };
        var roundtrip = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(next))!;
        Assert.Equal(new PowerIndexSubject(state.Id, 8, Character.ToString("D")), GenerationPowerIndexDisclosures.Find(roundtrip, Player, Character, Fingerprint)!.Subject);
        Assert.Equal(JsonSerializer.Serialize(AccessPolicy.Project(state, Player)), JsonSerializer.Serialize(AccessPolicy.Project(roundtrip, Player)));
        Assert.DoesNotContain(Fingerprint, JsonSerializer.Serialize(AccessPolicy.Project(roundtrip, Gm)));
        var duplicate = roundtrip with { PowerIndexDisclosures = [.. roundtrip.PowerIndexDisclosures!, .. roundtrip.PowerIndexDisclosures!] };
        Assert.Null(GenerationPowerIndexDisclosures.Find(duplicate, Player, Character, Fingerprint));
        Assert.Null(GenerationPowerIndexDisclosures.Find(roundtrip with { Access = [] }, Player, Character, Fingerprint));
    }

    [Fact]
    public void RevokeAndAssignmentCleanupNeverRevivePermission()
    {
        var state = State();
        var granted = GenerationPowerIndexDisclosures.Apply(state, Gm, Command(state)).Value!;
        var repeated = GenerationPowerIndexDisclosures.Apply(granted, Gm, Command(granted)).Value!;
        Assert.Single(repeated.PowerIndexDisclosures!);
        var revoked = GenerationPowerIndexDisclosures.Apply(repeated, Gm, Command(repeated, false)).Value!;
        Assert.Null(GenerationPowerIndexDisclosures.Find(revoked, Player, Character, Fingerprint));
        Assert.Null(GenerationPowerIndexDisclosures.Remove(granted, Player, Character).PowerIndexDisclosures);
        Assert.Null(GenerationPowerIndexDisclosures.Remove(granted, Player).PowerIndexDisclosures);
        Assert.Single(GenerationPowerIndexDisclosures.Remove(granted, Other).PowerIndexDisclosures!);
    }

    [Fact]
    public void TableControllerReassignmentCannotReviveAnOldDisclosure()
    {
        var state = State();
        var granted = GenerationPowerIndexDisclosures.Apply(state, Gm, Command(state)).Value!;
        var change = new TableChange(TableAction.SetController, "Fixture", CharacterId: Character, UserId: Player, Control: false);
        var revoked = TableRules.Apply(granted, Guid.NewGuid(), change).Value!;
        Assert.Null(revoked.PowerIndexDisclosures);
        var restored = TableRules.Apply(revoked, Guid.NewGuid(), change with { Control = true }).Value!;
        Assert.Null(GenerationPowerIndexDisclosures.Find(restored, Player, Character, Fingerprint));
        Assert.NotNull(GenerationPowerIndexDisclosures.Find(granted, Player, Character, Fingerprint));
    }

    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string protectedCode) => protectedCode;
    }

    private sealed class Evaluator : IGenerationPowerIndexEvaluator
    {
        public Result<PowerIndexAssessment> Evaluate(CampaignState state, CharacterRecord character, string profileFingerprint, PowerIndexContext context) =>
            Result<PowerIndexAssessment>.Success(GenerationPowerIndexProjectionTests.Assessment(state, character.Id, context: context));
    }

    [PostgresFact]
    public async Task PersistedDisclosureAndRevocationShareTheReadLock()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"ip-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"ip-player-{Guid.NewGuid():N}@dualidade.test", "Player", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "IP fixture", ct);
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
        var creation = await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.CreateCharacter, Name: "IP subject"));
        var id = creation.CreatedId!.Value;
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.ChangeSheet, TargetId: id, SheetChange: new(SheetAction.Initialize)));
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.AssignCharacter, TargetId: id, UserId: player.Id));
        var state = await Read();
        var fingerprint = GenerationPowerIndexProjectionTests.Assessment(state, id).ProfileFingerprint;
        var command = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.SetPowerIndexDisclosure,
            TargetId: id, UserId: player.Id, Reason: "Fixture grant", PowerIndexDisclosure: new(fingerprint, true));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, command, ct)).Error);
        await Execute(gm, command);
        await Execute(gm, command);
        var granted = await Read();
        Assert.Equal(state.Revision + 1, granted.Revision);
        Assert.Single(granted.PowerIndexDisclosures!);
        Assert.Equal("Enabled: " + fingerprint, granted.Audit.Single(a => a.CommandId == command.CommandId).Detail);
        var reader = new GenerationPowerIndexReadService(store, new PersistedGenerationPowerIndexSource(new Evaluator()));
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reading = reader.WithPlayerSummary(campaign, player, id, fingerprint, PowerIndexContext.Conventional, async result =>
        {
            entered.TrySetResult(true);
            await release.Task.WaitAsync(ct);
            return result;
        }, ct);
        Task<CampaignAck> revocation;
        try
        {
            await entered.Task.WaitAsync(ct);
            revocation = Execute(gm, command with { CommandId = Guid.NewGuid(), ExpectedRevision = granted.Revision, PowerIndexDisclosure = new(fingerprint, false) });
            await Task.Delay(100, ct);
            Assert.False(revocation.IsCompleted);
        }
        finally { release.TrySetResult(true); }
        var authorized = await reading;
        Assert.True(authorized.IsSuccess, authorized.Error);
        Assert.Equal(50m, authorized.Value!.Score);
        await revocation;
        var denied = await reader.WithPlayerSummary(campaign, player, id, fingerprint, PowerIndexContext.Conventional, result => Task.FromResult(result), ct);
        Assert.Equal("not_found", denied.Error);
        var revoked = await Read();
        Assert.Null(revoked.PowerIndexDisclosures);
        await Execute(gm, command); // A historical receipt must not restore the grant.
        Assert.Null((await Read()).PowerIndexDisclosures);
        await Execute(gm, command with { CommandId = Guid.NewGuid(), ExpectedRevision = revoked.Revision });
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.RevokeCharacter, TargetId: id, UserId: player.Id));
        await Execute(gm, new(Guid.NewGuid(), (await Read()).Revision, CampaignAction.AssignCharacter, TargetId: id, UserId: player.Id));
        Assert.Null((await Read()).PowerIndexDisclosures);
        Assert.Equal("not_found", (await reader.WithPlayerSummary(campaign, player, id, fingerprint, PowerIndexContext.Conventional, result => Task.FromResult(result), ct)).Error);
        await Execute(gm, command with { CommandId = Guid.NewGuid(), ExpectedRevision = (await Read()).Revision });
        foreach (var control in new[] { false, true })
        {
            var table = new CampaignCommand(Guid.NewGuid(), (await Read()).Revision, CampaignAction.Table,
                TableChange: new(TableAction.SetController, "Fixture controller change", CharacterId: id, UserId: player.Id, Control: control));
            var preview = await service.PreviewTable(campaign, gm, table, ct);
            Assert.True(preview.IsSuccess, preview.Error);
            await Execute(gm, table with { TableChange = table.TableChange! with { Approval = preview.Value!.Approval } });
            Assert.Null((await Read()).PowerIndexDisclosures);
        }
        Assert.Equal("not_found", (await reader.WithPlayerSummary(campaign, player, id, fingerprint, PowerIndexContext.Conventional, result => Task.FromResult(result), ct)).Error);
    }
}
