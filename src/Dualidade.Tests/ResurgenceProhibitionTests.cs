using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

// D09-176 e ADR 0014: o ápice não abre Imposição nem Liberação e não solta capacidade selada.
// Cada recusa tem um controle com a mesma mesa fora do Ressurgimento, para provar a causa.
public sealed partial class TechniqueOriginTests
{
    public static TheoryData<RacialEnergyNature, bool> ResurgenceStates() => new()
    {
        { RacialEnergyNature.Demonic, true }, { RacialEnergyNature.Divine, true },
        { RacialEnergyNature.Demonic, false }, { RacialEnergyNature.Divine, false }
    };

    // active: Máscara/Auréola inteira. Caso contrário, quebrada e aguardando despertar.
    private static CampaignState WithResurgence(CampaignState state, RacialEnergyNature nature, bool? active) => state with
    {
        Characters = state.Characters.Select(c => c.Id != A ? c : c with
        {
            Sheet = c.Sheet! with
            {
                RacialIdentity = new(RacialOrigin.Hybrid, nature, HybridStage.Coexistence, "Fixture"),
                Resurgence = active is not { } whole ? null
                    : new(Guid.NewGuid(), CombatEngineTests.Encounter(state).Id, 100, whole ? 100 : 0, !whole)
            }
        }).ToList()
    };

    private static void Refused(CampaignState state, AssetChange change, string error)
    {
        var before = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [MemberData(nameof(ResurgenceStates))]
    public void ResurgenceNeverOpensImposition(RacialEnergyNature nature, bool active)
    {
        var table = ImpositionFixture();
        var control = WithResurgence(table, nature, null);
        var opened = AssetEngine.Apply(control, Guid.NewGuid(), Impose(control));
        Assert.True(opened.IsSuccess, opened.Error);
        Assert.Equal("imposition-instance", Neurology(opened.Value!).ActiveInstanceId);

        var state = WithResurgence(table, nature, active);
        Refused(state, Impose(state), "combat_action_impossible");
        Assert.Equal("combat_action_impossible", ImpositionRules.Preview(state, Guid.NewGuid(), Impose(state)).Error);
        // O registro genérico não serve de desvio.
        Refused(state, Impose(state) with { Action = AssetAction.RecordManifestation }, "imposition_executor_required");
    }

    [Theory]
    [MemberData(nameof(ResurgenceStates))]
    public void ResurgenceNeverOpensRelicRelease(RacialEnergyNature nature, bool active)
    {
        var table = ReleaseFixture();
        var control = WithResurgence(table, nature, null);
        var opened = AssetEngine.Apply(control, Guid.NewGuid(), OpenRelease(control));
        Assert.True(opened.IsSuccess, opened.Error);
        Assert.True(Assert.Single(opened.Value!.Assets!.Bonds!).Release);

        var state = WithResurgence(table, nature, active);
        Refused(state, OpenRelease(state), "combat_action_impossible");
        RejectedRelease(state, "combat_action_impossible");
        // Nem a troca manual da flag nem o registro genérico servem de desvio.
        Refused(state, new(AssetAction.SetRelease, Id: "bond", Release: true, Reason: "Fixture"), "release_executor_required");
        Refused(state, ReleaseUse(state), "release_executor_required");
    }

    [Theory]
    [InlineData(RacialEnergyNature.Demonic)]
    [InlineData(RacialEnergyNature.Divine)]
    public void ResurgenceDoesNotFreeASealedTechnique(RacialEnergyNature nature)
    {
        var state = WithResurgence(ImpositionFixture(), nature, true);
        // Controle: a técnica inata conhecida não é proibida pelo Ressurgimento em si.
        var used = AssetEngine.Apply(state, Guid.NewGuid(), InnateUse(state));
        Assert.True(used.IsSuccess, used.Error);

        var sealedState = state with
        {
            Assets = state.Assets! with { CapabilitySeals = [new("seal", A, "innate", "origin", 0, state.Timeline?.Seconds ?? 0, null)] }
        };
        Refused(sealedState, InnateUse(sealedState), "capability_sealed");
        Assert.Single(sealedState.Assets!.CapabilitySeals!);
    }
}
