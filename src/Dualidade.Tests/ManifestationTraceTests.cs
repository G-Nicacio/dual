using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationTraceTests
{
    private static readonly Guid Caster = Guid.NewGuid(), Master = Guid.NewGuid(), Player = Guid.NewGuid();
    private static EnergyPolicy Policy() => new("fixture-payment", "Fixture", "test-1", EnergyCategory.Conventional, 20,
        SurchargeApplies: false, Source: "RESERVED_PAYMENT_FIXTURE");
    private static ManifestationDefinition Definition() => new("fixture-power", "test-1", "Fixture", "Public fixture", "Fixture mechanics",
        ManifestationCategory.Special, new(EntityKind.Character, SourceId: "fixture-origin"), new([], Eligible: true, Known: true),
        new(ActivationKind.Active), new(), new(), [new(0, EffectOperation.Manual, "manual", "Fixture effect")],
        "fixture", true, Visibility: AssetVisibility.Controller, EnergyPolicyIds: [Policy().Id]);

    private static CampaignState Fixture()
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 10000), CurrentHp = 23, CurrentEnergy = 100 };
        sheet = sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Policies: [Policy()]) };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
            [new(Caster, "Caster", "", "", "", false, null, Sheet: sheet)], [new(Caster, Player, true)], [], [], [], [], [], [],
            Timeline: new(), Assets: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition()])));
        return Apply(state, new(AssetAction.StartScope, Id: "fixture-scope"));
    }

    private static CampaignState Apply(CampaignState state, AssetChange change, Guid? commandId = null)
    {
        var result = AssetEngine.Apply(state, commandId ?? Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static AssetChange Activate(string id = "instance") => new(AssetAction.RecordManifestation, Id: id,
        CharacterId: Caster, DefinitionId: Definition().Id, ScopeId: "fixture-scope", Reason: "Fixture");

    [Fact]
    public void ActivationRecordsActualRevisionScopeOriginAndPaidPoliciesWithoutMutatingInput()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var command = Guid.NewGuid();
        var next = Apply(state, Activate(), command);
        var instance = Assert.Single(next.Assets!.Instances!);
        var trace = Assert.IsType<ManifestationActivationTrace>(instance.ActivationTrace);
        Assert.Equal(state.Id, trace.CampaignId);
        Assert.Equal(state.Revision, trace.BaseRevision);
        Assert.Equal(command, trace.CommandId);
        Assert.Equal("fixture-scope", trace.ScopeId);
        Assert.Equal(AssetEngine.Version, trace.RuleVersion);
        var definition = Assert.Single(state.Assets!.Catalog!.Manifestations!);
        Assert.Equal(definition.Origin, trace.Origin);
        Assert.Null(trace.ValidatedBondId);
        Assert.Equal(1, trace.FingerprintVersion);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition))), trace.DefinitionFingerprint);
        Assert.Equal(Policy(), Assert.Single(trace.PaymentPolicies));
        Assert.True(instance.OwnCostPaid > 0);
        Assert.Equal(100m - instance.OwnCostPaid, next.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal(command, next.Assets.History!.Last().CommandId);
    }

    [Fact]
    public void LaterCatalogAndPolicyChangesDoNotRewriteExistingActivation()
    {
        var state = Apply(Fixture(), Activate());
        var first = Assert.Single(state.Assets!.Instances!);
        var prior = JsonSerializer.Serialize(first.ActivationTrace);
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition() with { Version = "test-2" }])));
        var character = state.Characters.Single();
        var sheet = character.Sheet!;
        state = state with { Characters = [character with { Sheet = sheet with { Resources = sheet.Resources! with { Policies = [Policy() with { Version = "test-2", ReferenceCost = 30 }] } } }] };
        state = Apply(state, Activate("second"));
        var second = state.Assets!.Instances!.Single(i => i.Id == "second");
        Assert.Equal("test-1", second.DefinitionVersion);
        var secondTrace = Assert.IsType<ManifestationActivationTrace>(second.ActivationTrace);
        Assert.Equal(first.ActivationTrace!.DefinitionFingerprint, secondTrace.DefinitionFingerprint);
        Assert.Equal("test-2", Assert.Single(secondTrace.PaymentPolicies).Version);
        Assert.Equal(prior, JsonSerializer.Serialize(state.Assets.Instances!.Single(i => i.Id == first.Id).ActivationTrace));
    }

    [Fact]
    public void FailedPaymentOrRevisionDoesNotCreateTraceOrMutateInput()
    {
        var state = Fixture();
        var character = state.Characters.Single();
        state = state with { Characters = [character with { Sheet = character.Sheet! with { CurrentEnergy = 0 } }] };
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("insufficient_energy", AssetEngine.Apply(state, Guid.NewGuid(), Activate()).Error);
        Assert.Equal("manifestation_revision_pinned", AssetEngine.Apply(state, Guid.NewGuid(), Activate() with { DefinitionVersion = "unknown" }).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Empty(state.Assets!.Instances ?? []);
    }

    [Fact]
    public void LegacyJsonHasUnknownTraceAndNewTraceSurvivesRoundTripAndEnd()
    {
        var state = Apply(Fixture(), Activate());
        var instance = Assert.Single(state.Assets!.Instances!);
        var legacy = JsonNode.Parse(JsonSerializer.Serialize(instance))!.AsObject();
        Assert.True(legacy.Remove("ActivationTrace"));
        Assert.Null(JsonSerializer.Deserialize<ManifestationInstance>(legacy.ToJsonString())!.ActivationTrace);
        var restored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var trace = JsonSerializer.Serialize(instance.ActivationTrace);
        Assert.Equal(trace, JsonSerializer.Serialize(Assert.Single(restored.Assets!.Instances!).ActivationTrace));
        restored = Apply(restored, new(AssetAction.EndManifestation, Id: instance.Id));
        var ended = Assert.Single(restored.Assets!.Instances!);
        Assert.Equal(InstanceStatus.Ended, ended.Status);
        Assert.Equal(trace, JsonSerializer.Serialize(ended.ActivationTrace));
    }

    [Fact]
    public void TraceIsReservedEvenForControllerOfVisibleInstance()
    {
        var state = Apply(Fixture(), Activate());
        var player = AccessPolicy.Project(state, Player)!;
        Assert.Single(player.Assets!.Instances);
        Assert.Null(player.Assets.Private);
        var projected = JsonSerializer.Serialize(player);
        Assert.DoesNotContain("ActivationTrace", projected);
        Assert.DoesNotContain("RESERVED_PAYMENT_FIXTURE", projected);
        var master = AccessPolicy.Project(state, Master)!;
        Assert.NotNull(Assert.Single(master.Assets!.Private!.Instances!).ActivationTrace);
    }
}
