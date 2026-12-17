using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class SheetDisclosureTests
{
    [Fact]
    public void AvatarConditionAndAspectAreIndependentAndDoNotChangeAcquisition()
    {
        var sheet = SheetRules.Create() with { Secrets = new(AvatarAspect: "PRIVATE_ASPECT", Access: new(Avatar: true)) };
        var change = new SheetChange(SheetAction.SetDisclosure, Reason: "fixture", Disclosure: SheetDisclosure.Avatar);
        Assert.Equal("forbidden", SheetRules.Change(sheet, change, false, [], null).Error);
        var result = SheetRules.Change(sheet, change, true, [], null);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal(sheet, candidate with { Disclosure = SheetDisclosure.None });
        Assert.Equal(sheet.Secrets, candidate.Secrets);
        var projected = SheetRules.Project(candidate, false);
        Assert.Null(projected.Private);
        Assert.True(Assert.IsType<bool>(projected.Disclosed!["avatar"]));
        Assert.DoesNotContain("PRIVATE_ASPECT", JsonSerializer.Serialize(projected));
        var next = SheetRules.Change(candidate, change with { Disclosure = SheetDisclosure.AvatarAspect }, true, [], null).Value!;
        Assert.Equal("PRIVATE_ASPECT", SheetRules.Project(next, false).Disclosed!["avatarAspect"]);
        Assert.False(SheetRules.Project(next, false).Disclosed!.ContainsKey("avatar"));
        var hidden = SheetRules.Change(next, change with { Disclosure = SheetDisclosure.None }, true, [], null).Value!;
        Assert.Null(SheetRules.Project(hidden, false).Disclosed);
        Assert.Equal(sheet, hidden);
    }

    [Fact]
    public void DisclosureRejectsUnknownBitsAndPayloadSmuggling()
    {
        var sheet = SheetRules.Create();
        var change = new SheetChange(SheetAction.SetDisclosure, Reason: "fixture", Disclosure: (SheetDisclosure)16384);
        Assert.Equal("invalid_sheet_disclosure", SheetRules.Change(sheet, change, true, [], null).Error);
        Assert.Equal("invalid_sheet_disclosure", SheetRules.Change(sheet, change with { Disclosure = SheetDisclosure.Avatar, Secrets = new() }, true, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(sheet, new(SheetAction.Configure, Disclosure: SheetDisclosure.Avatar), true, [], null).Error);
        Assert.Equal("forbidden", SheetRules.Change(sheet, new(SheetAction.Allocate, Disclosure: SheetDisclosure.Avatar), false, [], null).Error);
    }

    [Fact]
    public void DisclosureOnlyReachesAuthorizedControllersAndDoesNotSerializeSource()
    {
        var gm = Guid.NewGuid(); var player = Guid.NewGuid(); var observer = Guid.NewGuid();
        var state = Setup();
        var sheet = Character(state, A) with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Conflict, "PRIVATE_SOURCE"),
            Disclosure = SheetDisclosure.RacialOrigin | SheetDisclosure.RacialNature,
            Secrets = Character(state, A).Secrets with { AvatarAspect = "PRIVATE_ASPECT" }
        };
        state = state with
        {
            Members = [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player), new(observer, CampaignRole.Player)],
            Access = [new(A, player, true)],
            Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList()
        };
        var view = AccessPolicy.Project(state, player)!.Characters.Single(c => c.Id == A).Sheet!;
        Assert.Equal(RacialOrigin.Hybrid, view.Disclosed!["racialOrigin"]);
        Assert.Equal(RacialEnergyNature.Divine, view.Disclosed!["racialNature"]);
        Assert.DoesNotContain("PRIVATE_SOURCE", JsonSerializer.Serialize(view));
        Assert.DoesNotContain("PRIVATE_ASPECT", JsonSerializer.Serialize(view));
        Assert.False(view.Disclosed!.ContainsKey("hybridStage"));
        Assert.Null(AccessPolicy.Project(state, observer)!.Characters.Single(c => c.Id == A).Sheet);
        Assert.Equal(sheet.Disclosure, AccessPolicy.Project(state, gm)!.Characters.Single(c => c.Id == A).Sheet!.Private!.Disclosure);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.Equal(sheet.Disclosure, restored.Disclosure);
        state = state with { Access = [] };
        Assert.Null(AccessPolicy.Project(state, player)!.Characters.Single(c => c.Id == A).Sheet);
    }
}
