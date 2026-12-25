using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed partial class VoxInstantTests
{
    private static CampaignState ReviewedItinerantFixture(ManifestationDefinition d)
    {
        var talent = ReviewedItinerant.Definition();
        var sheet = Sheet(d) with { Talents = [new(talent.Id, talent.Version, talent.Cost)] };
        var state = Fixture(d, sheet, combat: true) with { TalentCatalog = [talent], TalentExecutorAuthorizations = [] };
        var authorized = TalentExecutorRules.SetAuthorization(state, new(talent.Id, talent.Version), A, "Fixture", true);
        Assert.True(authorized.IsSuccess, authorized.Error);
        return authorized.Value!;
    }

    [Fact]
    public void ReviewedItinerantCommitsMovementAndPreservesPrincipalAcrossRounds()
    {
        var d = Definition(); var state = ReviewedItinerantFixture(d);
        Reject(state, Cast(state, d) with { VoxUseMovement = true }, "invalid_vox_cast_command");
        state = Apply(state, Begin(state, d) with { VoxUseMovement = true });
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(state).Turn!.MovementRemaining);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        state = NextRound(state);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(state).Turn!.MovementRemaining);
        Assert.Equal(2, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        var next = Apply(state, Resolve(13));
        Assert.True(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.True(Assert.Single(next.Assets!.Instances!).Recitation!.UseMovement);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong_cost")]
    [InlineData("wrong_version")]
    [InlineData("revoked")]
    [InlineData("legacy")]
    [InlineData("duplicate")]
    public void ReviewedItinerantRequiresExactAcquisitionAndCurrentAuthority(string scenario)
    {
        var d = Definition(); var state = ReviewedItinerantFixture(d);
        var talent = ReviewedItinerant.Definition();
        if (scenario == "revoked")
        {
            var revoked = TalentExecutorRules.SetAuthorization(state, new(talent.Id, talent.Version), A, "Fixture", false);
            Assert.True(revoked.IsSuccess, revoked.Error);
            state = revoked.Value!;
        }
        else if (scenario == "legacy") state = state with { TalentExecutorAuthorizations = null };
        else
        {
            var acquisition = new TalentAcquisition(talent.Id, talent.Version, talent.Cost);
            TalentAcquisition[] acquired = scenario switch
            {
                "missing" => [],
                "wrong_cost" => [acquisition with { Cost = 2 }],
                "wrong_version" => [acquisition with { Version = "other" }],
                _ => [acquisition, acquisition]
            };
            var sheet = state.Characters.Single(c => c.Id == A).Sheet! with { Talents = acquired };
            state = state with
            {
                Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList()
            };
        }
        Reject(state, Begin(state, d) with { VoxUseMovement = true }, "vox_itinerant_talent_required");
    }

    [Fact]
    public void ReviewedItinerantRevocationInterruptsPendingWithoutRefund()
    {
        var d = Definition(); var state = ReviewedItinerantFixture(d);
        state = Apply(state, Begin(state, d) with { VoxUseMovement = true });
        var talent = ReviewedItinerant.Definition();
        var revoked = TalentExecutorRules.SetAuthorization(state, new(talent.Id, talent.Version), A, "Fixture", false);
        Assert.True(revoked.IsSuccess, revoked.Error);
        var next = VoxRecitationRules.InterruptInvalid(revoked.Value!, Guid.NewGuid());
        Assert.Empty(next.Assets!.Recitations!);
        Assert.True(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(next).Turn!.MovementRemaining);
        Assert.Equal(1000m, CombatEngineTests.Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void ReviewedItinerantReservedRevisionCannotLoseExactGateOrEnterGeneration()
    {
        var talent = ReviewedItinerant.Definition(); var state = ReviewedItinerantFixture(Definition());
        Assert.True(SheetCatalog.ValidateStandaloneTalent(talent).IsSuccess);
        foreach (var changed in new[] { talent with { Description = "changed" }, talent with { Effects = null }, talent with { Cost = 2 } })
        {
            Assert.True(ReviewedStarterTalents.RequiresExactDefinition(changed));
            Assert.False(SheetCatalog.ValidateStandaloneTalent(changed).IsSuccess);
            var altered = state with { TalentCatalog = [changed] };
            Assert.False(TalentExecutorRules.SetAuthorization(altered, new(talent.Id, talent.Version), A, "Fixture", true).IsSuccess);
        }
        Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == talent.Id);
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == talent.Id);
    }
}
