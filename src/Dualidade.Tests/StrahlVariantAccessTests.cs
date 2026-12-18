using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed partial class StrahlVariantCombatTests
{
    private static CampaignState ControllerVariant(CampaignState state, StrahlVariantKind kind = StrahlVariantKind.Lebensraubstrahl)
    {
        var s = WithCaster(LearnedVariant(state), sheet => sheet with
        {
            Resources = sheet.Resources! with
            {
                Policies = sheet.Resources!.Policies!.Select(p => p.Id == Cost ? p with { KnownToController = true } : p).ToArray()
            }
        });
        return s with
        {
            Members = [new(A, CampaignRole.GameMaster), new(B, CampaignRole.Player)],
            Access = [new(A, B, true)],
            Assets = s.Assets! with { Catalog = new(Manifestations: [Definition, Variant(kind) with { Visibility = AssetVisibility.Controller }]) }
        };
    }

    [Fact]
    public void ControllerVariantProjectsOnlyKnownPinsAndOpaqueEligibleOwnWounds()
    {
        var s = ControllerVariant(Wound(Fixture()));
        s = WithCaster(s, sheet => HealthRules.Damage(sheet, new(HealthAction.Damage, 100, Origin: "RESERVED_ORIGIN", Restrictions: HealingRestriction.NoCure), "RESERVED_WOUND", 0).Value!);
        var view = CombatProjection.Project(s, B).Single();
        var profile = Assert.Single(view.Profiles);
        Assert.Equal(Pin, Assert.Single(profile.StrahlVariants!));
        Assert.True(StrahlVariantAccess.CanDeclare(s, B, profile, Pin));
        Assert.False(StrahlVariantAccess.CanDeclare(s, B, profile, new(Pin.Id, "forged")));
        Assert.Contains(AssetProjection.Project(s, B, false).Definitions, d => d.Id == Pin.Id);
        var option = Assert.Single(Assert.Single(view.DrainAllocations!).Options);
        Assert.Equal(400, option.Remaining);
        Assert.NotEqual("wound", option.Id);
        Assert.DoesNotContain("RESERVED_ORIGIN", JsonSerializer.Serialize(view));
        Assert.DoesNotContain("RESERVED_WOUND", JsonSerializer.Serialize(view));
        var resolved = StrahlVariantAccess.ResolveAllocation(s, DeclareDrain([option.Id]));
        Assert.True(resolved.IsSuccess, resolved.Error);
        Assert.Equal("wound", Assert.Single(resolved.Value!.Variant!.DrainParcels!));
        Assert.Equal("healing_allocation_required", StrahlVariantAccess.ResolveAllocation(s, DeclareDrain(["wound"])).Error);
        Assert.Equal("healing_allocation_required", StrahlVariantAccess.ResolveAllocation(s, DeclareDrain([option.Id, option.Id])).Error);
        var secret = WithCaster(s, sheet => sheet with
        {
            Resources = sheet.Resources! with { Policies = sheet.Resources!.Policies!.Select(p => p.Id == Cost ? p with { KnownToController = false } : p).ToArray() }
        });
        Assert.Null(CombatProjection.Project(secret, B).Single().Profiles.Single().StrahlVariants);
        Assert.Empty(CombatProjection.Project(secret, B).Single().DrainAllocations!);
        Assert.DoesNotContain(AssetProjection.Project(secret, B, false).Definitions, d => d.Id == Pin.Id);
        var other = Guid.NewGuid();
        s = s with { Members = [.. s.Members, new(other, CampaignRole.Player)], Access = [.. s.Access, new(B, other, true)] };
        Assert.False(StrahlVariantAccess.CanDeclare(s, other, profile, Pin));
        Assert.Empty(CombatProjection.Project(s, other).Single().DrainAllocations!);
    }

    [Fact]
    public void ControllerDrainPreviewDoesNotUseHiddenWallAndCommitStillRequiresRealRay()
    {
        var s = Arena(ControllerVariant(Fixture()));
        CampaignState Wall(bool visible) => s with { Arena = s.Arena! with { Instance = s.Arena.Instance! with { DynamicEntities = [SpatialTests.Wall() with { Public = visible }] } } };
        var hidden = Wall(false); var visible = Wall(true);
        var change = DeclareDrain();
        var p = StrahlVariantWindowRules.Preview(s, Encounter(s), change, true, ArenaProjection.Scene(s, B));
        var h = StrahlVariantWindowRules.Preview(hidden, Encounter(hidden), change, true, ArenaProjection.Scene(hidden, B));
        Assert.True(p.IsSuccess, p.Error); Assert.True(h.IsSuccess, h.Error);
        Assert.Equal(p.Value!.Variant.Payment.OwnCost, h.Value!.Variant.Payment.OwnCost);
        Assert.Equal(CombatProjection.Revision(s, B, Encounter(s).Id), CombatProjection.Revision(CombatProjection.Refresh(s, hidden), B, Encounter(s).Id));
        Assert.NotEqual(CombatProjection.Revision(s, B, Encounter(s).Id), CombatProjection.Revision(CombatProjection.Refresh(s, visible), B, Encounter(s).Id));
        Assert.Equal("spatial_action_unavailable", CombatEngine.Validate(visible, change, true, ArenaProjection.Scene(visible, B)).Error);
        var frozen = JsonSerializer.Serialize(hidden);
        Assert.False(CombatEngine.Apply(hidden, Guid.NewGuid(), change).IsSuccess);
        Assert.Equal(frozen, JsonSerializer.Serialize(hidden));
    }

    [Fact]
    public void ControllerCylinderPreviewOmitsHiddenBodiesButRealDeclarationIncludesThem()
    {
        var s = Arena(ControllerVariant(Fixture(StrahlVariantKind.Vernichtungsstrahl), StrahlVariantKind.Vernichtungsstrahl));
        s = s with { Characters = s.Characters.Select(c => c.Id == B ? c with { CampaignVisible = false } : c).ToList() };
        var change = DeclareCylinder(new(61, 5, .5m));
        var perceived = ArenaProjection.Scene(s, B);
        Assert.DoesNotContain(perceived.Tokens, t => t.CharacterId == B);
        var preview = StrahlVariantWindowRules.Preview(s, Encounter(s), change, true, perceived);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Empty(preview.Value!.Targets);
        var real = StrahlVariantWindowRules.Preview(s, Encounter(s), change);
        Assert.True(real.IsSuccess, real.Error); Assert.Equal(B, Assert.Single(real.Value!.Targets));
        Assert.Equal(preview.Value.Variant.Payment.OwnCost, real.Value.Variant.Payment.OwnCost);
        var next = Do(s, change);
        Assert.Equal(B, Encounter(next).Pending!.ReactorId);
        Assert.Equal(Character(s, A).CurrentEnergy, Character(next, A).CurrentEnergy);
    }
}
