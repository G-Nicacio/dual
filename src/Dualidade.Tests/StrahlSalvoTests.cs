using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlSalvoTests
{
    private const string Salven = "fixture-salven", Splitter = "fixture-splitter";
    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-000000000099");
    private static SheetState Source(decimal energy = 250000, SheetState? source = null)
    {
        var sheet = source ?? Caster(1000);
        var resources = sheet.Resources!;
        return sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 10000000 },
            CurrentEnergy = energy,
            Resources = resources with
            {
                Policies = [.. resources.Policies ?? [],
                    new(Salven, "Fixture salva", "test-1", EnergyCategory.Strahl, 5000, IgnoreLimit: true, Source: "Fixture", ManifestationId: Salven),
                    new(Splitter, "Fixture fragmentada", "test-1", EnergyCategory.Strahl, 4500, IgnoreLimit: true, Source: "Fixture", ManifestationId: Splitter)]
            }
        };
    }
    private static Result<StrahlSalvoCandidate> Prepare(SheetState sheet, StrahlSalvoKind kind, Guid[]? targets,
        bool amplified = false, TalentDefinition[]? catalog = null, bool crimson = false) =>
        StrahlSalvoRules.Prepare(sheet, kind, A, targets, kind == StrahlSalvoKind.Salvenstrahl ? Salven : Splitter,
            kind == StrahlSalvoKind.Salvenstrahl ? Salven : Splitter, 0, catalog, amplified, crimson);

    [Theory]
    [InlineData(StrahlSalvoKind.Salvenstrahl, 1, 5000)]
    [InlineData(StrahlSalvoKind.Salvenstrahl, 3, 23750)]
    [InlineData(StrahlSalvoKind.Salvenstrahl, 5, 65937.5)]
    [InlineData(StrahlSalvoKind.Splitterstrahl, 1, 4500)]
    [InlineData(StrahlSalvoKind.Splitterstrahl, 3, 21375)]
    [InlineData(StrahlSalvoKind.Splitterstrahl, 5, 59343.75)]
    public void GeometricReferenceRetainsFractions(StrahlSalvoKind kind, int count, decimal expected)
    {
        var result = StrahlSalvoRules.Reference(kind, count); Assert.True(result.IsSuccess, result.Error); Assert.Equal(expected, result.Value);
        Assert.Equal(expected * 1.5m, StrahlSalvoRules.Reference(kind, count, true).Value);
    }

    [Fact]
    public void InvalidAndUnrepresentableCountsFailWithoutAllocation()
    {
        Assert.Equal("invalid_strahl_salvo", StrahlSalvoRules.Reference(StrahlSalvoKind.Salvenstrahl, 0).Error);
        Assert.Equal("invalid_strahl_salvo", StrahlSalvoRules.Reference((StrahlSalvoKind)99, 1).Error);
        Assert.Equal("numeric_overflow", StrahlSalvoRules.Reference(StrahlSalvoKind.Salvenstrahl, int.MaxValue).Error);
        Assert.Equal("numeric_overflow", StrahlSalvoRules.Reference(StrahlSalvoKind.Splitterstrahl, int.MaxValue).Error);
    }

    [Fact]
    public void OneTargetVersusOrderedFreeDistribution()
    {
        var sheet = Source();
        Assert.Equal("invalid_strahl_salvo_targets", Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B, C]).Error);
        Assert.Equal("invalid_strahl_salvo_targets", Prepare(sheet, StrahlSalvoKind.Splitterstrahl, [B, A]).Error);
        Assert.Equal("invalid_strahl_salvo_targets", Prepare(sheet, StrahlSalvoKind.Splitterstrahl, [Guid.Empty]).Error);
        Assert.Equal("invalid_strahl_salvo_targets", Prepare(sheet, StrahlSalvoKind.Salvenstrahl, []).Error);
        Guid[] targets = [B, C, B];
        var result = Prepare(sheet, StrahlSalvoKind.Splitterstrahl, targets); Assert.True(result.IsSuccess, result.Error);
        targets[0] = C;
        Assert.Equal(new[] { B, C, B }, result.Value!.Targets); Assert.Equal(400, result.Value.DamagePerBeam);
    }

    [Fact]
    public void WholeSalvoUsesOnePaymentOneOverloadAndFinalCeil()
    {
        var sheet = Source(); var before = JsonSerializer.Serialize(sheet);
        var result = Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B, B, B, B, B]); Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!; var paid = candidate.Payment;
        Assert.Equal(65937.5m, candidate.ReferenceCost); Assert.Equal(82422, paid.OwnCost);
        Assert.Equal(250000 - 82422, paid.Sheet.CurrentEnergy); Assert.Equal(0, paid.VitalCost); Assert.Equal(sheet.CurrentHp, paid.Sheet.CurrentHp);
        Assert.Equal(1, Assert.Single(paid.Sheet.Resources!.ManifestationOverloads!).Accumulations);
        Assert.Equal(5000, paid.Sheet.Resources!.Policies!.Single(p => p.Id == Salven).ReferenceCost);
        Assert.Equal(before, JsonSerializer.Serialize(sheet)); Assert.True(EnergyRules.Validate(paid.Sheet).IsSuccess);
        var next = Prepare(paid.Sheet, StrahlSalvoKind.Splitterstrahl, [B, C, B]); Assert.True(next.IsSuccess, next.Error);
        Assert.Equal(26719, next.Value!.Payment.OwnCost);
        var again = Prepare(next.Value.Payment.Sheet, StrahlSalvoKind.Salvenstrahl, [B]); Assert.True(again.IsSuccess, again.Error);
        Assert.Equal(7813, again.Value!.Payment.OwnCost);
        Assert.Equal(2, again.Value.Payment.Sheet.Resources!.ManifestationOverloads!.Single(o => o.ManifestationId == Salven).Accumulations);
        Assert.Equal(1, again.Value.Payment.Sheet.Resources!.ManifestationOverloads!.Single(o => o.ManifestationId == Splitter).Accumulations);
    }

    [Fact]
    public void DeficitCannotUseVitalOrProtectedEnergyEvenWhenEligible()
    {
        var sheet = Source(6249); var before = JsonSerializer.Serialize(sheet);
        Assert.True(sheet.Resources!.VitalPaymentEligible);
        Assert.Equal("insufficient_energy", Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        var exact = Prepare(sheet with { CurrentEnergy = 6250 }, StrahlSalvoKind.Salvenstrahl, [B]); Assert.True(exact.IsSuccess, exact.Error);
        Assert.Equal(0, exact.Value!.Payment.Sheet.CurrentEnergy); Assert.Equal(0, exact.Value.Payment.VitalCost);
        Assert.Equal(sheet.Secrets.EnergyStock, exact.Value.Payment.Sheet.Secrets.EnergyStock);
        var wrong = StrahlSalvoRules.Prepare(sheet, StrahlSalvoKind.Salvenstrahl, A, [B], PolicyId, DefinitionId, 0);
        Assert.Equal("strahl_policy_unavailable", wrong.Error);
    }

    [Fact]
    public void FrozenAndLostRacialAccessAreRejected()
    {
        var sheet = Source();
        var frozen = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Frozen = true } } };
        Assert.Equal("strahl_blocked_while_frozen", Prepare(frozen, StrahlSalvoKind.Salvenstrahl, [B]).Error);
        Assert.Equal("strahl_racial_access_required", Prepare(sheet with { RacialIdentity = null }, StrahlSalvoKind.Salvenstrahl, [B]).Error);
    }

    [Fact]
    public void AmplifiesWholeSalvoOnceAndUsesOnlyApplicableTalents()
    {
        var state = StrahlSpecializationTests.Talents(Ready(1000, 4000), 15);
        var sheet = Source(source: Character(state, A)); var before = JsonSerializer.Serialize(sheet);
        var result = Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B, B, B], true, state.TalentCatalog); Assert.True(result.IsSuccess, result.Error);
        var c = result.Value!;
        Assert.Equal(35625, c.ReferenceCost); Assert.Equal(44532, c.Payment.OwnCost);
        Assert.Equal(2, c.AccuracyBonus); Assert.Equal(1200, c.DamagePerBeam); Assert.Equal(1800, c.DamageAt(1.5m)); Assert.Equal(1320, c.DamageAt(6m));
        Assert.Equal(1, c.Payment.Sheet.Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.Equal("insufficient_energy", Prepare(sheet with { CurrentEnergy = 44531 }, StrahlSalvoKind.Salvenstrahl, [B, B, B], true, state.TalentCatalog).Error);
        Assert.Equal("strahl_amplification_unavailable", Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B], true).Error);
    }

    [Fact]
    public void CrimsonDoesNotReduceLegitimateFullControl()
    {
        var sheet = Source();
        var result = Prepare(sheet, StrahlSalvoKind.Salvenstrahl, [B], crimson: true); Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(5264, result.Value!.Payment.OwnCost);
        var full = Prepare(sheet with { Resources = sheet.Resources! with { ControlLevel = 4 } }, StrahlSalvoKind.Salvenstrahl, [B], crimson: true);
        Assert.True(full.IsSuccess, full.Error); Assert.Equal(5000, full.Value!.Payment.OwnCost);
    }
}
