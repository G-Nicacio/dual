using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

// D09-105: a avaliação do mestre para uma técnica particular é só leitura dele. Nenhum motor a usa e nenhum jogador a recebe.
public sealed class TechniqueReadingTests
{
    private static readonly Guid Gm = Guid.NewGuid(), Player = Guid.NewGuid(), Bearer = Guid.NewGuid();
    private static AssetChange Reading(params TechniqueReadingEntry[] axes) => new(AssetAction.SaveTechniqueReading, Reason: "Mesa", TechniqueReading: new("own", "PRIVATE_READING", axes));

    private static CampaignState Table()
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 1, [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
            [new(Bearer, "A", "", "", "", true, null, Sheet: SheetRules.Create())], [new(Bearer, Player, true)], [], [], [], [], [], [], Assets: new());
        foreach (var change in new AssetChange[] { new(AssetAction.SaveSoul, Soul: new("soul", "Alma", Bearer)),
            new(AssetAction.SaveTechnique, Technique: new("own", "Técnica", "Fixture", "", "", Visibility: AssetVisibility.Campaign)), new(AssetAction.AssignTechnique, TechniqueId: "own", SoulId: "soul") })
            state = Apply(state, change);
        return state;
    }
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var applied = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(applied.IsSuccess, applied.Error);
        return applied.Value!;
    }

    [Fact]
    public void TheReadingIsKeptApartFromTheTechniqueAndEverythingTheEngineReads()
    {
        var before = Table();
        Assert.DoesNotContain("TechniqueReadings", JsonSerializer.Serialize(before));
        var after = Apply(before, Reading(new(TechniqueReadingAxis.Skills, TechniqueReadingLevel.None), new(TechniqueReadingAxis.Attack, TechniqueReadingLevel.Central, "Só de perto")));
        var saved = Assert.Single(after.Assets!.TechniqueReadings!);
        // Só o que foi avaliado aparece: os outros três eixos continuam sem avaliação, e não com zero.
        Assert.Equal([(TechniqueReadingAxis.Attack, TechniqueReadingLevel.Central), (TechniqueReadingAxis.Skills, TechniqueReadingLevel.None)], saved.Axes.Select(axis => (axis.Axis, axis.Level)));
        Assert.Equal(JsonSerializer.Serialize(before.Characters), JsonSerializer.Serialize(after.Characters));
        Assert.Equal(JsonSerializer.Serialize(before.Assets! with { History = null }), JsonSerializer.Serialize(after.Assets with { History = null, TechniqueReadings = null }));
        // Reavaliar troca a leitura inteira, sem juntar com a anterior. Salvar a técnica de novo não a apaga.
        after = Apply(after, Reading(new TechniqueReadingEntry(TechniqueReadingAxis.Energy, TechniqueReadingLevel.Little)));
        after = Apply(after, new(AssetAction.SaveTechnique, Technique: new("own", "Outro nome", "Fixture", "", "", Visibility: AssetVisibility.Campaign)));
        Assert.Equal(TechniqueReadingAxis.Energy, Assert.Single(Assert.Single(after.Assets!.TechniqueReadings!).Axes).Axis);

        Assert.Contains("PRIVATE_READING", JsonSerializer.Serialize(AccessPolicy.Project(after, Gm)));
        Assert.DoesNotContain("PRIVATE_READING", JsonSerializer.Serialize(AccessPolicy.Project(after, Player)));
    }

    [Fact]
    public void AnInvalidReadingIsRefusedWhole()
    {
        var state = Table();
        string? Error(AssetChange change) => AssetEngine.Apply(state, Guid.NewGuid(), change).Error;
        var good = new TechniqueReadingEntry(TechniqueReadingAxis.Attack, TechniqueReadingLevel.Much);
        foreach (var bad in new AssetChange[] { Reading(), Reading(good, good), Reading(good with { Axis = (TechniqueReadingAxis)9 }), Reading(good with { Level = (TechniqueReadingLevel)9 }), Reading(good with { Note = " " }),
            Reading(good) with { TechniqueReading = new("own", "", [good]) }, Reading(good) with { SoulId = "soul" }, new(AssetAction.SaveTechniqueReading, Reason: "Mesa") })
            Assert.Equal("invalid_technique_reading", Error(bad));
        Assert.Equal("technique_not_found", Error(Reading(good) with { TechniqueReading = new("other", "Mesa", [good]) }));
        Assert.Equal("invalid_asset_command", Error(new(AssetAction.SaveSoul, Reason: "Mesa", Soul: new("x", "x"), TechniqueReading: new("own", "Mesa", [good]))));
    }
}
