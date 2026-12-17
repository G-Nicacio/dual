using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class ArenaConsentTests
{
    private static CampaignState WithCost(CampaignState s, decimal control)
    {
        var sheet = Character(s, A); sheet = sheet with { Resources = sheet.Resources! with { ControlOverride = control, Policies = [new("cost", "Uso conhecido", "test-1", EnergyCategory.Conventional, 10, true, SurchargeApplies: false, Source: "fixture")] } };
        return s with
        {
            Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList(),
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [Attack() with { EnergyPolicyIds = ["cost"] }] } } : p).ToArray() }]
        };
    }
    [Fact]
    public void KnownCostChangeInvalidatesArenaAndCombatRevisionWithoutPublishingPrivatePolicyFields()
    {
        var s = WithCost(SetupArena(), 1); s = ArenaProjection.Refresh(s with { Arena = null }, s); s = CombatProjection.Refresh(s with { Encounters = [] }, s);
        var changed = WithCost(s, .5m); changed = ArenaProjection.Refresh(s, changed); changed = CombatProjection.Refresh(s, changed);
        Assert.Equal(ArenaProjection.Revision(s, B) + 1, ArenaProjection.Revision(changed, B));
        Assert.Equal(CombatProjection.Revision(s, B, null) + 1, CombatProjection.Revision(changed, B, null));
        Assert.DoesNotContain("ControlOverride", JsonSerializer.Serialize(ArenaProjection.Project(changed, B)));
    }
    [Fact]
    public void AttackWaitingForReactionCannotChargeDifferentCostThanApproved()
    {
        var s = WithCost(SetupArena(), 1); s = Execute(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "hit"));
        Assert.NotNull(Encounter(s).Pending!.Plan.PaymentApproval); var changed = WithCost(s, .5m); var before = JsonSerializer.Serialize(changed);
        var result = CombatEngine.Apply(changed, Guid.NewGuid(), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 20)]));
        Assert.Equal("combat_cost_changed", result.Error); Assert.Equal(before, JsonSerializer.Serialize(changed));
        Assert.Equal(1000, Character(changed, A).CurrentEnergy); Assert.True(Encounter(changed).Turn!.MainAvailable);
    }
}
