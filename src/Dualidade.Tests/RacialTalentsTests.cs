using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.CombatTalentsTests;

namespace Dualidade.Tests;

// Cada talento racial comparado com a mesma cena sem ele: muda só o número que promete.
public sealed partial class RacialArsenalTests
{
    private static CampaignState Know(CampaignState s, Guid who, TalentEffectKind kind, decimal? value = null, int? uses = null) => Learn(s, who, Talent(kind, value, uses));
    private static CampaignState Goddess(bool map = false) => Ready(map: map);
    private static CampaignState Demon() => Ready(RacialOrigin.PureDemon);

    [Fact]
    public void DeliberateRegenerationGrowsAndGetsCheaper()
    {
        var plain = RegenerationTests.Ready(); decimal Healed(CampaignState s) => Character(s, A).Resources!.Regeneration!.Receipts!.Single().Quote.HealedHp;
        decimal Reference(CampaignState s) => Character(s, A).Resources!.Regeneration!.Receipts!.Single().Quote.ReferenceCost;
        CombatChange regenerate = new(CombatAction.Regenerate, ActorId: A, Regeneration: new(1000, ["wound"], []));
        var common = Do(plain, regenerate); var max = SheetRules.HpMaximum(Character(plain, A));
        Assert.Equal(Healed(common) + max * .03m, Healed(Do(Know(plain, A, TalentEffectKind.RegenerationLimit, .03m), regenerate)));
        var cheap = Do(Know(plain, A, TalentEffectKind.RegenerationSaving, .1m), regenerate);
        Assert.Equal(Healed(common), Healed(cheap)); Assert.Equal(Reference(common) * .9m, Reference(cheap));
        // A automática não ganha o limite da deliberada.
        var ended = Do(Know(plain, A, TalentEffectKind.RegenerationLimit, .03m), new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(Healed(Do(plain, new(CombatAction.EndTurn, ActorId: A))), Healed(ended));
    }

    [Fact]
    public void FreeRegenerationSpendsTheTalentInsteadOfTheBonusAction()
    {
        CombatChange regenerate = new(CombatAction.Regenerate, ActorId: A, Regeneration: new(1000, ["wound"], []), UseTalent: true); var plain = RegenerationTests.Ready();
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(plain, regenerate with { EncounterId = Encounter(plain).Id }).Error);
        var paid = Do(plain, regenerate with { UseTalent = false }); var free = Do(Know(plain, A, TalentEffectKind.FreeRegeneration, uses: 1), regenerate);
        Assert.True(Encounter(free).Turn!.BonusAvailable); Assert.Equal(Character(paid, A).CurrentHp, Character(free, A).CurrentHp); Assert.Equal(Character(paid, A).CurrentEnergy, Character(free, A).CurrentEnergy);
        Assert.Equal(0, Character(free, A).Talents.Single().RemainingUses);
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(free, regenerate with { EncounterId = Encounter(free).Id }).Error);
        Assert.Equal("invalid_combat_command", CombatEngine.Validate(free, new(CombatAction.Dash, EncounterId: Encounter(free).Id, ActorId: A, UseTalent: true)).Error);
    }

    [Fact]
    public void InstinctEdgeNeedsTheRacialInstinct()
    {
        decimal Passive(CampaignState s) => CombatAttackResolution.Defenses(new CombatSession(s, Encounter(s), Guid.NewGuid(), null), A).Passive;
        var demon = Demon(); var goddess = Goddess();
        Assert.Equal(Passive(demon) + 2, Passive(Know(demon, A, TalentEffectKind.InstinctEdge, 2))); Assert.Equal(Passive(goddess), Passive(Know(goddess, A, TalentEffectKind.InstinctEdge, 2)));
        Assert.Equal(CombatMath.Skill(Character(demon, A), "instinct", demon) + 2, CombatMath.Skill(Character(demon, A) with { Talents = Character(Know(demon, A, TalentEffectKind.InstinctEdge, 2), A).Talents }, "instinct", Know(demon, A, TalentEffectKind.InstinctEdge, 2)));
    }

    [Fact]
    public void TrackingDoublesItsReachAndOnlyMarksWhoIsInsideIt()
    {
        CampaignState Track(CampaignState s, decimal distance) => s with
        {
            Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { Arsenal = new([new("track", Pin(RacialCapabilityKind.Blutspur), RacialCapabilityKind.Blutspur, 0, 3600, 5, "Fixture", TrackedTargetId: B)]) } } } : c).ToList(),
            Encounters = [Encounter(s) with { Participants = [.. Encounter(s).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(distance) } } : p)] }]
        };
        decimal Bonus(CampaignState s) => RacialTalents.Tracked(new CombatSession(s, Encounter(s), Guid.NewGuid(), null), A, B);
        var near = Track(Demon(), 150); Assert.Equal(0, Bonus(near)); Assert.Equal(2, Bonus(Know(near, A, TalentEffectKind.TrackedAccuracy, 2)));
        var far = Track(Demon(), 300); Assert.Equal(0, Bonus(Know(far, A, TalentEffectKind.TrackedAccuracy, 2)));
        Assert.Equal(2, Bonus(Learn(far, A, Talent(TalentEffectKind.TrackedAccuracy, 2), Talent(TalentEffectKind.TrackingReach, 1))));
        Assert.Equal(200, RacialTalents.TrackingRange(far, Character(far, A), 5)); Assert.Equal(400, RacialTalents.TrackingRange(Know(far, A, TalentEffectKind.TrackingReach, 1), Character(Know(far, A, TalentEffectKind.TrackingReach, 1), A), 5));
    }

    [Fact]
    public void RoarGetsHarderToResist()
    {
        // B grita durante o ataque de A; quem não passa resolve a interrupção com o total que tirou.
        bool Resisted(CampaignState s, int natural)
        {
            s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
            s = Do(s, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 6), new(6, 6), new(20, natural)] });
            return Encounter(s).Pending is not null;
        }
        // CD 11 + MOD contra 1d20 + MOD iguais: 11 e 12 passam, a menos que o rugido exija 13.
        var demon = Both(Ready(RacialOrigin.PureDemon, rank: 0)); var louder = Know(demon, B, TalentEffectKind.RoarDifficulty, 2);
        Assert.False(Resisted(demon, 10)); Assert.True(Resisted(demon, 11)); Assert.False(Resisted(louder, 12)); Assert.True(Resisted(louder, 13));
    }

    [Fact]
    public void ForgedWeaponIsTougherAndCanBeMadeWithTheBonusAction()
    {
        var model = new ItemModel("fixture-sword", "1", "Espada sintética", ItemKind.Weapon, "Fixture", true, AssetVisibility.Controller, MaximumIntegrity: 30, Weapon: new("long-blades", [new(1, 6)], [AttributeKind.Strength], 2, 1));
        var state = Goddess(); state = state with { Assets = state.Assets! with { Catalog = state.Assets!.Catalog! with { Items = [model] } } };
        var pin = Pin(RacialCapabilityKind.Zbrojownia); var forge = Use(RacialCapabilityKind.Zbrojownia, new(pin, ModelId: model.Id, ModelVersion: model.Version)); var quick = forge with { Racial = forge.Racial! with { BonusActivation = true } };
        Assert.Equal(700 * 1.25m, Assert.Single(Do(Know(state, A, TalentEffectKind.ForgeIntegrity, .25m), forge).Assets!.Items!).Integrity);
        Assert.Equal("racial_bonus_unavailable", CombatEngine.Apply(state, Guid.NewGuid(), quick).Error);
        var made = Do(Know(state, A, TalentEffectKind.QuickForge), quick); Assert.True(Encounter(made).Turn!.MainAvailable); Assert.False(Encounter(made).Turn!.BonusAvailable); Assert.Single(made.Assets!.Items!);
    }

    [Fact]
    public void FlightAndLeapReachFurther()
    {
        var state = Goddess(map: true); var profile = state.Arena!.Instance!.Profiles[0]; var faster = Know(state, A, TalentEffectKind.FlightMovement, .25m);
        Assert.Equal(1.25m, RacialCapabilityRules.FlightProfile(faster, Encounter(faster), profile).RacialFlightMultiplier);
        // Mestre salta 3 vezes o deslocamento.
        var limit = 3 * CombatMovement.Maximum(state, Encounter(state), A); var d = Definition(RacialCapabilityKind.Przeskok); var longer = Know(state, A, TalentEffectKind.LeapReach, .25m);
        string? Leap(CampaignState s, decimal x) => RacialArsenalEffects.Przeskok(s, Encounter(s).Id, A, d, new(x), 5, WideOpen(s)).Error;
        Assert.Null(Leap(state, limit)); Assert.Equal("racial_destination_unavailable", Leap(state, limit * 1.25m)); Assert.Null(Leap(longer, limit * 1.25m)); Assert.Equal("racial_destination_unavailable", Leap(longer, limit * 1.25m + 1));
    }
    // A mesma cena sem nada no caminho e larga o bastante para medir só o alcance.
    private static SpatialScene WideOpen(CampaignState s) => PerceptionService.Scene(s, Encounter(s)) is var scene ? scene with { Entities = [], Bounds = scene.Bounds with { Maximum = new(500, scene.Bounds.Maximum.Y, scene.Bounds.Maximum.Z) } } : throw new InvalidOperationException();

    [Fact]
    public void BarriersHoldMoreAndBreakEasier()
    {
        var hall = KlatkaDefinition(Goddess(map: true)); var cage = Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0)));
        Assert.Equal(3000 * 1.2m, Assert.Single(Character(Do(Know(hall, A, TalentEffectKind.CageIntegrity, .2m), cage), A).Resources!.Arsenal!.Active).MaximumIntegrity);
        var fortress = Use(RacialCapabilityKind.Bastion, new(Pin(RacialCapabilityKind.Bastion), Fortress: true)); decimal Capacity(CampaignState s) => Assert.Single(Character(Do(s, fortress), A).Resources!.Arsenal!.Active).MaximumIntegrity!.Value;
        Assert.Equal(Capacity(Goddess()) * 1.2m, Capacity(Know(Goddess(), A, TalentEffectKind.BastionResistance, .2m)));

        // Dificuldade igual ao bônus de quem rompe, mais 11: o talento abaixa o dado necessário em 2.
        bool Broken(bool talent, int face)
        {
            var s = Both(KlatkaDefinition(Ready(map: true)), x: 3.6m); if (talent) s = Know(s, B, TalentEffectKind.RuptureBonus, 2);
            s = Do(Do(Do(s, cage), new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None)), new(CombatAction.EndTurn, ActorId: A));
            var root = Assert.Single(Character(s, A).Resources!.Arsenal!.Active);
            s = Do(s, Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: root.EntityId), B) with { PhysicalRolls = [new(20, face)] });
            return Character(s, A).Resources!.Arsenal!.Active.Length == 0;
        }
        Assert.False(Broken(false, 10)); Assert.True(Broken(false, 11)); Assert.False(Broken(true, 8)); Assert.True(Broken(true, 9));
    }

    [Fact]
    public void SilenceBonusNeedsTheSilence()
    {
        var quiet = Do(Goddess(), Use(RacialCapabilityKind.Cisza)); decimal Bonus(CampaignState s) => RacialTalents.Interruption(s, Character(s, A), s.Timeline?.Seconds ?? 0);
        Assert.Equal(7, Bonus(quiet)); Assert.Equal(9, Bonus(Know(quiet, A, TalentEffectKind.SilenceBonus, 2))); Assert.Equal(0, Bonus(Know(Goddess(), A, TalentEffectKind.SilenceBonus, 2)));
    }

    [Fact]
    public void PerfectionCostsLessAndAmplifiesOnlyTheChosenTechnique()
    {
        var active = Do(Goddess(), Use(RacialCapabilityKind.Doskonalosc)); decimal Multiplier(CampaignState s) => EnergyRules.Derive(s, Character(s, A)).Value!.CapabilityCostMultiplier;
        Assert.Equal(1.25m, Multiplier(active)); Assert.Equal(1.15m, Multiplier(Know(active, A, TalentEffectKind.PerfectionSurcharge, .15m)));
        Assert.Equal(1, Multiplier(Know(Goddess(), A, TalentEffectKind.PerfectionSurcharge, .15m)));
        var technique = Definition(RacialCapabilityKind.Doskonalosc) with { Category = ManifestationCategory.Innate, Origin = new(EntityKind.Character, TechniqueId: "mine"), Targeting = new(), AmplifiableParameters = [new("radius", TechniqueParameterKind.Range, 10, "Fixture")] };
        var sheet = Character(active, A); SheetState Chosen(string id) => sheet with { Resources = sheet.Resources! with { Arsenal = sheet.Resources!.Arsenal! with { Active = [.. sheet.Resources.Arsenal.Active.Select(a => a with { ChosenTechniqueId = id })] } } };
        var wiser = Know(active, A, TalentEffectKind.PerfectionAmplification, .25m); decimal Radius(string id, CampaignState s) => TechniqueAmplificationRules.Parameter(Chosen(id) with { Talents = Character(s, A).Talents }, technique, "radius", s).Value;
        Assert.Equal(20, Radius("mine", active)); Assert.Equal(22.5m, Radius("mine", wiser)); Assert.Equal(10, Radius("other", wiser));
    }

    [Fact]
    public void SustainedBodyLastsOneMoreRound()
    {
        int Rounds(CampaignState s) => Encounter(TrwanieLifecycleTests.Activate(s)).Participants[0].Trwanie!.Binding.MaximumRounds;
        Assert.Equal(3, Rounds(TrwanieLifecycleTests.Ready(1))); Assert.Equal(4, Rounds(Know(TrwanieLifecycleTests.Ready(1), A, TalentEffectKind.SustainedRounds, 1)));
    }
}
