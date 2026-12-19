using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RelicBondExclusivityTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();

    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static AssetChange Bind(string id, string relic, Guid bearer) =>
        new(AssetAction.BindRelic, Id: id, RelicId: relic, CharacterId: bearer, Consent: true, Reason: "Fixture");

    private static CampaignState Fixture()
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [],
            [new(A, "A", "", "", "", false, null, Sheet: SheetRules.Create()), new(B, "B", "", "", "", false, null, Sheet: SheetRules.Create())],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new());
        foreach (var id in new[] { "one", "two" })
        {
            state = Apply(state, new(AssetAction.SaveSoul, Soul: new("soul-" + id, id)));
            state = Apply(state, new(AssetAction.SaveTechnique, Technique: new("tech-" + id, id, "Fixture", "", "")));
            state = Apply(state, new(AssetAction.AssignTechnique, TechniqueId: "tech-" + id, SoulId: "soul-" + id));
            state = Apply(state, new(AssetAction.SaveRelic, Relic: new(id, id, "soul-" + id, "", "", "", "Forma", 100, 100)));
        }
        return Apply(state, Bind("first", "one", A));
    }

    [Fact]
    public void BothSidesOfActiveBondAreExclusiveWithoutMutation()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("relic_bond_conflict", AssetEngine.Apply(state, Guid.NewGuid(), Bind("second", "two", A)).Error);
        Assert.Equal("relic_bond_conflict", AssetEngine.Apply(state, Guid.NewGuid(), Bind("second", "one", B)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.False(AssetEngine.TechniqueAccess(state.Assets!, "tech-two", A));
    }

    [Fact]
    public void DistinctBearersCanBindDistinctRelicsWithoutTransferringOwnership()
    {
        var state = Apply(Fixture(), Bind("second", "two", B));
        Assert.Equal(2, state.Assets!.Bonds!.Count(b => b.End is null));
        Assert.True(AssetEngine.TechniqueAccess(state.Assets, "tech-one", A));
        Assert.True(AssetEngine.TechniqueAccess(state.Assets, "tech-two", B));
        Assert.False(AssetEngine.TechniqueAccess(state.Assets, "tech-two", A));
        Assert.False(AssetEngine.TechniqueAccess(state.Assets, "tech-one", B));
        Assert.Equal("soul-two", state.Assets.Ownership!.Single(o => o.TechniqueId == "tech-two").SoulId);
    }

    [Fact]
    public void ExplicitEndAllowsNewBondWithoutInheritingRelease()
    {
        var state = Apply(Fixture(), new(AssetAction.SetRelease, Id: "first", Release: true));
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single(r => r.Id == "one") with { Integrity = 0 }));
        Assert.False(state.Assets!.Bonds!.Single().Release);
        Assert.Equal("relic_bond_conflict", AssetEngine.Apply(state, Guid.NewGuid(), Bind("second", "two", A)).Error);
        state = Apply(state, new(AssetAction.EndBond, Id: "first"));
        state = Apply(state, Bind("second", "two", A));
        Assert.NotNull(state.Assets!.Bonds!.Single(b => b.Id == "first").End);
        Assert.False(state.Assets.Bonds!.Single(b => b.Id == "second").Release);
        Assert.False(AssetEngine.TechniqueAccess(state.Assets, "tech-one", A));
        Assert.True(AssetEngine.TechniqueAccess(state.Assets, "tech-two", A));
    }

    [Fact]
    public void LegacyConflictCanBeResolvedExplicitlyWithoutAutomaticSelection()
    {
        var state = Fixture();
        var assets = state.Assets!;
        var first = assets.Bonds!.Single();
        state = state with { Assets = assets with { Bonds = [first, first with { Id = "legacy", RelicId = "two" }] } };
        state = Apply(state, new(AssetAction.SetConsent, Id: "legacy", Consent: false));
        Assert.Equal(2, state.Assets!.Bonds!.Count(b => b.End is null));
        state = Apply(state, new(AssetAction.EndBond, Id: "legacy"));
        Assert.Equal("first", state.Assets!.Bonds!.Single(b => b.End is null).Id);
        Assert.NotNull(state.Assets.Bonds!.Single(b => b.Id == "legacy").End);
    }
}
