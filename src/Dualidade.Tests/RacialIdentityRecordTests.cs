using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class RacialIdentityRecordTests
{
    private static readonly RacialIdentity Identity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic,
        HybridStage.Conflict, "RESERVED_RACIAL_RECORD_FIXTURE");

    [Fact]
    public void InitialRecordPreservesEverythingExceptConfirmedIdentity()
    {
        var original = SheetRules.Create() with { HistoricalClass = null, CurrentHp = 23, CurrentEnergy = 17 };
        var change = new SheetChange(SheetAction.RecordRacialIdentity, Reason: "Fixture", RacialIdentity: Identity);
        var result = SheetRules.Change(original, change, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(original with { RacialIdentity = Identity }, result.Value);
        Assert.Null(result.Value!.AscensionUsage);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(result.Value!, false)));
        Assert.DoesNotContain("RacialIdentity", JsonSerializer.Serialize(new SheetChange(SheetAction.Initialize)));
        Assert.Equal(Identity, JsonSerializer.Deserialize<SheetChange>(JsonSerializer.Serialize(change))!.RacialIdentity);
    }

    [Fact]
    public void InitialRecordRejectsOtherWritersReplacementAndMixedChanges()
    {
        var original = SheetRules.Create();
        var change = new SheetChange(SheetAction.RecordRacialIdentity, Reason: "Fixture", RacialIdentity: Identity);
        Assert.Equal("forbidden", SheetRules.Change(original, change, false, [], null).Error);
        Assert.Equal("invalid_racial_identity_record", SheetRules.Change(original, change with { Reason = null }, true, [], null).Error);
        Assert.Equal("invalid_racial_identity_record", SheetRules.Change(original, change with { CurrentHp = 1 }, true, [], null).Error);
        Assert.Equal("invalid_racial_identity", SheetRules.Change(original, change with { RacialIdentity = Identity with { Origin = RacialOrigin.Human } }, true, [], null).Error);
        Assert.Equal("racial_identity_already_recorded", SheetRules.Change(original with { RacialIdentity = Identity }, change, true, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(original, new(SheetAction.EditProfile, RacialIdentity: Identity), true, [], null).Error);
        Assert.Null(original.RacialIdentity);
    }

    [Fact]
    public void InitialInactiveFormPreservesKnownAndUnknownBudgetWithoutPublicDisclosure()
    {
        foreach (var usage in new AscensionUsage?[] { null, new(0), new(2), new(3) })
        {
            var original = SheetRules.Create() with { RacialIdentity = Identity, AscensionUsage = usage, CurrentHp = 23, CurrentEnergy = 17 };
            var change = new SheetChange(SheetAction.RecordInactiveAscension, Reason: "Forma inativa confirmada");
            var result = SheetRules.Change(original, change, true, [], null);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(original with { ConventionalAscensionActive = false }, result.Value);
            Assert.Equal(AscensionBudgetRules.Describe(original), AscensionBudgetRules.Describe(result.Value!));
            Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(result.Value!, false)));
            Assert.False(SheetRules.Project(result.Value!, true).Private!.ConventionalAscensionActive);
            Assert.Equal("ascension_form_already_recorded", SheetRules.Change(result.Value!, change, true, [], null).Error);
        }
    }

    [Fact]
    public void InactiveFormRecordRejectsUnauthorizedMixedActiveAndNonFiniteStates()
    {
        var original = SheetRules.Create() with { RacialIdentity = Identity, AscensionUsage = new(2) };
        var change = new SheetChange(SheetAction.RecordInactiveAscension, Reason: "Fixture");
        Assert.Equal("forbidden", SheetRules.Change(original, change, false, [], null).Error);
        Assert.Equal("invalid_ascension_form_record", SheetRules.Change(original, change with { Reason = null }, true, [], null).Error);
        Assert.Equal("invalid_ascension_form_record", SheetRules.Change(original, change with { CurrentHp = 1 }, true, [], null).Error);
        Assert.Equal("ascension_form_already_recorded", SheetRules.Change(original with { ConventionalAscensionActive = true }, change, true, [], null).Error);
        Assert.Equal("ascension_form_already_recorded", SheetRules.Change(original with { ConventionalAscensionActive = false, AscensionRound = new("fixture", 1) }, change, true, [], null).Error);
        foreach (var stage in new HybridStage?[] { null, HybridStage.Unawareness, HybridStage.Assimilation })
            Assert.Equal("invalid_conventional_ascension", SheetRules.Change(original with { RacialIdentity = Identity with { Stage = stage }, AscensionUsage = null }, change, true, [], null).Error);
        Assert.Equal("invalid_conventional_ascension", SheetRules.Change(original with { RacialIdentity = null, AscensionUsage = null }, change, true, [], null).Error);
    }

    [Fact]
    public void InitialUsageRequiresExplicitKnownFiniteBudgetAndDoesNotChangePublicSheet()
    {
        var original = SheetRules.Create() with { RacialIdentity = Identity, CurrentHp = 23, CurrentEnergy = 17 };
        var change = new SheetChange(SheetAction.RecordAscensionUsage, Reason: "Uso confirmado", AscensionUsage: new(2));
        var result = SheetRules.Change(original, change, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(original with { AscensionUsage = new(2) }, result.Value);
        Assert.Equal(1, AscensionBudgetRules.Describe(result.Value!).RemainingRounds);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(result.Value!, false)));
        Assert.Equal("forbidden", SheetRules.Change(original, change, false, [], null).Error);
        Assert.Equal("invalid_ascension_usage_record", SheetRules.Change(original, change with { Reason = null }, true, [], null).Error);
        Assert.Equal("invalid_ascension_usage_record", SheetRules.Change(original, change with { CurrentHp = 1 }, true, [], null).Error);
        Assert.Equal("invalid_ascension_usage", SheetRules.Change(original, change with { AscensionUsage = new(4) }, true, [], null).Error);
        Assert.Equal("invalid_ascension_usage", SheetRules.Change(original with { RacialIdentity = null }, change, true, [], null).Error);
        Assert.Equal("ascension_usage_already_recorded", SheetRules.Change(result.Value!, change with { AscensionUsage = new(0) }, true, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(original, new(SheetAction.EditProfile, AscensionUsage: new(0)), true, [], null).Error);
        Assert.DoesNotContain("AscensionUsage", JsonSerializer.Serialize(new SheetChange(SheetAction.Initialize)));
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task RacialIdentityRecordIsPrivateAtomicAndIdempotent()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var before = await f.Read();
        var snapshot = Snapshot(before);
        var original = Assert.Single(before.Characters);
        var stream = new ProjectionStream("racial-identity-record");
        var playerBefore = await ReadView(f, f.Player.Id);
        Assert.NotNull(stream.Next(playerBefore));
        var identity = new RacialIdentity(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "RESERVED_RACIAL_RECORD_FIXTURE");
        var input = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.RecordRacialIdentity, Reason: "Fixture reservada", RacialIdentity: identity));
        var preview = await f.Service.PreviewSheet(f.Campaign, f.Master, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(identity, preview.Value!.Private!.RacialIdentity);
        var playerInput = input with { ExpectedRevision = original.Revision };
        Assert.Equal("forbidden", (await f.Service.PreviewSheet(f.Campaign, f.Player, playerInput)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, playerInput)).Error);
        var wrongAction = input with { SheetChange = new(SheetAction.Initialize, RacialIdentity: identity) };
        Assert.Equal("invalid_command", (await f.Service.PreviewSheet(f.Campaign, f.Master, wrongAction)).Error);
        Assert.Equal("invalid_command", (await f.Service.Execute(f.Campaign, f.Master, wrongAction)).Error);
        Assert.Equal(snapshot, Snapshot(await f.Read()));
        await f.AssertRecords(input.CommandId, 0);
        await RejectOutbox(f, input, snapshot);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, input)));
        Assert.All(attempts, a => Assert.True(a.IsSuccess, a.Error));
        var after = await f.Read();
        var character = Assert.Single(after.Characters);
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(original.Revision, character.Revision);
        Assert.Equal(JsonSerializer.Serialize(original.Sheet! with { RacialIdentity = identity }), JsonSerializer.Serialize(character.Sheet));
        Assert.Equal(identity, Assert.Single((await ReadView(f, f.Master.Id)).Characters).Sheet!.Private!.RacialIdentity);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master, input with
        {
            SheetChange = input.SheetChange! with { RacialIdentity = identity with { Source = "Outra fonte" } }
        })).Error);
        Assert.Equal("stale_revision", (await f.Service.Execute(f.Campaign, f.Master, input with { CommandId = Guid.NewGuid() })).Error);
        await f.AssertRecords(input.CommandId, 1);
        Assert.Equal(Snapshot(after), Snapshot(await f.Read()));

        var usage = new CampaignCommand(Guid.NewGuid(), after.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.RecordAscensionUsage, Reason: "Uso confirmado", AscensionUsage: new(2)));
        var usagePreview = await f.Service.PreviewSheet(f.Campaign, f.Master, usage);
        Assert.True(usagePreview.IsSuccess, usagePreview.Error);
        Assert.Equal(new AscensionUsage(2), usagePreview.Value!.Private!.AscensionUsage);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, usage with { ExpectedRevision = character.Revision })).Error);
        Assert.Equal(Snapshot(after), Snapshot(await f.Read()));
        await RejectOutbox(f, usage, Snapshot(after));
        var recorded = await f.Service.Execute(f.Campaign, f.Master, usage);
        Assert.True(recorded.IsSuccess, recorded.Error);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, usage)).IsSuccess);
        var final = await f.Read();
        Assert.Equal(after.Revision + 1, final.Revision);
        Assert.Equal(character.Revision, Assert.Single(final.Characters).Revision);
        Assert.Equal(new AscensionUsage(2), Assert.Single(final.Characters).Sheet!.AscensionUsage);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await f.AssertRecords(usage.CommandId, 1);

        var form = new CampaignCommand(Guid.NewGuid(), final.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.RecordInactiveAscension, Reason: "Forma inativa confirmada"));
        var formPreview = await f.Service.PreviewSheet(f.Campaign, f.Master, form);
        Assert.True(formPreview.IsSuccess, formPreview.Error);
        Assert.False(formPreview.Value!.Private!.ConventionalAscensionActive);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, form with { ExpectedRevision = character.Revision })).Error);
        Assert.Equal(Snapshot(final), Snapshot(await f.Read()));
        await RejectOutbox(f, form, Snapshot(final));
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, form)).IsSuccess);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, form)).IsSuccess);
        var afterForm = await f.Read();
        Assert.Equal(final.Revision + 1, afterForm.Revision);
        var saved = Assert.Single(afterForm.Characters);
        Assert.Equal(character.Revision, saved.Revision);
        Assert.Equal(JsonSerializer.Serialize(Assert.Single(final.Characters).Sheet! with { ConventionalAscensionActive = false }), JsonSerializer.Serialize(saved.Sheet));
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await f.AssertRecords(form.CommandId, 1);
    }
}
