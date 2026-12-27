using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class EnergyTalentsTests
{
    private const string V = "test-1";
    private static readonly Guid Hero = Guid.NewGuid();
    private static TalentDefinition Talent(TalentEffectKind kind, decimal? value = null, int? uses = null, string? id = null) =>
        new(id ?? "fx-" + kind, "Talento", "Fixture", 1, 1, [], "Fixture", "fixture", V, true, true, uses, [new(kind, "Fixture", value)], uses is null ? RechargeKind.None : RechargeKind.Short);
    private static EnergyPolicy Policy(string id, decimal cost = 100, EnergyCategory category = EnergyCategory.Conventional, bool maintenance = false) =>
        new(id, id, V, category, cost, true, SurchargeApplies: !maintenance, Maintenance: maintenance, Source: "fixture");
    private static readonly EnergyPolicy[] Policies = [Policy("common"), Policy("innate"), Policy("relic", category: EnergyCategory.Relic), Policy("vox", category: EnergyCategory.Vox),
        Policy("keep", maintenance: true), Policy("keep-vox", category: EnergyCategory.Vox, maintenance: true), Policy("huge", 1500), Policy("beyond", 2100), Policy("shot", 100, EnergyCategory.Strahl) with { IgnoreLimit = true }];

    // Reserva 10.000 e vazão 1.000.
    private static CampaignState Scene(params TalentDefinition[] talents)
    {
        var sheet = SheetRules.Create() with { Level = 1, Secrets = new(EnergyStock: 100000), CurrentEnergy = 10000, CurrentHp = 23 };
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a with { NaturalValue = 10, NaturalBudgetCost = 0 }).ToArray(), Talents = talents.Select(t => new TalentAcquisition(t.Id, t.Version, t.Cost, null, t.MaxUses, t.MaxUses, t.RestRecharge)).ToArray() };
        sheet = sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Passive: [], Policies: Policies, Counters: []) };
        var innate = new ManifestationDefinition("innate-art", V, "Técnica", "", "", ManifestationCategory.Innate, new(default), new([]), new(default), new(), new(), [], "fixture", true, EnergyPolicyIds: ["innate"]);
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [new(Hero, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new(),
            Assets: new(Catalog: new(Manifestations: [innate])), TalentCatalog: talents, TalentRevisionHistory: [], TalentExecutorAuthorizations: []);
        foreach (var t in talents) state = TalentExecutorRules.SetAuthorization(state, new(t.Id, t.Version), Hero, "fixture", true).Value!;
        return state;
    }
    private static SheetState Sheet(CampaignState s) => s.Characters.Single(c => c.Id == Hero).Sheet!;
    private static Result<CampaignState> Try(CampaignState s, ResourceChange change) => ResourceEngine.Apply(s, Guid.NewGuid(), Hero, change);
    private static CampaignState Do(CampaignState s, ResourceChange change) { var done = Try(s, change); Assert.True(done.IsSuccess, done.Error); return done.Value!; }
    // Paga, confere que a prévia disse o mesmo valor e devolve o custo.
    private static (CampaignState State, decimal Cost) Pay(CampaignState s, string id)
    {
        var quoted = EnergyRules.Project(s, Sheet(s), true).Policies.Single(p => p.Id == id).EffectiveCost;
        var next = Do(s, new(ResourceAction.Pay, PolicyIds: [id])); var cost = Sheet(s).CurrentEnergy!.Value - Sheet(next).CurrentEnergy!.Value;
        Assert.Equal(quoted, cost); return (next, cost);
    }
    private static decimal Cost(CampaignState s, string id) => Pay(s, id).Cost;
    private static decimal Second(CampaignState s, string id) => Pay(Pay(s, id).State, id).Cost;
    private static CampaignState Prepare(CampaignState s, TalentEffectKind? kind) => Do(s, new(ResourceAction.PrepareEnergy, Prepare: kind));
    private static int? Uses(CampaignState s) => Sheet(s).Talents.Single().RemainingUses;

    [Fact]
    public void TechniqueSavingReachesInnateAndRelicOnly()
    {
        var s = Scene(Talent(TalentEffectKind.TechniqueSaving, .1m));
        Assert.Equal([100m, 90m, 90m, 100m, 100m], new[] { "common", "innate", "relic", "vox", "keep" }.Select(id => Cost(s, id)));
        Assert.Equal([100m, 90m, 100m], new[] { "innate", "vox", "keep-vox" }.Select(id => Cost(Scene(Talent(TalentEffectKind.VoxSaving, .1m)), id)));
    }

    [Fact]
    public void LowerSurchargeAndUpkeepDoNotAddUpAcrossTalents()
    {
        var plain = Scene(); Assert.Equal((125m, 100m, 100m), (Second(plain, "common"), Cost(plain, "keep"), Cost(plain, "keep-vox")));
        var all = Scene(Talent(TalentEffectKind.SurchargeStep, .2m)); Assert.Equal((120m, 120m), (Second(all, "common"), Second(all, "vox")));
        var vox = Scene(Talent(TalentEffectKind.VoxSurchargeStep, .2m)); Assert.Equal((125m, 120m), (Second(vox, "common"), Second(vox, "vox")));
        var both = Scene(Talent(TalentEffectKind.UpkeepSaving, .15m), Talent(TalentEffectKind.VoxUpkeepSaving, .15m), Talent(TalentEffectKind.SurchargeStep, .2m), Talent(TalentEffectKind.VoxSurchargeStep, .2m));
        Assert.Equal((85m, 85m, 120m), (Cost(both, "keep"), Cost(both, "keep-vox"), Second(both, "vox")));
        // Duas revisões do mesmo desconto: vale o maior, nunca a soma.
        Assert.Equal(80, Cost(Scene(Talent(TalentEffectKind.VoxSaving, .1m), Talent(TalentEffectKind.VoxSaving, .2m, id: "other")), "vox"));
    }

    [Fact]
    public void OnlyAnAuthorizedTalentChangesTheBill()
    {
        var talent = Talent(TalentEffectKind.VoxSaving, .1m); var s = Scene(talent);
        Assert.Equal(100, Cost(TalentExecutorRules.SetAuthorization(s, new(talent.Id, V), Hero, "fixture", false).Value!, "vox"));
        Assert.Equal(100, Cost(s with { TalentExecutorAuthorizations = null }, "vox"));
        // Quem não tem talento não ganha campo novo na ficha gravada.
        var saved = JsonSerializer.Serialize(Pay(Scene(), "vox").State); Assert.DoesNotContain("Rhythm", saved); Assert.DoesNotContain("Prepared", saved);
        foreach (var bad in new[] { Talent(TalentEffectKind.SurchargeStep, .25m), Talent(TalentEffectKind.VoxSaving, 10), Talent(TalentEffectKind.SurchargeWaiver), Talent(TalentEffectKind.DoubleLimit), Talent(TalentEffectKind.MeditationRenewal, 30) })
            Assert.False(TalentEffects.ValidDefinition(bad), bad.Id);
    }

    [Fact]
    public void AlternatingRelievesThePreviousManifestationOncePerRound()
    {
        int Steps(CampaignState s, string id) => (Sheet(s).Resources!.ManifestationOverloads ?? []).SingleOrDefault(o => o.ManifestationId == id)?.Accumulations ?? 0;
        var s = Scene(Talent(TalentEffectKind.SurchargeRelief, 1)); s = Pay(Pay(s, "common").State, "common").State; Assert.Equal(2, Steps(s, "common"));
        s = Pay(s, "relic").State; Assert.Equal((1, 1), (Steps(s, "common"), Steps(s, "relic")));
        // Na mesma rodada, trocar de novo não alivia mais nada.
        s = Pay(s, "common").State; Assert.Equal((2, 1), (Steps(s, "common"), Steps(s, "relic")));
        s = Do(s, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture")); s = Pay(s, "relic").State; Assert.Equal((1, 2), (Steps(s, "common"), Steps(s, "relic")));
        var plain = Pay(Pay(Scene(), "common").State, "relic").State; Assert.Equal(1, Steps(plain, "common"));
    }

    // Em combate conta o turno próprio, inclusive o extra. Reagir no turno alheio ou ganhar ação não abre outro alívio.
    [Fact]
    public void InCombatTheReliefFollowsTheOwnTurnAndNotTheRound()
    {
        int Steps(CampaignState s, string id) => (Sheet(s).Resources!.ManifestationOverloads ?? []).SingleOrDefault(o => o.ManifestationId == id)?.Accumulations ?? 0;
        CampaignState Fight(CampaignState s, CombatChange c) { var done = CombatEngine.Apply(s, Guid.NewGuid(), c); Assert.True(done.IsSuccess, done.Error); return done.Value!; }
        CampaignState Turns(CampaignState s, Guid until) { do s = Fight(s, new(CombatAction.EndTurn, ActorId: s.Encounters!.Single().Turn!.CharacterId)); while (s.Encounters!.Single().Turn!.CharacterId != until); return s; }
        // Paga outra manifestação e confere quantas etapas a anterior perdeu.
        CampaignState Swap(CampaignState s, string id, int relieved) { var from = Sheet(s).Resources!.Rhythm!.Last; var before = Steps(s, from); s = Pay(s, id).State; Assert.Equal(before - relieved, Steps(s, from)); return s; }
        var foe = Guid.NewGuid(); var s = Scene(Talent(TalentEffectKind.SurchargeRelief, 1));
        for (var i = 0; i < 4; i++) s = Pay(Pay(s, "common").State, "vox").State;
        s = s with { Characters = [.. s.Characters, new(foe, "Outro", "", "", "", false, null, Sheet: CombatEngineTests.Sheet(20))] };
        s = Fight(s, new(CombatAction.Create, Name: "Ritmo", Reason: "Fixture", Profiles: [CombatEngineTests.Profile(Hero), CombatEngineTests.Profile(foe, x: 3)]));
        s = Fight(s, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)])); if (s.Encounters!.Single().Turn!.CharacterId != Hero) s = Turns(s, Hero);
        s = Swap(s, "common", 1); s = Swap(s, "vox", 0);
        // No turno do outro, ainda é o mesmo turno próprio.
        s = Turns(s, foe); Assert.True(Sheet(s).Resources!.Rhythm is { OwnTurn: true, ReliefRound: not null });
        s = Turns(s, Hero); s = Swap(s, "common", 1); s = Swap(s, "vox", 0);
        // Turno extra genuíno é turno próprio, na mesma rodada.
        s = Fight(s, new(CombatAction.ExtraTurn, TargetId: Hero, Reason: "Fixture")); var now = s.Timeline!.Seconds; s = Turns(s, Hero); Assert.True(s.Encounters!.Single().Turn!.Extra); Assert.Equal(now, s.Timeline!.Seconds);
        s = Swap(s, "common", 1);
        // Fora de combate volta a contagem de tempo.
        s = Fight(s, new(CombatAction.End, Reason: "Fixture")); Assert.False(Sheet(s).Resources!.Rhythm!.OwnTurn);
    }

    [Fact]
    public void AWaiverIsSpentOnlyWhenThereIsASurchargeToIgnore()
    {
        var s = Prepare(Scene(Talent(TalentEffectKind.SurchargeWaiver, uses: 1)), TalentEffectKind.SurchargeWaiver);
        s = Pay(s, "common").State; Assert.Equal(1, Uses(s)); Assert.NotNull(Sheet(s).Resources!.Prepared);
        var (used, cost) = Pay(s, "common"); Assert.Equal((100m, 0), (cost, Uses(used))); Assert.Null(Sheet(used).Resources!.Prepared);
        // A dispensa não apaga o acúmulo: o próximo uso paga duas etapas.
        Assert.Equal(150, Cost(used, "common")); Assert.Equal("talent_unavailable", Try(used, new(ResourceAction.PrepareEnergy, Prepare: TalentEffectKind.SurchargeWaiver)).Error);
        // Preparar não custa nada, e desistir também não.
        var dropped = Prepare(s, null); Assert.Equal((125m, 1), (Cost(dropped, "common"), Uses(dropped)));
        var vox = Prepare(Scene(Talent(TalentEffectKind.VoxSurchargeWaiver, uses: 1)), TalentEffectKind.VoxSurchargeWaiver);
        Assert.Equal((125m, 100m), (Second(vox, "common"), Second(vox, "vox")));
        Assert.Equal("talent_unavailable", Try(vox, new(ResourceAction.PrepareEnergy, Prepare: TalentEffectKind.VoxSaving)).Error);
        Assert.Equal("invalid_resource_command", Try(vox, new(ResourceAction.Pay, PolicyIds: ["vox"], Prepare: TalentEffectKind.VoxSurchargeWaiver)).Error);
    }

    [Fact]
    public void DoubleLimitServesOneManifestationAndNeverTheBalance()
    {
        var talent = Talent(TalentEffectKind.DoubleLimit, uses: 1); var s = Scene(talent);
        Assert.Equal("energy_limit_exceeded", Try(s, new(ResourceAction.Pay, PolicyIds: ["huge"])).Error);
        s = Prepare(s, TalentEffectKind.DoubleLimit); Assert.Equal(2000, EnergyRules.Project(s, Sheet(s), true).Limit);
        Assert.Equal(1, Uses(Pay(s, "common").State));
        Assert.Equal("energy_limit_exceeded", Try(s, new(ResourceAction.Pay, PolicyIds: ["beyond"])).Error);
        Assert.Equal("energy_limit_exceeded", Try(s, new(ResourceAction.Pay, PolicyIds: ["huge", "common"], Simultaneous: true)).Error);
        var poor = s with { Characters = [s.Characters[0] with { Sheet = Sheet(s) with { CurrentEnergy = 1400 } }] };
        Assert.Equal("insufficient_energy", Try(poor, new(ResourceAction.Pay, PolicyIds: ["huge"])).Error);
        var done = Pay(s, "huge"); Assert.Equal((1500m, 0), (done.Cost, Uses(done.State))); Assert.Equal(1000, EnergyRules.Project(done.State, Sheet(done.State), true).Limit);
        // Autorização retirada depois do preparo: volta a valer a vazão comum.
        var revoked = TalentExecutorRules.SetAuthorization(s, new(talent.Id, V), Hero, "fixture", false).Value!;
        Assert.Equal(1000, EnergyRules.Project(revoked, Sheet(revoked), true).Limit); Assert.Equal("energy_limit_exceeded", Try(revoked, new(ResourceAction.Pay, PolicyIds: ["huge"])).Error);
    }

    [Fact]
    public void APreparationBelongsToTheExactAcquisitionThatPaidForIt()
    {
        var kind = TalentEffectKind.DoubleLimit; ResourceChange huge = new(ResourceAction.Pay, PolicyIds: ["huge"]);
        TalentDefinition one = Talent(kind, uses: 1, id: "fx-one"), two = Talent(kind, uses: 1, id: "fx-two");
        int? Left(CampaignState at, string id) => Sheet(at).Talents.Single(t => t.DefinitionId == id).RemainingUses;
        CampaignState Edit(CampaignState at, Func<TalentAcquisition[], TalentAcquisition[]> edit) => at with { Characters = [at.Characters[0] with { Sheet = Sheet(at) with { Talents = edit(Sheet(at).Talents) } }] };
        // Sem a fonte: a prévia mostra a vazão comum, a cobrança recusa e nada é debitado de outra fonte.
        void Lost(CampaignState at)
        {
            Assert.Equal(1000, EnergyRules.Project(at, Sheet(at), true).Limit); var before = JsonSerializer.Serialize(at);
            Assert.Equal("energy_limit_exceeded", Try(at, huge).Error); Assert.Equal(before, JsonSerializer.Serialize(at));
            var paid = Pay(at, "common").State; Assert.Equal(Sheet(at).Talents.Select(t => t.RemainingUses), Sheet(paid).Talents.Select(t => t.RemainingUses));
        }
        var ready = Prepare(Scene(one, two), kind); var source = Sheet(ready).Resources!.Prepared!; var other = source.TalentId == one.Id ? two.Id : one.Id;
        Assert.Equal((kind, V), (source.Effect, source.Version)); Assert.Equal((1, 1), (Left(ready, one.Id), Left(ready, two.Id)));
        // Débito exato: só a fonte preparada paga. Gravar e reler o estado não troca a fonte.
        var done = Pay(JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(ready))!, "huge").State; Assert.Equal((0, 1), (Left(done, source.TalentId), Left(done, other)));
        // A esgotada não esconde a outra: o preparo seguinte já sai da que tem uso.
        var second = Prepare(done, kind); Assert.Equal(other, Sheet(second).Resources!.Prepared!.TalentId); Assert.Equal(0, Left(Do(second, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture")) is var later ? Pay(later, "huge").State : later, other));
        // Autorização retirada, talento removido, revisão trocada ou uso já gasto: a outra fonte não assume.
        Lost(TalentExecutorRules.SetAuthorization(ready, new(source.TalentId, V), Hero, "fixture", false).Value!);
        Lost(Edit(ready, all => [.. all.Where(t => t.DefinitionId != source.TalentId)]));
        Lost(Edit(ready, all => [.. all.Select(t => t.DefinitionId == source.TalentId ? t with { RemainingUses = 0 } : t)]));
        var next = (source.TalentId == one.Id ? one : two) with { Version = "test-2" };
        var revised = ready with { TalentCatalog = [next, source.TalentId == one.Id ? two : one], TalentRevisionHistory = [source.TalentId == one.Id ? one : two] };
        revised = TalentExecutorRules.SetAuthorization(revised, new(next.Id, "test-2"), Hero, "fixture", true).Value!;
        Lost(Edit(revised, all => [.. all.Select(t => t.DefinitionId == source.TalentId ? t with { Version = "test-2" } : t)]));
        // Tirar a outra fonte não mexe no preparo.
        Assert.Equal(0, Left(Pay(TalentExecutorRules.SetAuthorization(ready, new(other, V), Hero, "fixture", false).Value!, "huge").State, source.TalentId));
    }

    [Fact]
    public void MeditationAndSleepRecoverMoreAndRenewalDoublesTheFirstMinutes()
    {
        decimal Rest(CampaignState s, bool renewal, params ActivityInterval[] plan)
        {
            s = s with { Characters = [s.Characters[0] with { Sheet = Sheet(s) with { CurrentEnergy = 0 } }] };
            return Sheet(Do(s, new(ResourceAction.Rest, Rest: new(plan[^1].EndOffset, [new(Hero, plan, Renewal: renewal)]), Reason: "Fixture"))).CurrentEnergy!.Value;
        }
        ActivityInterval meditation = new(0, 3600, ActivityKind.Meditation), sleep = new(0, 3600, ActivityKind.Sleep);
        // Os 10 minutos de entrada na meditação contam como repouso.
        Assert.Equal((750m, 1250m), (Rest(Scene(), false, meditation), Rest(Scene(), false, sleep)));
        var s = Scene(Talent(TalentEffectKind.MeditationRecovery, .25m), Talent(TalentEffectKind.SleepRecovery, .2m)); Assert.Equal((916m, 1500m), (Rest(s, false, meditation), Rest(s, false, sleep)));
        var renew = Scene(Talent(TalentEffectKind.MeditationRenewal, 30, 1)); Assert.Equal((750m, 1150m), (Rest(renew, false, meditation), Rest(renew, true, meditation)));
        // Os 30 minutos somam os trechos de meditação, mesmo com outra atividade no meio; cada um pede a própria entrada.
        Assert.Equal(700, Rest(renew, true, new(0, 1200, ActivityKind.Meditation), new(1200, 2400, ActivityKind.Combat), new(2400, 3600, ActivityKind.Meditation)));
        // Com o talento, 5 minutos bastam; e um segundo trecho emendado não recomeça.
        Assert.Equal(775, Rest(Scene(Talent(TalentEffectKind.MeditationEntry, .5m)), false, meditation)); Assert.Equal(750, Rest(Scene(), false, new(0, 1800, ActivityKind.Meditation), new(1800, 3600, ActivityKind.Meditation)));
        Result<CampaignState> Ask(CampaignState at, bool renewal, ActivityInterval plan) => Try(at, new(ResourceAction.Rest, Rest: new(3600, [new(Hero, [plan], Renewal: renewal)]), Reason: "Fixture"));
        Assert.Equal("renewal_requires_meditation", Ask(renew, true, sleep).Error); Assert.Equal("talent_unavailable", Ask(Scene(), true, meditation).Error);
        // Só o servidor marca o trecho em dobro.
        Assert.Equal("invalid_rest_plan", Ask(renew, false, meditation with { Renewed = true }).Error);
        Assert.Equal(0, Uses(Ask(renew, true, meditation).Value!)); Assert.Equal(1, Uses(renew));
    }
}
