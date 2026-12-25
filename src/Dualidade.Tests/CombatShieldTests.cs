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
    private static CampaignState WithDefensiveWear(CampaignState state, bool ownRoot = true, bool ownWear = true)
    {
        var root = ReviewedStarterTalents.Definitions().Single(d => d.Id == "DF06");
        var wear = ReviewedDefensiveWear.Definition();
        state = state with { TalentCatalog = [root, wear], TalentExecutorAuthorizations = [], TalentRevisionHistory = [] };
        foreach (var definition in state.TalentCatalog!)
        {
            var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", true);
            Assert.True(authorized.IsSuccess, authorized.Error);
            state = authorized.Value!;
        }
        var acquisitions = new[] { root, wear }.Where(d => d.Id == root.Id ? ownRoot : ownWear)
            .Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray();
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { Talents = acquisitions } } : c).ToList()
        };
    }

    [Theory]
    [InlineData(DefenseChoice.Block)]
    [InlineData(DefenseChoice.HalfBlock)]
    public void DefensiveWearReducesConventionalShieldAndArmorWearWithoutRounding(DefenseChoice defense)
    {
        var state = WithDefensiveWear(ShieldState());
        var armor = new ItemModel("armor", "test-1", "Armadura sintética", ItemKind.Armor, "fixture", true,
            WeightKg: 1, MaximumIntegrity: 100, Defense: new("armor", 0, 0, 0, 0));
        state = state with
        {
            Assets = state.Assets! with
            {
                Catalog = state.Assets!.Catalog! with { Items = [.. state.Assets!.Catalog!.Items!, armor] },
                Items = [.. state.Assets!.Items!, new("armor-piece", armor.Id, armor.Version, "Armadura sintética", B, "corpo", null, 100, WeightKg: 1)]
            },
            Encounters = [Encounter(state) with { Participants = Encounter(state).Participants.Select(p => p.Profile.CharacterId == B
                ? p with { Profile = p.Profile with { ArmorId = "armor-piece" } } : p).ToArray() }]
        };
        var baseline = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with { Talents = c.Sheet!.Talents.Where(t => t.DefinitionId != "DF08").ToArray() }
            } : c).ToList()
        };
        CampaignState Resolve(CampaignState candidate) => Do(Do(candidate, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")),
            new(CombatAction.React, ActorId: B, Defense: defense, PhysicalRolls: [new(20, 12)]));
        var ordinary = Resolve(baseline);
        var improved = Resolve(state);
        foreach (var id in new[] { "shield-piece", "armor-piece" })
        {
            Assert.Equal(99m, InventoryRules.EffectiveIntegrity(ordinary.Assets!.Items!.Single(i => i.Id == id)));
            Assert.Equal(99.25m, InventoryRules.EffectiveIntegrity(improved.Assets!.Items!.Single(i => i.Id == id)));
        }
        Assert.Equal(Character(ordinary, B).CurrentHp, Character(improved, B).CurrentHp);
        Assert.Equal(Encounter(ordinary).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed,
            Encounter(improved).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
    }

    [Theory]
    [InlineData("missing-root")]
    [InlineData("missing-wear")]
    [InlineData("revoked-root")]
    [InlineData("revoked-wear")]
    [InlineData("legacy")]
    [InlineData("wrong-version")]
    public void DefensiveWearRequiresExactAcquisitionsAndBothOperationalAuthorizations(string condition)
    {
        var state = WithDefensiveWear(ShieldState(), ownRoot: condition != "missing-root", ownWear: condition != "missing-wear");
        if (condition is "revoked-root" or "revoked-wear")
        {
            var definition = state.TalentCatalog!.Single(d => d.Id == (condition == "revoked-root" ? "DF06" : "DF08"));
            state = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", false).Value!;
        }
        if (condition == "legacy") state = state with { TalentExecutorAuthorizations = null };
        if (condition == "wrong-version") state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with { Talents = c.Sheet!.Talents.Select(t => t.DefinitionId == "DF08" ? t with { Version = "wrong" } : t).ToArray() }
            } : c).ToList()
        };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.HalfBlock, PhysicalRolls: [new(20, 12)]));
        Assert.Equal(99m, InventoryRules.EffectiveIntegrity(state.Assets!.Items!.Single()));
    }

    [Fact]
    public void DefensiveWearDoesNotModifyDirectAssetWearOrPromoteAutomaticGeneration()
    {
        var state = WithDefensiveWear(ShieldState());
        var definition = ReviewedDefensiveWear.Definition();
        Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Effects = [new(TalentEffectKind.ReviewedDefensiveWear, definition.Description, .5m)] }).IsSuccess);
        Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == "DF08");
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == "DF08");
        var applied = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.WearItem, Id: "shield-piece", Amount: 4, Reason: "Fixture"));
        Assert.True(applied.IsSuccess, applied.Error);
        Assert.Equal(96m, InventoryRules.EffectiveIntegrity(applied.Value!.Assets!.Items!.Single()));
        Assert.Equal(100m, InventoryRules.EffectiveIntegrity(state.Assets!.Items!.Single()));
    }
}
