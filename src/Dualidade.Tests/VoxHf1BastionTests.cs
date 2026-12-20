using Dualidade.Domain;
using Dualidade.Rules;
namespace Dualidade.Tests;

public sealed partial class VoxInstantTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hf1VoxDirectImpactAndAreaConsumeFortressOnceAndPreserveEachTarget(bool area)
    {
        var d = area ? AreaDamageDefinition() : DamageDefinition(); var state = Fixture(d, combat: true, third: area);
        var shield = RacialArsenalTests.Definition(RacialCapabilityKind.Bastion); var pin = new DefinitionPin(shield.Id, shield.Version);
        var targets = area ? new[] { B, C } : new[] { B };
        state = state with
        {
            Assets = state.Assets! with { Catalog = state.Assets.Catalog! with { Manifestations = [.. state.Assets.Catalog!.Manifestations!, shield] }, Scopes = state.Assets.Scopes!.Select(s => s with { Pins = [.. s.Pins, pin] }).ToArray() },
            Encounters = state.Encounters!.Select(e => e with { Participants = e.Participants.Select(p => targets.Contains(p.Profile.CharacterId) ? p with { Profile = p.Profile with { RacialCapabilities = [pin] } } : p).ToArray() }).ToArray(),
            Characters = state.Characters.Select(c => targets.Contains(c.Id) ? c with { Sheet = c.Sheet! with { RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"), Masteries = [.. c.Sheet.Masteries, new(shield.Access.MasteryId!, 5, 0)] } } : c).ToList()
        };
        foreach (var id in targets) state = RacialCapabilityRules.Store(state, id, [new("fort-" + id, pin, RacialCapabilityKind.Bastion, 0, null, 5, "Fixture", Integrity: 1, MaximumIntegrity: 800, ProtectedId: id)]);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        state = Apply(state, Cast(state, d) with { Targets = targets });
        var resolution = area ? AreaDamageVox(1, 1) : DamageVox(11);
        state = Apply(state, resolution);
        foreach (var id in targets) { Assert.Equal(hp - 1, CombatEngineTests.Character(state, id).CurrentHp); Assert.Empty(CombatEngineTests.Character(state, id).Resources!.Arsenal!.Active); }
        var snapshot = System.Text.Json.JsonSerializer.Serialize(state); Assert.False(AssetEngine.Apply(state, Guid.NewGuid(), resolution).IsSuccess); Assert.Equal(snapshot, System.Text.Json.JsonSerializer.Serialize(state));
    }
}
