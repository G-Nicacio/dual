using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialCapabilityPackageTests
{
    private static readonly RacialAbility[] Demonic = [RacialAbility.Strahl, RacialAbility.Blutspur, RacialAbility.Hollenschrei];
    private static readonly RacialAbility[] Divine = [RacialAbility.Zbrojownia, RacialAbility.Doskonalosc, RacialAbility.Hartowanie, RacialAbility.Trwanie, RacialAbility.Cisza, RacialAbility.Przeskok,
        RacialAbility.Kotwica, RacialAbility.Bastion, RacialAbility.Klatka, RacialAbility.Odbicie, RacialAbility.Rozbicie];

    private static CampaignState Table(RacialOrigin origin, RacialAbility[] learned, bool locked = true)
    {
        var sheet = Sheet(320) with
        {
            RacialIdentity = new(origin, origin == RacialOrigin.PureDemon ? RacialEnergyNature.Demonic : RacialEnergyNature.Divine, null, "Fixture"),
            RacialKnowledge = learned.Length == 0 ? null : learned,
            AllocationLocked = locked,
            CurrentEnergy = 9000
        };
        return new(Guid.NewGuid(), "Mesa", 0, [], [new(A, "A", "", "", "", true, null, Sheet: sheet), new(B, "B", "", "", "", true, null, Sheet: Sheet(320))], [], [], [], [], [], [], [], Timeline: new());
    }
    private static RacialCapabilityPreparation Prepared(CampaignState state) =>
        RacialCapabilityPackage.Prepare(state, Guid.NewGuid(), A, "Fixture") is { IsSuccess: true, Value: { } value } ? value : throw new InvalidOperationException(RacialCapabilityPackage.Prepare(state, Guid.NewGuid(), A, "Fixture").Error);
    private static DefinitionPin Pin(RacialAbility ability) => new(RacialCapabilityPackage.Id(ability), RacialCapabilityPackage.Version);

    private static CampaignState Fight(CampaignState state)
    {
        var pins = RacialCapabilityPackage.Prepared(state, Character(state, A)).ToDictionary(item => item.Ability, item => item.Pin);
        var profile = Profile(A) with
        {
            Attacks = pins.TryGetValue(RacialAbility.Strahl, out var strahl) ? [Attack(), Attack("strahl") with { Strahl = strahl }] : [Attack()],
            Regeneration = pins.GetValueOrDefault(RacialAbility.Regeneration),
            Hartowanie = pins.GetValueOrDefault(RacialAbility.Hartowanie),
            Trwanie = pins.GetValueOrDefault(RacialAbility.Trwanie),
            RacialCapabilities = [.. pins.Where(pair => pair.Key is not (RacialAbility.Strahl or RacialAbility.Regeneration or RacialAbility.Hartowanie or RacialAbility.Trwanie)).Select(pair => pair.Value)],
            Anatomy = [new("wings", "Asas")]
        };
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [profile, Profile(B, x: 10)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }

    [Fact]
    public void EveryDefinitionIsValidForItsOwnExecutorAndKeepsTheRecordedPrice()
    {
        foreach (var ability in Enum.GetValues<RacialAbility>().Where(RacialCapabilityPackage.Automatic))
        {
            var definition = RacialCapabilityPackage.Definition(ability);
            Assert.True(AssetCatalogRules.ValidManifestation(definition), ability.ToString());
            Assert.Equal(ability, RacialCapabilityPackage.Of(definition));
            Assert.Equal((definition.EnergyPolicyIds ?? []).Concat(definition.MaintenancePolicyIds ?? []), RacialCapabilityPackage.Policies(ability).Select(policy => policy.Id));
            Assert.All(RacialCapabilityPackage.Policies(ability), policy => Assert.True(EnergyRules.ValidatePolicy(policy).IsSuccess));
        }
        decimal[] Costs(RacialAbility ability) => [.. RacialCapabilityPackage.Policies(ability).Select(policy => policy.ReferenceCost)];
        Assert.Equal([5000m], Costs(RacialAbility.Strahl));
        Assert.Equal([200m, 100m], Costs(RacialAbility.Hartowanie));
        Assert.Equal([3000m, 400m], Costs(RacialAbility.Trwanie));
        Assert.Equal([1500m], Costs(RacialAbility.Doskonalosc));
        Assert.Empty(Costs(RacialAbility.Flight));
    }

    [Fact]
    public void APreparedDemonFightsWithStrahlRegenerationAndTheArsenal()
    {
        var state = Table(RacialOrigin.PureDemon, Demonic);
        var frozen = JsonSerializer.Serialize(state);
        var prepared = Prepared(state);
        Assert.Equal([RacialAbility.Strahl, RacialAbility.Regeneration, RacialAbility.Blutspur, RacialAbility.Hollenschrei], prepared.Added);
        Assert.Empty(prepared.Missing);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
        // Só entra revisão e preço: nada de Energy, HP, posto ou conhecimento novo.
        var (before, after) = (Character(state, A), Character(prepared.State, A));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after with { Resources = after.Resources! with { Policies = before.Resources!.Policies, PolicyBindings = before.Resources!.PolicyBindings } }));

        var fight = Fight(prepared.State);
        var e = Encounter(fight);
        Assert.True(StrahlRules.Bind(fight, A, e.Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single(a => a.Id == "strahl"), e).IsSuccess);
        Assert.True(RegenerationRules.Bind(fight, e, A).IsSuccess);
        Assert.All(new[] { RacialAbility.Blutspur, RacialAbility.Hollenschrei }, ability => Assert.True(RacialCapabilityRules.Bind(fight, e, A, Pin(ability)).IsSuccess));
        var energy = Character(fight, A).CurrentEnergy;
        var cast = Do(fight, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "strahl"));
        if (Encounter(cast).Pending is not null)
            cast = Do(cast, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 20)]));
        Assert.True(Character(cast, A).CurrentEnergy < energy);
    }

    [Fact]
    public void APreparedGoddessUsesWhatIsDefinedAndOnlyKlatkaWaitsForTheMaster()
    {
        var prepared = Prepared(Table(RacialOrigin.PureGoddess, Divine));
        Assert.Equal([RacialAbility.Klatka], prepared.Missing);
        Assert.Equal(11, prepared.Added.Length);
        var fight = Fight(prepared.State);
        var e = Encounter(fight);
        Assert.True(HartowanieLifecycleRules.Bind(fight, e, A, Pin(RacialAbility.Hartowanie)).IsSuccess);
        Assert.True(TrwanieCombatRules.Bind(fight, e, A, Pin(RacialAbility.Trwanie)).IsSuccess);
        Assert.All(new[] { RacialAbility.Flight, RacialAbility.Zbrojownia, RacialAbility.Cisza, RacialAbility.Przeskok, RacialAbility.Kotwica, RacialAbility.Bastion, RacialAbility.Odbicie, RacialAbility.Rozbicie },
            ability => Assert.True(RacialCapabilityRules.Bind(fight, e, A, Pin(ability)).IsSuccess, ability.ToString()));
        var silent = Do(fight, new(CombatAction.UseRacialCapability, ActorId: A, Racial: new(Pin(RacialAbility.Cisza))));
        Assert.Equal(RacialCapabilityKind.Cisza, Assert.Single(Character(silent, A).Resources!.Arsenal!.Active!).Kind);
        Assert.Equal(9000 - EnergyRules.Cost(RacialCapabilityPackage.Policies(RacialAbility.Cisza)[0], EnergyRules.Derive(Character(fight, A)).Value!, 0), Character(silent, A).CurrentEnergy);
    }

    [Fact]
    public void PreparingRegistersOnlyWhatIsKnownAndNeverRewritesAPrice()
    {
        var some = Prepared(Table(RacialOrigin.PureGoddess, [RacialAbility.Bastion]));
        Assert.Equal([RacialAbility.Flight, RacialAbility.Bastion], some.Added);
        string? Error(CampaignState state, string reason = "Fixture") => RacialCapabilityPackage.Prepare(state, Guid.NewGuid(), A, reason).Error;
        Assert.Equal("racial_preparation_ready", Error(some.State));
        Assert.Equal("racial_preparation_nothing_known", Error(Table(RacialOrigin.Human, [])));
        Assert.Equal("reason_required", Error(Table(RacialOrigin.PureGoddess, []), ""));
        Assert.Equal("racial_preparation_unavailable", Error(Fight(some.State)));
        // Aprendeu mais uma depois: entra só ela, e o preço de Bastion continua o mesmo registro.
        var sheet = Character(some.State, A);
        var more = some.State with { Characters = [some.State.Characters[0] with { Sheet = sheet with { RacialKnowledge = [RacialAbility.Bastion, RacialAbility.Cisza] } }, some.State.Characters[1]] };
        Assert.Equal([RacialAbility.Cisza], Prepared(more).Added);
        Assert.Equal(sheet.Resources!.Policies!, Character(Prepared(more).State, A).Resources!.Policies!.Take(sheet.Resources!.Policies!.Length));
    }
}
