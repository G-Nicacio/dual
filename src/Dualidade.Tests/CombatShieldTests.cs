using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatShieldTests
{
    private static CampaignState ShieldState(string status = "equipado")
    {
        var s = Setup();
        var model = new ItemModel("shield", "test-1", "Escudo sintético", ItemKind.Shield, "fixture", true,
            WeightKg: 1, MaximumIntegrity: 100, Defense: new("shield", 0, 10, 0, 0));
        var item = new ItemInstance("shield-piece", model.Id, model.Version, "Peça sintética", B,
            status == "largado" ? "chão" : "mão", null, status is "quebrado" or "escrita" ? 0 : 100,
            WeightKg: 1, Destroyed: status == "quebrado", Overlays: status == "escrita" ? [new("temporary", PropertyBinding.Integrity, WrittenValue: 40)] : null);
        return s with
        {
            Members = [new(A, CampaignRole.GameMaster)],
            Assets = s.Assets! with { Catalog = new(Items: [model]), Items = [item] },
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B
                ? p with { Profile = p.Profile with { ShieldId = status == "ausente" ? null : item.Id, ShieldMasterHalfBlock = true, BlockBonus = 10 } } : p).ToArray() }]
        };
    }
    [Theory]
    [InlineData("equipado", true)]
    [InlineData("largado", false)]
    [InlineData("quebrado", false)]
    [InlineData("ausente", false)]
    [InlineData("escrita", true)]
    public void MasterBlockRequiresAvailableShieldInProjectionValidationAndResolution(string status, bool available)
    {
        var s = Do(ShieldState(status), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var choices = CombatProjection.Project(s, A).Single().Reaction!.Choices;
        Assert.Equal(available, choices.Contains(DefenseChoice.HalfBlock));
        var reaction = new CombatChange(CombatAction.React, ActorId: B, Defense: DefenseChoice.HalfBlock, PhysicalRolls: [new(20, 12)]);
        Assert.Equal(available, CombatEngine.Validate(s, reaction).IsSuccess);
        var before = JsonSerializer.Serialize(s); var integrity = InventoryRules.EffectiveIntegrity(s.Assets!.Items!.Single());
        var result = CombatEngine.Apply(s, Guid.NewGuid(), reaction);
        if (!available)
        {
            Assert.Equal("combat_defense_unavailable", result.Error);
            Assert.Equal(before, JsonSerializer.Serialize(s)); // Inclui HP, RNG, ação, reação e integridade.
            return;
        }
        Assert.True(result.IsSuccess, result.Error); var after = result.Value!;
        Assert.Equal(50, Character(after, B).CurrentHp); // 40 bloqueáveis -> exatamente 20.
        Assert.Equal(integrity - 1, InventoryRules.EffectiveIntegrity(after.Assets!.Items!.Single()));
        Assert.Equal(1, Encounter(after).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Null(Encounter(after).Pending);
    }
    [Theory]
    [InlineData("equipado", 11, 99)]
    [InlineData("largado", 40, 100)]
    [InlineData("quebrado", 40, 0)]
    public void ConventionalBlockOnlyUsesAndWearsAnAvailableShield(string status, decimal damage, decimal integrity)
    {
        var s = Do(ShieldState(status), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Block, PhysicalRolls: [new(20, 12)]));
        Assert.Equal(70 - damage, Character(s, B).CurrentHp);
        Assert.Equal(integrity, InventoryRules.EffectiveIntegrity(s.Assets!.Items!.Single()));
        Assert.Equal(status == "equipado", (s.Assets.History ?? []).Any(h => h.Action == "WearItem"));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MasterBlockRevalidatesShieldLostAfterAttackPlanning(bool broken)
    {
        var s = Do(ShieldState(), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        Assert.Contains(DefenseChoice.HalfBlock, CombatProjection.Project(s, A).Single().Reaction!.Choices);
        var change = broken ? new AssetChange(AssetAction.WearItem, Id: "shield-piece", Amount: 100, Reason: "Quebra durante a janela")
            : new AssetChange(AssetAction.MoveItem, Id: "shield-piece", Position: "chão", Reason: "Escudo largado durante a janela");
        var changed = AssetEngine.Apply(s, Guid.NewGuid(), change); Assert.True(changed.IsSuccess, changed.Error); s = changed.Value!;
        var before = JsonSerializer.Serialize(s);
        var response = CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.HalfBlock, PhysicalRolls: [new(20, 20)]));
        Assert.Equal("combat_defense_unavailable", response.Error);
        Assert.DoesNotContain(DefenseChoice.HalfBlock, CombatProjection.Project(s, A).Single().Reaction!.Choices);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }
}
