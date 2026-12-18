using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;
using static Dualidade.Tests.StrahlSalvoCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlSalvoAccessTests
{
    private static CampaignState Known()
    {
        var s = Arena(Fixture());
        s = WithCaster(s, sheet => sheet with
        {
            Resources = sheet.Resources! with
            {
                Policies = sheet.Resources!.Policies!.Select(p => p.Id == Cost ? p with { KnownToController = true } : p).ToArray()
            }
        });
        return s with
        {
            Assets = s.Assets! with { Catalog = new(Manifestations: [Definition, Variant(StrahlSalvoKind.Salvenstrahl) with { Visibility = AssetVisibility.Controller }]) },
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A
                ? p with { Profile = p.Profile with { StrahlSalvos = [Pin] } } : p).ToArray() }]
        };
    }

    [Fact]
    public void OnlyControllerWithKnownPolicyAndVisibleRevisionReceivesPin()
    {
        var s = Known();
        var profile = CombatProjection.Project(s, B).Single().Profiles.Single();
        Assert.Equal(Pin, Assert.Single(profile.StrahlSalvos!));
        Assert.True(StrahlSalvoAccess.CanDeclare(s, B, profile, Pin));
        Assert.False(StrahlSalvoAccess.CanDeclare(s, B, profile, new(Pin.Id, "forged")));
        var other = Guid.NewGuid();
        s = s with { Members = [.. s.Members, new(other, CampaignRole.Player)], Access = [.. s.Access, new(B, other, true)] };
        Assert.DoesNotContain(AssetProjection.Project(s, other, false).Definitions, d => d.Id == Pin.Id);
        Assert.Null(CombatProjection.Project(s, other).Single().Profiles.Single().StrahlSalvos);
        var secretPolicy = WithCaster(s, sheet => sheet with
        {
            Resources = sheet.Resources! with { Policies = sheet.Resources!.Policies!.Select(p => p.Id == Cost ? p with { KnownToController = false } : p).ToArray() }
        });
        Assert.Null(CombatProjection.Project(secretPolicy, B).Single().Profiles.Single().StrahlSalvos);
        Assert.DoesNotContain(AssetProjection.Project(secretPolicy, B, false).Definitions, d => d.Id == Pin.Id);
        var secretDefinition = s with { Assets = s.Assets! with { Catalog = new(Manifestations: [Definition, Variant(StrahlSalvoKind.Salvenstrahl)]) } };
        Assert.Null(CombatProjection.Project(secretDefinition, B).Single().Profiles.Single().StrahlSalvos);
        Assert.False(StrahlSalvoAccess.CanDeclare(secretDefinition, B, profile, Pin));
    }

    [Fact]
    public void HiddenWallDoesNotChangePreviewOrRevisionButAuthoritativeCommitRejects()
    {
        var s = Known();
        var wall = SpatialTests.Wall() with { Public = false };
        CampaignState WithWall(SpatialEntity entity) => s with { Arena = s.Arena! with { Instance = s.Arena.Instance! with { DynamicEntities = [entity] } } };
        var hidden = WithWall(wall);
        var visible = WithWall(wall with { Public = true });
        var change = new CombatChange(CombatAction.DeclareStrahlSalvo, ActorId: A, Salvo: new(Pin, [B]));
        var preview = StrahlSalvoWindowRules.Preview(s, Encounter(s), change, true, ArenaProjection.Scene(s, B));
        var hiddenPreview = StrahlSalvoWindowRules.Preview(hidden, Encounter(hidden), change, true, ArenaProjection.Scene(hidden, B));
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.True(hiddenPreview.IsSuccess, hiddenPreview.Error);
        Assert.Equal(preview.Value!.Salvo.Payment.OwnCost, hiddenPreview.Value!.Salvo.Payment.OwnCost);
        Assert.Equal(CombatProjection.Revision(s, B, Encounter(s).Id), CombatProjection.Revision(CombatProjection.Refresh(s, hidden), B, Encounter(s).Id));
        Assert.NotEqual(CombatProjection.Revision(s, B, Encounter(s).Id), CombatProjection.Revision(CombatProjection.Refresh(s, visible), B, Encounter(s).Id));
        Assert.Equal("spatial_action_unavailable", CombatEngine.Validate(visible, change, true, ArenaProjection.Scene(visible, B)).Error);
        var frozen = JsonSerializer.Serialize(hidden);
        Assert.Equal("spatial_action_unavailable", CombatEngine.Apply(hidden, Guid.NewGuid(), change).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(hidden));
    }
}
