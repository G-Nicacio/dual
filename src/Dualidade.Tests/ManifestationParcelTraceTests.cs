using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class ManifestationParcelTraceTests
{
    [Fact]
    public void ResolvedImpactPreservesTypeNatureAndSourceThroughRoundTripAndHealing()
    {
        var sheet = CombatEngineTests.Sheet();
        var damage = CombatMath.Damage([new(DamageType.Physical, 20), new(DamageType.Radiant, 10, Direct: false)], [], [], 70).Value!;
        var source = new DamageComponentSource(CombatEngineTests.A, "reserved-instance", "reserved-definition", "v1", DamageSourceNature.Divine);
        var result = CombatImpactRules.ApplyResolved(sheet, damage, "impact", 4, sources: [source, null]);
        Assert.True(result.IsSuccess, result.Error);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(result.Value!.Sheet))!;
        var parcels = restored.Resources!.Health!.Parcels!;
        Assert.Equal(2, parcels.Length);
        Assert.Equal(new ImpactParcelTrace("impact", DamageType.Physical, true, source), parcels[0].Impact);
        Assert.Equal(new ImpactParcelTrace("impact", DamageType.Radiant, false), parcels[1].Impact);
        var heal = HealthRules.Apply(restored, new(HealthAction.Heal, 5, ParcelIds: [parcels[0].Id]), "heal", 5);
        Assert.True(heal.IsSuccess, heal.Error);
        var remaining = heal.Value!.Resources!.Health!.Parcels![0];
        Assert.Equal(15, remaining.Remaining);
        Assert.Equal(20, remaining.Applied);
        Assert.Equal(parcels[0].Impact, remaining.Impact);
        Assert.DoesNotContain("reserved-definition", JsonSerializer.Serialize(EnergyRules.Project(restored, false)));
        Assert.Contains("reserved-definition", JsonSerializer.Serialize(EnergyRules.Project(restored, true)));
    }

    [Fact]
    public void LegacyWoundHasNoInventedOriginAndKeepsOriginalJsonShape()
    {
        const string json = """{"Id":"old","Kind":0,"Origin":"legacy","Applied":5,"Remaining":5,"Restrictions":0,"GameTime":0}""";
        var parcel = JsonSerializer.Deserialize<HealthParcel>(json)!;
        Assert.Null(parcel.Impact);
        Assert.Equal(json, JsonSerializer.Serialize(parcel));
    }

    [Fact]
    public void CombatSessionCarriesKnownActorWithoutInferringNature()
    {
        var state = CombatEngineTests.Setup();
        var session = new CombatSession(state, CombatEngineTests.Encounter(state), Guid.NewGuid(), null);
        var damage = CombatMath.Damage([new(DamageType.Radiant, 10)], [], [], 70).Value!;
        CombatAttackResolution.ApplyDamage(session, CombatEngineTests.B, damage, "impact", source: new(CharacterId: CombatEngineTests.A));
        var parcel = Assert.Single(session.Sheet(CombatEngineTests.B).Resources!.Health!.Parcels!);
        var trace = Assert.IsType<ImpactParcelTrace>(parcel.Impact);
        var source = Assert.IsType<DamageComponentSource>(trace.Source);
        Assert.Equal(CombatEngineTests.A, source.CharacterId);
        Assert.Equal(DamageSourceNature.Unspecified, source.Nature);
        Assert.Equal(DamageType.Radiant, trace.Type);
    }
}

public sealed partial class ManifestationTransactionTests
{
    [PostgresFact]
    public async Task ManualEffectPersistsOnlyKnownSourceAndKeepsItReservedAcrossReplayAndCorrection()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db, [new(0, EffectOperation.Damage, "always", "Fixture", 3)]);
        var initial = await f.Read();
        const string id = "reserved-parcel-trace";
        var change = f.Activation(id) with { Action = AssetAction.ResolveManifestationImmediate, ImmediateTargets = [new(0, f.Caster)] };
        var command = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, TargetId: f.Caster, AssetChange: change);
        var used = await f.Service.Execute(f.Campaign, f.Master, command);
        Assert.True(used.IsSuccess, used.Error);
        var active = await f.Read();
        var instance = Instance(active);
        var parcel = Assert.Single(active.Characters.Single().Sheet!.Resources!.Health!.Parcels!);
        Assert.Equal(3, parcel.Applied);
        Assert.Equal(new ImpactParcelTrace(id + ":effect:0", Source: new(f.Caster, id, instance.DefinitionId, instance.DefinitionVersion)), parcel.Impact);
        var trace = Assert.IsType<ImpactParcelTrace>(parcel.Impact);
        Assert.Null(trace.Type);
        Assert.Null(trace.Direct);
        Assert.Equal(DamageSourceNature.Unspecified, trace.Source!.Nature);
        var gm = await ReadView(f, f.Master.Id);
        Assert.Equal(parcel.Impact, Assert.Single(gm.Characters.Single().Sheet!.Resources!.Private!.Health.Parcels!).Impact);
        var player = await ReadView(f, f.Player.Id);
        AssertReservedProjection(player, id);
        Assert.Null(player.Characters.Single().Sheet!.Resources!.Private);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, command)).IsSuccess);
        Assert.Equal(Snapshot(active), Snapshot(await f.Read()));
        await f.AssertRecords(command.CommandId, 1);
        await ExecuteTableCommand(f, new(TableAction.Pause, "Pausa de fixture"));
        await ExecuteTableCommand(f, new(TableAction.Correct, "Correção de fixture", CheckpointRevision: initial.Revision));
        var restored = await f.Read();
        Assert.Empty(restored.Characters.Single().Sheet!.Resources!.Health!.Parcels!);
        Assert.Equal(23, restored.Characters.Single().Sheet!.CurrentHp);
        await f.AssertRecords(command.CommandId, 1);
    }
}
