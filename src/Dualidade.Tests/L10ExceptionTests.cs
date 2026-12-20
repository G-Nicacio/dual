using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class L10ExceptionTests
{
    public static ArbitrationEvidence Evidence => new("PRIVATE_L10_SOURCE", "1", "Decisão explícita sintética", "Até restauração ou expiração", "Restaurar a propriedade pelo comando autorizado");
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void R004AmbientHasFullControlWithoutSurchargeOrPersonalDebit(int control)
    {
        var sheet = Sheet() with { CurrentEnergy = 0 };
        sheet = sheet with { Resources = sheet.Resources! with { ControlLevel = control, ManifestationOverloads = [new("ambient", 12)], Overload = 7 } };
        var policy = new EnergyPolicy("ambient", "Fonte sintética", "1", EnergyCategory.Conventional, 20, Origin: EnergyOrigin.Ambient, AmbientApproved: true, Source: "Fixture");
        var before = JsonSerializer.Serialize(sheet);
        Assert.Equal(20, EnergyRules.KnownCost(sheet, policy));
        sheet = sheet with { Resources = sheet.Resources! with { Policies = [policy] } };
        Assert.True(CombatValidation.Payment(sheet, [policy.Id], false).IsSuccess);
        before = JsonSerializer.Serialize(sheet);
        var paid = EnergyRules.Pay(sheet, [policy], false, 0);
        Assert.True(paid.IsSuccess, paid.Error); Assert.Equal(20, paid.Value!.AmbientCost);
        Assert.Equal(0, paid.Value.OwnCost); Assert.Equal(0, paid.Value.Sheet.CurrentEnergy);
        Assert.Equal(sheet.Resources.ManifestationOverloads, paid.Value.Sheet.Resources!.ManifestationOverloads);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.Equal("ambient_payment_requires_approval", EnergyRules.Pay(sheet, [policy with { AmbientApproved = false }], false, 0).Error);
        Assert.False(EnergyRules.ValidatePolicy(policy with { EcoEligible = true }).IsSuccess);
    }
    [Fact]
    public void R004PureAmbientCriticalCannotGenerateEchoOrCreditPersonalEnergy()
    {
        var a = Sheet() with { CurrentEnergy = 0 };
        a = a with { Resources = a.Resources! with { ControlLevel = 0, Policies = [new("ambient", "Fonte sintética", "1", EnergyCategory.Conventional, 20, Origin: EnergyOrigin.Ambient, AmbientApproved: true, Source: "Fixture")] } };
        var state = Setup(a, Sheet(1000), Profile(A, Attack(damage: 1) with { EchoEligible = true, EnergyPolicyIds = ["ambient"] }));
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        state = Do(state, new(CombatAction.React, ActorId: B, AuthorizeFirstEcho: true, PhysicalRolls: [new(20, 20)]));
        Assert.False(Encounter(state).Events!.Single(e => e.Kind == "attack").Echo);
        Assert.Equal(0, Character(state, A).CurrentEnergy);
        Assert.NotEqual(true, Character(state, A).Secrets.Access?.FirstEcho);
    }
    [Fact]
    public void AmbientQuoteDoesNotBorrowOrChangeSharedPersonalOverload()
    {
        var own = new EnergyPolicy("own", "Própria", "1", EnergyCategory.Conventional, 10, true, IgnoreLimit: true, Source: "Fixture", ManifestationId: "shared");
        var ambient = own with { Id = "ambient", Origin = EnergyOrigin.Ambient, AmbientApproved = true };
        var sheet = Sheet(); sheet = sheet with { Resources = sheet.Resources! with { Policies = [own, ambient], ManifestationOverloads = [new("shared", 4)] } };
        Assert.Equal(20, EnergyRules.KnownCost(sheet, own)); Assert.Equal(10, EnergyRules.KnownCost(sheet, ambient));
        Assert.Equal(0, EnergyRules.Project(sheet, false).Policies.Single(p => p.Id == "ambient").Overload);
        var paid = EnergyRules.Pay(sheet, [ambient], false, 0); Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal(sheet.CurrentEnergy, paid.Value!.Sheet.CurrentEnergy); Assert.Equal(4, EnergyRules.OverloadFor(paid.Value.Sheet.Resources!, own));
    }
    [Fact]
    public void AuditIdIsNeverMistakenForCommandAndLegacyCorrelationRemainsUnknown()
    {
        var gm = Guid.NewGuid(); var command = Guid.NewGuid(); var auditId = Guid.NewGuid(); var correctionId = Guid.NewGuid();
        var state = PropertyFixture() with
        {
            Members = [new(gm, CampaignRole.GameMaster)],
            Audit = [new(auditId, 1, gm, "Assets", null, DateTimeOffset.UnixEpoch, Arbitration: Evidence, CommandId: command),
                new(command, 2, gm, "Assets", null, DateTimeOffset.UnixEpoch, Arbitration: Evidence)],
            Table = new(Corrections: [new(correctionId, 0, 2, [auditId], "Fixture")])
        };
        var views = AccessPolicy.Project(state, gm)!.Assets!.ArbitrationAudit!;
        Assert.Empty(views[0].RevertedByCorrections!); Assert.Null(views[1].RevertedByCorrections);
        state = state with { Table = new(Corrections: [new(correctionId, 0, 2, [command], "Fixture")]) };
        Assert.Equal(new[] { correctionId }, AccessPolicy.Project(state, gm)!.Assets!.ArbitrationAudit![0].RevertedByCorrections);
        state = state with { Table = new(Corrections: [new(correctionId, 2, 3, [command], "Outro trecho")]) };
        Assert.Empty(AccessPolicy.Project(state, gm)!.Assets!.ArbitrationAudit![0].RevertedByCorrections!);
    }
    public static CampaignState PropertyFixture()
    {
        var s = Setup();
        return s with
        {
            Assets = new(Catalog: new(Properties: [new("armor-class", "1", "CA sintética", PropertyType.Number, "CA", [EntityKind.Character], EraseBehavior.Unavailable, "Fixture", Minimum: 0)]),
            Properties: [new("ca", B.ToString(), EntityKind.Character, "armor-class", "1", Value: new(Number: 15))],
            Conquests: [new("conquest", "synthetic-soul", "ca", "Fixture", 0)])
        };
    }
    [Fact]
    public void C014ZeroExpiresAndErasureDoesNotBecomeZeroOrGuaranteeNaturalOne()
    {
        var s = PropertyFixture();
        var original = CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.NewGuid(), null), B);
        s = AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "ca", PropertyAction: PropertyAction.Write, Value: new(Number: 0), ExpiresAt: 10, Reason: "Fixture", Arbitration: Evidence)).Value!;
        Assert.Equal(new DefenseValues(0, 0, 0, 0), CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.NewGuid(), null), B));
        Assert.False(CombatMath.Hit(1, 1000, 0));
        var advanced = ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture"));
        Assert.True(advanced.IsSuccess, advanced.Error); s = advanced.Value!;
        Assert.Equal(original, CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.NewGuid(), null), B));
        var erased = AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "ca", Reason: "Fixture")).Value!;
        Assert.Null(PropertyRules.Read(erased, erased.Assets!.Properties!.Single()));
        Assert.Equal(original, CombatAttackResolution.Defenses(new(erased, Encounter(erased), Guid.NewGuid(), null), B));
    }
    [Fact]
    public void ArbitrationEvidenceIsPrivateAndCannotMakeAnInvalidOperationValid()
    {
        var gm = Guid.NewGuid(); var player = Guid.NewGuid(); var s = PropertyFixture();
        s = s with { Members = [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)], Access = [new(B, player, true)] };
        var change = new AssetChange(AssetAction.ChangeProperty, Id: "ca", PropertyAction: PropertyAction.Write, Value: new(Number: 0), Reason: "Fixture", Arbitration: Evidence);
        var before = JsonSerializer.Serialize(s);
        var result = AssetEngine.Apply(s, Guid.NewGuid(), change); Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(s)); Assert.Equal(Evidence, result.Value!.Assets!.History!.Last().Arbitration);
        Assert.DoesNotContain("PRIVATE_L10_SOURCE", JsonSerializer.Serialize(AccessPolicy.Project(result.Value, player)));
        Assert.Contains("PRIVATE_L10_SOURCE", JsonSerializer.Serialize(AccessPolicy.Project(result.Value, gm)));
        Assert.Equal("invalid_arbitration_evidence", AssetEngine.Apply(s, Guid.NewGuid(), change with { Arbitration = Evidence with { Revision = "" } }).Error);
        Assert.Equal("invalid_property_value", AssetEngine.Apply(s, Guid.NewGuid(), change with { Value = new(Text: "script()") }).Error);
    }
}
