using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class AvatarAcquisitionTests
{
    private static SheetState Mortal(CharacterClass characterClass = CharacterClass.Martial) => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "RESERVED_AVATAR_FIXTURE"),
        HistoricalClass = characterClass,
        Secrets = new(EnergyStock: 10000, AvatarAspect: "Aspecto reservado"),
        CurrentHp = 23,
        CurrentEnergy = 17
    };

    private static AvatarAcquisition Acquisition(string moment = "Nascimento (fixture)") => new(Guid.NewGuid(), moment, "RESERVED_AVATAR_FIXTURE");

    [Fact]
    public void ExplicitAcquisitionUnlocksOnlyTheExistingClassCap()
    {
        foreach (var characterClass in Enum.GetValues<CharacterClass>())
        {
            var sheet = Mortal(characterClass);
            var acquisition = Acquisition();
            var before = SheetRules.Cap(sheet);
            var result = AvatarAcquisitionRules.Prepare(sheet, acquisition);
            Assert.True(result.IsSuccess, result.Error);
            var candidate = result.Value!;
            Assert.Equal(characterClass == CharacterClass.Martial ? 4 : 6, before);
            Assert.Equal(characterClass == CharacterClass.Martial ? 6 : 10, SheetRules.Cap(candidate));
            Assert.Equal(characterClass, SheetRules.Class(candidate));
            Assert.Equal(acquisition, candidate.AvatarAcquisition);
            Assert.Equal(sheet, candidate with { AvatarAcquisition = null });
            Assert.Equal(SheetRules.HpMaximum(sheet), SheetRules.HpMaximum(candidate));
            Assert.Equal(SheetRules.HasSupernaturalAccess(sheet), SheetRules.HasSupernaturalAccess(candidate));
            Assert.Null(sheet.AvatarAcquisition);
        }
    }

    [Fact]
    public void MortalHybridKeepsOriginStageAndExplicitLaterMoment()
    {
        var sheet = Mortal() with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "fixture") };
        var acquisition = Acquisition("Evento posterior ao nascimento (fixture)");
        var result = AvatarAcquisitionRules.Prepare(sheet, acquisition);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(sheet.RacialIdentity, result.Value!.RacialIdentity);
        Assert.Equal(acquisition, result.Value!.AvatarAcquisition);
        Assert.Equal(sheet.Secrets, result.Value!.Secrets);
    }

    [Fact]
    public void UnknownAndExcludedOriginsCannotAcquireCondition()
    {
        RacialIdentity?[] identities =
        [
            null,
            new(null, RacialEnergyNature.Human, null, "fixture"),
            new(RacialOrigin.PureDemon, null, null, "fixture"),
            new(RacialOrigin.PureGoddess, null, null, "fixture"),
            new(RacialOrigin.Profane, null, null, "fixture")
        ];
        foreach (var identity in identities)
        {
            var sheet = Mortal() with { RacialIdentity = identity };
            Assert.Equal("avatar_origin_not_confirmed", AvatarAcquisitionRules.Prepare(sheet, Acquisition()).Error);
            Assert.Null(sheet.AvatarAcquisition);
            Assert.Equal(4, SheetRules.Cap(sheet));
        }
    }

    [Fact]
    public void LegacyFlagRetainsCapWithoutFabricatedMomentOrSecondAcquisition()
    {
        var sheet = Mortal() with { Secrets = new(Access: new(Avatar: true), EnergyStock: 10000) };
        var json = JsonSerializer.Serialize(sheet);
        Assert.DoesNotContain("AvatarAcquisition", json);
        Assert.Equal(6, SheetRules.Cap(sheet));
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(sheet, Acquisition()).Error);
        Assert.Null(JsonSerializer.Deserialize<SheetState>(json)!.AvatarAcquisition);
    }

    [Fact]
    public void InvalidEvidenceAndRepeatAcquisitionDoNotRewriteTheCondition()
    {
        var sheet = Mortal();
        var evidence = Acquisition();
        foreach (var invalid in new[] { evidence with { CommandId = Guid.Empty }, evidence with { Moment = " " }, evidence with { Source = "" } })
        {
            Assert.Equal("invalid_avatar_acquisition", AvatarAcquisitionRules.Prepare(sheet, invalid).Error);
            Assert.Equal("invalid_avatar_acquisition", SheetRules.Validate(sheet with { AvatarAcquisition = invalid }).Error);
        }
        var result = AvatarAcquisitionRules.Prepare(sheet, evidence);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(candidate, evidence).Error);
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(candidate, Acquisition("outro momento")).Error);
        Assert.Equal(evidence, candidate.AvatarAcquisition);
    }

    [Fact]
    public void AcquisitionRoundTripsWithoutPublicProjectionOrHistoryLeak()
    {
        var sheet = Mortal();
        var result = AvatarAcquisitionRules.Prepare(sheet, Acquisition());
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(candidate))!;
        Assert.Equal(candidate.AvatarAcquisition, restored.AvatarAcquisition);
        Assert.True(SheetRules.Validate(restored).IsSuccess);
        Assert.Equal(candidate.AvatarAcquisition, SheetRules.Project(restored, true).Private!.AvatarAcquisition);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(sheet, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
    }

    [Fact]
    public void OrdinaryProfileAndLegacyConfigurationPreserveAcquisition()
    {
        var result = AvatarAcquisitionRules.Prepare(Mortal(), Acquisition());
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var edited = SheetRules.Change(candidate, new(SheetAction.EditProfile, Profile: new(ApparentRace: "Humano")), true, [], null);
        Assert.True(edited.IsSuccess, edited.Error);
        var configured = SheetRules.Change(edited.Value!, new(SheetAction.Configure, Secrets: candidate.Secrets with { RealRace = "Rótulo" }, Reason: "Fixture"), true, [], null);
        Assert.True(configured.IsSuccess, configured.Error);
        Assert.Equal(candidate.AvatarAcquisition, configured.Value!.AvatarAcquisition);
        Assert.Equal(candidate.RacialIdentity, configured.Value!.RacialIdentity);
        Assert.Equal(6, SheetRules.Cap(configured.Value!));
    }

    [Fact]
    public void LegacyConfigurationCannotGrantOrRemoveAvatar()
    {
        var sheet = Mortal();
        var grant = new SheetChange(SheetAction.Configure, Secrets: sheet.Secrets with { Access = new(Avatar: true) }, Reason: "Fixture");
        Assert.Equal("avatar_requires_acquisition", SheetRules.Change(sheet, grant, true, [], null).Error);
        var legacy = sheet with { Secrets = grant.Secrets! };
        Assert.Equal("avatar_cannot_be_revoked", SheetRules.Change(legacy, grant with { Secrets = sheet.Secrets }, true, [], null).Error);
        Assert.Equal("avatar_cannot_be_revoked", SheetRules.Change(legacy, grant with { Secrets = sheet.Secrets with { Access = new(Avatar: false) } }, true, [], null).Error);
        Assert.True(SheetRules.Change(legacy, grant, true, [], null).IsSuccess);
        Assert.Equal(6, SheetRules.Cap(legacy));
    }

    [Fact]
    public void ReservedAcquisitionInputDoesNotAlterLegacyCommandFingerprintOrBypassApplication()
    {
        Assert.DoesNotContain("AvatarMoment", JsonSerializer.Serialize(new SheetChange(SheetAction.Initialize)));
        var change = new SheetChange(SheetAction.AcquireAvatar, Reason: "Fixture", AvatarMoment: "Nascimento");
        Assert.Equal(change, JsonSerializer.Deserialize<SheetChange>(JsonSerializer.Serialize(change)));
        Assert.Equal("invalid_command", SheetRules.Change(Mortal(), change, true, [], null).Error);
        Assert.Equal("forbidden", SheetRules.Change(Mortal(), change, false, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(Mortal(), new(SheetAction.EditProfile, AvatarMoment: "Fixture"), true, [], null).Error);
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task AvatarAcquisitionIsPrivateAtomicIrreversibleAndIdempotent()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var first = await f.Read();
        var grant = new CampaignCommand(Guid.NewGuid(), first.Revision, CampaignAction.ChangeSheet, TargetId: f.Caster,
            SheetChange: new(SheetAction.AcquireAvatar, Reason: "RESERVED_AVATAR_FIXTURE", AvatarMoment: "Nascimento de fixture"));
        Assert.Equal("avatar_origin_not_confirmed", (await f.Service.PreviewSheet(f.Campaign, f.Master, grant)).Error);
        Assert.Equal("avatar_origin_not_confirmed", (await f.Service.Execute(f.Campaign, f.Master, grant)).Error);
        await f.AssertRecords(grant.CommandId, 0);
        await f.Execute(CampaignAction.ChangeSheet, f.Caster, sheet: new(SheetAction.RecordRacialIdentity,
            Reason: "Origem de fixture", RacialIdentity: new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture")));
        var before = await f.Read();
        var snapshot = Snapshot(before);
        var original = Assert.Single(before.Characters);
        grant = grant with { CommandId = Guid.NewGuid(), ExpectedRevision = before.Revision };
        var stream = new ProjectionStream("avatar-reserved");
        Assert.NotNull(stream.Next(await ReadView(f, f.Player.Id)));
        var preview = await f.Service.PreviewSheet(f.Campaign, f.Master, grant);
        Assert.True(preview.IsSuccess, preview.Error);
        var evidence = new AvatarAcquisition(grant.CommandId, "Nascimento de fixture", "RESERVED_AVATAR_FIXTURE");
        Assert.Equal(evidence, preview.Value!.Private!.AvatarAcquisition);
        Assert.Equal(6, preview.Value!.Private!.LevelCap);
        var player = grant with { ExpectedRevision = original.Revision };
        Assert.Equal("forbidden", (await f.Service.PreviewSheet(f.Campaign, f.Player, player)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, player)).Error);
        var mixed = grant with { SheetChange = grant.SheetChange! with { CurrentHp = 1 } };
        Assert.Equal("invalid_avatar_acquisition", (await f.Service.PreviewSheet(f.Campaign, f.Master, mixed)).Error);
        Assert.Equal("invalid_avatar_acquisition", (await f.Service.Execute(f.Campaign, f.Master, mixed)).Error);
        Assert.Equal(snapshot, Snapshot(await f.Read()));
        await RejectOutbox(f, grant, snapshot);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, grant)));
        Assert.All(attempts, attempt => Assert.True(attempt.IsSuccess, attempt.Error));
        var after = await f.Read();
        var character = Assert.Single(after.Characters);
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(original.Revision, character.Revision);
        Assert.Equal(JsonSerializer.Serialize(original.Sheet! with { AvatarAcquisition = evidence }), JsonSerializer.Serialize(character.Sheet));
        Assert.Equal(evidence, Assert.Single((await ReadView(f, f.Master.Id)).Characters).Sheet!.Private!.AvatarAcquisition);
        Assert.Null(stream.Next(await ReadView(f, f.Player.Id)));
        await f.AssertRecords(grant.CommandId, 1);
        Assert.Equal("avatar_already_recorded_or_legacy", (await f.Service.Execute(f.Campaign, f.Master,
            grant with { CommandId = Guid.NewGuid(), ExpectedRevision = after.Revision })).Error);
        await ExecuteTableCommand(f, new(TableAction.Pause, "Pausa de fixture"));
        var paused = await f.Read();
        var correction = new CampaignCommand(Guid.NewGuid(), paused.Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Tentativa de remover Avatar", CheckpointRevision: before.Revision));
        Assert.Equal("avatar_correction_barrier", (await f.Service.PreviewTable(f.Campaign, f.Master, correction)).Error);
        Assert.Equal("avatar_correction_barrier", (await f.Service.Execute(f.Campaign, f.Master, correction)).Error);
        Assert.Equal(Snapshot(paused), Snapshot(await f.Read()));
        await f.AssertRecords(correction.CommandId, 0);
    }
}
