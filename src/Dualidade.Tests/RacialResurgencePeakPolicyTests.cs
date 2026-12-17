using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialResurgencePeakPolicyTests
{
    [Fact]
    public void PeakUsesHistoricalClassNotNaturalCapAndStockExcludesOnlyProtectedAmount()
    {
        var martial = Sheet() with { Secrets = new(EnergyStock: 10001) };
        var supernatural = martial with { HistoricalClass = CharacterClass.Supernatural };
        Assert.Equal(4, SheetRules.Cap(martial));
        Assert.Equal(6, SheetRules.Cap(supernatural));
        Assert.Equal(6, RacialResurgencePeakPolicy.PeakLevel(martial).Value);
        Assert.Equal(10, RacialResurgencePeakPolicy.PeakLevel(supernatural).Value);
        Assert.Equal(9500m, RacialResurgencePeakPolicy.UsableStock(martial).Value);
        Assert.False(RacialResurgencePeakPolicy.PeakLevel(martial with { HistoricalClass = null }).IsSuccess);
        Assert.False(RacialResurgencePeakPolicy.UsableStock(martial with { Secrets = new() }).IsSuccess);
    }

    [Fact]
    public void TargetsMoribundEnemyBeforeAlliesAndChangesOnlyAfterTrueDeath()
    {
        var ally = Guid.NewGuid();
        var state = Setup(pa: Profile(A) with { Team = "blue" }, pb: Profile(B, x: 1) with { Team = "red" });
        var encounter = Encounter(state);
        encounter = encounter with { Participants = [.. encounter.Participants, new(Profile(ally) with { Team = "blue" })] };
        var enemy = Character(state, B);
        state = state with
        {
            Characters = [.. state.Characters.Where(c => c.Id != B), state.Characters.Single(c => c.Id == B) with
            {
                Sheet = enemy with { CurrentHp = 0, Resources = enemy.Resources! with { Health = enemy.Resources!.Health! with { Life = LifeState.Dying } } }
            }, state.Characters.Single(c => c.Id == A) with { Id = ally }]
        };
        Assert.Equal(B, Assert.Single(RacialResurgencePeakPolicy.Targets(state, encounter, A).Value!));
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with { Resources = c.Sheet!.Resources! with { Health = c.Sheet!.Resources!.Health! with { Life = LifeState.Dead } } }
            } : c).ToList()
        };
        Assert.Equal(ally, Assert.Single(RacialResurgencePeakPolicy.Targets(state, encounter, A).Value!));
    }

    [Fact]
    public void UnknownTeamOrLifeDoesNotAuthorizeAnAllyAttack()
    {
        var state = Setup(pa: Profile(A) with { Team = "blue" });
        Assert.Equal("resurgence_teams_not_confirmed", RacialResurgencePeakPolicy.Targets(state, Encounter(state), A).Error);
        var encounter = Encounter(state) with { Participants = Encounter(state).Participants.Select(p => p with { Profile = p.Profile with { Team = "blue" } }).ToArray() };
        state = state with { Characters = state.Characters.Where(c => c.Id != B).ToList() };
        Assert.Equal("resurgence_target_life_not_confirmed", RacialResurgencePeakPolicy.Targets(state, encounter, A).Error);
    }
}
