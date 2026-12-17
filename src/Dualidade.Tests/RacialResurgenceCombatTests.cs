using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialResurgenceCombatTests
{
    private static CampaignState WithSheet(CampaignState state, SheetState sheet) => state with
    {
        Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList()
    };

    private static CampaignState Dead()
    {
        var state = Setup();
        var sheet = Character(state, A);
        return WithSheet(state, sheet with
        {
            CurrentHp = 0,
            CurrentEnergy = 17,
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "fixture"),
            AscensionUsage = new(2),
            ConventionalAscensionActive = false,
            Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dead, DeathFailures = 3 } }
        });
    }

    private static CombatChange Grant() => new(CombatAction.GrantResurgence, Reason: "Fixture", TargetId: A, ResurgenceHistoryConfirmed: true);
    private static CombatChange Damage(decimal amount) => new(CombatAction.DamageResurgenceIntegrity, Reason: "Fixture", TargetId: A, ResurgenceIntegrity: amount);

    // Fixture do ciclo de vida já existente; não é concessão autorizada pelo servidor.
    private static CampaignState ActiveFixture(CampaignState state)
    {
        var result = RacialResurgenceRules.Grant(Character(state, A), Guid.NewGuid(), Encounter(state).Id, false);
        Assert.True(result.IsSuccess, result.Error);
        return WithSheet(state, result.Value!);
    }

    [Fact]
    public void GrantRequiresConfirmedHistoryTrueDeathAndPeakBotIntegration()
    {
        var state = Dead();
        var snapshot = JsonSerializer.Serialize(state);
        Assert.Equal("resurgence_usage_not_confirmed", CombatEngine.Apply(state, Guid.NewGuid(), Grant() with { ResurgenceHistoryConfirmed = null }).Error);
        var dying = WithSheet(state, Character(state, A) with { Resources = Character(state, A).Resources! with { Health = Character(state, A).Resources!.Health! with { Life = LifeState.Dying } } });
        Assert.Equal("resurgence_death_or_stage_not_confirmed", CombatEngine.Apply(dying, Guid.NewGuid(), Grant()).Error);
        Assert.Equal("resurgence_peak_and_bot_required", CombatEngine.Validate(state, Grant()).Error);
        Assert.Equal("resurgence_peak_and_bot_required", CombatEngine.Apply(state, Guid.NewGuid(), Grant()).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        var revived = ActiveFixture(state);
        var sheet = Character(revived, A);
        Assert.Equal(SheetRules.HpMaximum(sheet), sheet.CurrentHp);
        Assert.Equal(EnergyRules.Derive(sheet).Value!.Reserve, sheet.CurrentEnergy);
        Assert.Equal(100m, sheet.Resurgence!.RemainingIntegrity);
        Assert.Equal(Encounter(state).Turn, Encounter(revived).Turn);
        Assert.Equal(Encounter(state).RandomCursor, Encounter(revived).RandomCursor);
        Assert.Equal("resurgence_already_used_in_campaign", CombatEngine.Apply(revived, Guid.NewGuid(), Grant()).Error);
        Assert.Equal("resurgence_encounter_end_requires_resolution", CombatEngine.Apply(revived, Guid.NewGuid(), new(CombatAction.End)).Error);
        Assert.Equal("resurgence_blocks_conventional_ascension", CombatEngine.Apply(revived, Guid.NewGuid(), new(CombatAction.ActivateAscension, ActorId: A)).Error);
    }

    [Fact]
    public void BreakingIntegrityReturnsControlWithoutRefillingAndAwakeningIsNotNaturalTwenty()
    {
        var state = Dead();
        var gm = Guid.NewGuid(); var player = Guid.NewGuid();
        state = state with { Members = [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)], Access = [new(A, player, true)] };
        state = ActiveFixture(state);
        Assert.False(AccessPolicy.CanControl(state, player, A));
        Assert.True(AccessPolicy.CanControl(state, gm, A));
        Assert.NotNull(AccessPolicy.Project(state, player)!.Characters.Single(c => c.Id == A).Sheet);
        var sheet = Character(state, A);
        state = WithSheet(state, sheet with { CurrentHp = 20, CurrentEnergy = 13 });
        state = Do(state, Damage(30));
        Assert.Equal(70m, Character(state, A).Resurgence!.RemainingIntegrity);
        Assert.False(AccessPolicy.CanControl(state, player, A));
        state = Do(state, Damage(100));
        Assert.True(AccessPolicy.CanControl(state, player, A));
        Assert.Equal(20m, Character(state, A).CurrentHp);
        Assert.Equal(13m, Character(state, A).CurrentEnergy);
        Assert.True(CombatValidation.Restricted(CombatValidation.Participant(Encounter(state), A), ActionRestriction.Body));
        Assert.Equal("resurgence_awakening_required", CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.RemoveCondition, TargetId: A, ConditionId: CombatResurgenceRules.AwakeningConditionId)).Error);
        Assert.Null(AccessPolicy.Project(state, player)!.Characters.Single(c => c.Id == A).Sheet!.Private);
        Assert.DoesNotContain(CombatProjection.Project(state, player).Single().Events, e => e.Kind.StartsWith("resurgence_", StringComparison.Ordinal));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.True(Character(state, A).Resurgence!.AwaitingAwakening);
        Assert.Equal(20m, Character(state, A).CurrentHp);
        state = Do(state, new(CombatAction.EndTurn, ActorId: B));
        var strong = Character(state, A) with { Modifiers = [new("will", AttributeKind.Will, ModifierLayer.Temporary, ModifierOperation.Override, 100)] };
        state = WithSheet(state, strong);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.False(Character(state, A).Resurgence!.AwaitingAwakening);
        Assert.False(CombatValidation.Restricted(CombatValidation.Participant(Encounter(state), A), ActionRestriction.Body));
        Assert.Equal(20m, Character(state, A).CurrentHp);
        Assert.Equal(13m, Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void BrokenFormSurvivesEncounterEndAndRestoresUnconsciousConditionInNextEncounter()
    {
        var state = Do(ActiveFixture(Dead()), Damage(100));
        state = Do(state, new(CombatAction.End));
        Assert.True(Character(state, A).Resurgence!.AwaitingAwakening);
        state = Do(state, new(CombatAction.Create, Name: "Novo", Profiles: [Profile(A), Profile(B, x: 1)]));
        var next = state.Encounters!.Single(e => !e.Ended);
        state = Do(state, new(CombatAction.Start, EncounterId: next.Id, PhysicalRolls: [new(20, 1), new(20, 20)]));
        var encounter = state.Encounters!.Single(e => !e.Ended);
        Assert.Equal(B, encounter.Turn!.CharacterId);
        Assert.True(CombatValidation.Restricted(CombatValidation.Participant(encounter, A), ActionRestriction.Body));
        Assert.Equal("resurgence_already_used_in_campaign", CombatEngine.Apply(state, Guid.NewGuid(), Grant() with { EncounterId = encounter.Id }).Error);
    }
    [Fact]
    public void CombatAssistedResurgenceAwakeningUsesDifficulty30WithoutSecondRestoration()
    {
        var state = Do(ActiveFixture(Dead()), Damage(100));
        var sheet = Character(state, A);
        state = WithSheet(state, sheet with { CurrentHp = 20, CurrentEnergy = 13 });
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.True(Character(state, A).Resurgence!.AwaitingAwakening);
        state = Do(state, new(CombatAction.AssistAwakening, ActorId: B, TargetId: A, PhysicalRolls: [new(20, 10)]));
        state = Do(state, new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: []));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.False(Character(state, A).Resurgence!.AwaitingAwakening);
        Assert.Equal(30m, Encounter(state).Events!.Last(e => e.Kind == "resurgence_awakening").AttackTotal);
        Assert.Null(CombatValidation.Participant(Encounter(state), A).AwakeningAssist);
        Assert.Equal(20m, Character(state, A).CurrentHp);
        Assert.Equal(13m, Character(state, A).CurrentEnergy);
    }
}
