using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Rituais: conhecimento, preparo, custo em etapas e registro. Nomes e números daqui são sintéticos.
public sealed partial class CombatTalentsTests
{
    private static readonly RitualDefinition Rite = new("rito", "Rito", "Sintético", "Fixture", 60, 30, 1000, ["Âncora"], ["Espelho", "Tinta"], ["Cristal"], "fixture");
    private static readonly RitualDefinition Passing = new("passagem", "Passagem", "Sintética", "Fixture", 5, 5, 200, ["Vínculo"], [], [], "fixture", TransferShare: .8m);
    private static CampaignState Grimoire(params TalentDefinition[] talents)
    {
        SheetState Full(SheetState x, decimal energy) => x with { Secrets = x.Secrets with { EnergyStock = 1_000_000 }, CurrentEnergy = energy, Resources = (x.Resources ?? new()) with { ControlOverride = 1 } };
        var s = Learn(Setup(), A, talents) with { Encounters = [] }; s = s with { Characters = [.. s.Characters.Select(c => c with { Sheet = Full(c.Sheet!, c.Id == A ? 20_000 : 0) })] };
        return Teach(Ritual(s, new(RitualAction.Import, Definitions: [Rite, Passing])), "rito", "passagem");
    }
    private static CampaignState Teach(CampaignState s, params string[] ids) => ids.Aggregate(s, (x, id) => Ritual(x, new(RitualAction.Teach, A, id)));
    private static Result<CampaignState> TryRitual(CampaignState s, RitualChange c, bool gm = true) => RitualRules.Apply(s, Guid.NewGuid(), c, gm);
    private static CampaignState Ritual(CampaignState s, RitualChange c, bool gm = true) { var r = TryRitual(s, c, gm); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    private static RitualCasting Now(CampaignState s) => s.Rituals!.Castings![^1];
    private static RitualChange On(CampaignState s, RitualAction action, decimal? amount = null, bool approve = false, string? flaw = null, string? reason = null) => new(action, A, CastingId: Now(s).Id, Amount: amount, Approve: approve, Flaw: flaw, Reason: reason);
    private static readonly RitualChange Begin = new(RitualAction.Propose, A, "rito", Factor: InfernalFactor.Component);

    [Fact]
    public void ARitualIsPreparedPaidInStagesAndConcludedByTheMaster()
    {
        var s = Ritual(Grimoire(), Begin, false); Assert.Equal((RitualStatus.Proposed, 60m, 30m, 1000m), (Now(s).Status, Now(s).PreparationMinutes, Now(s).ExecutionMinutes, Now(s).Cost));
        Assert.Equal("ritual_already_open", TryRitual(s, Begin).Error); Assert.Equal("ritual_not_reviewed", TryRitual(s, On(s, RitualAction.Invest, 100), false).Error); Assert.Equal("forbidden", TryRitual(s, On(s, RitualAction.Review), false).Error);
        s = Ritual(s, On(s, RitualAction.Review, 500)); Assert.Equal(1500, Now(s).Cost); s = Ritual(s, On(s, RitualAction.Invest, 1000), false); Assert.Equal(19_000, Character(s, A).CurrentEnergy);
        Assert.Equal("ritual_already_invested", TryRitual(s, On(s, RitualAction.Review, 0)).Error); Assert.Equal("ritual_energy_missing", TryRitual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture")).Error);
        foreach (var bad in new decimal?[] { 501, 0, -1, .5m, null }) Assert.Equal("ritual_investment_invalid", TryRitual(s, On(s, RitualAction.Invest, bad)).Error);
        s = Ritual(s, On(s, RitualAction.Invest, 500), false); Assert.Equal("forbidden", TryRitual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture"), false).Error);
        var done = Ritual(s, On(s, RitualAction.Finish, approve: true, reason: "A passagem abriu.")); Assert.Equal((RitualStatus.Succeeded, "A passagem abriu."), (Now(done).Status, Now(done).Outcome)); Assert.Equal(18_500, Character(done, A).CurrentEnergy);
        // Falhar não devolve a Energy e não faz mais nada com ninguém.
        var failed = Ritual(s, On(s, RitualAction.Finish, reason: "Verso errado.")); Assert.Equal(RitualStatus.Failed, Now(failed).Status); Assert.Equal(JsonSerializer.Serialize(s.Characters), JsonSerializer.Serialize(failed.Characters)); Assert.Equal("ritual_casting_unavailable", TryRitual(failed, On(failed, RitualAction.Cancel)).Error);
    }

    [Fact]
    public void TheRitualTalentsShortenThePreparationCutTheCostAndAllowASwap()
    {
        var s = Ritual(Grimoire(Talent(TalentEffectKind.RitualPreparation, .25m), Talent(TalentEffectKind.RitualSaving, .15m)), Begin); Assert.Equal((45m, 30m, 850m), (Now(s).PreparationMinutes, Now(s).ExecutionMinutes, Now(s).Cost));
        var swap = Begin with { Swap = new("Espelho", "Lâmina polida", true) }; Assert.Equal("ritual_substitution_requires_talent", TryRitual(Grimoire(), swap).Error); var able = Grimoire(Talent(TalentEffectKind.RitualSubstitution));
        Assert.Equal("ritual_component_essential", TryRitual(able, swap with { Swap = new("Âncora", "Outra") }).Error);
        // Quem propõe não se autoriza: a troca só vale depois que o mestre aceita.
        s = Ritual(able, swap, false); Assert.False(Now(s).Swap!.Approved); s = Ritual(Ritual(s, On(s, RitualAction.Review)), new(RitualAction.Invest, A, CastingId: Now(s).Id, Amount: 1000)); Assert.Equal("ritual_swap_refused", TryRitual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture")).Error);
        s = Ritual(s, On(s, RitualAction.Review, approve: true)); Assert.True(TryRitual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture")).IsSuccess);
    }

    [Fact]
    public void AFlawSpoilsTheRitualAndOnlyTheExperiencedNoticesIt()
    {
        CampaignState Flawed(params TalentDefinition[] talents) { var s = Ritual(Grimoire(talents), Begin) with { Members = [new(Guid.Empty, CampaignRole.GameMaster), new(A, CampaignRole.Player)], Access = [new(A, A, true)] }; return Ritual(s, On(s, RitualAction.Review, flaw: "Símbolo invertido")); }
        string? Seen(CampaignState s, Guid who) => AccessPolicy.Project(s, who)!.Rituals!.Castings![0].Flaw;
        var blind = Flawed(); Assert.Equal("Símbolo invertido", Seen(blind, Guid.Empty)); Assert.Null(Seen(blind, A)); Assert.DoesNotContain("invertido", JsonSerializer.Serialize(AccessPolicy.Project(blind, A))); Assert.Equal("Símbolo invertido", Seen(Flawed(Talent(TalentEffectKind.RitualFlaws)), A));
        var paid = Ritual(blind, On(blind, RitualAction.Invest, 1000)); Assert.Equal("ritual_flawed", TryRitual(paid, On(paid, RitualAction.Finish, approve: true, reason: "Fixture")).Error);
        // Corrigido antes de concluir, segue normal.
        var fixedNow = Ritual(paid, On(paid, RitualAction.Review)); Assert.True(TryRitual(fixedNow, On(fixedNow, RitualAction.Finish, approve: true, reason: "Fixture")).IsSuccess);
    }

    [Fact]
    public void ATransferLosesAFifthAndNeverOverfills()
    {
        var ask = new RitualChange(RitualAction.Propose, A, "passagem", Factor: InfernalFactor.InHell, ReceiverId: B, Amount: 5000);
        CampaignState Paid(CampaignState s) { s = Ritual(s, ask); s = Ritual(s, On(s, RitualAction.Review)); return Ritual(s, On(s, RitualAction.Invest, Now(s).Cost)); }
        var s = Paid(Grimoire()); var done = Ritual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture")); Assert.Equal((14_800m, 4000m), (Character(done, A).CurrentEnergy, Character(done, B).CurrentEnergy));
        // O desconto é do ritual: o doador entrega os mesmos 5.000.
        var cheap = Paid(Grimoire(Talent(TalentEffectKind.RitualSaving, .15m))); Assert.Equal((14_830m, 4000m), Ritual(cheap, On(cheap, RitualAction.Finish, approve: true, reason: "Fixture")) is var c ? (Character(c, A).CurrentEnergy, Character(c, B).CurrentEnergy) : default);
        var full = s with { Characters = [.. s.Characters.Select(x => x.Id == B ? x with { Sheet = x.Sheet! with { CurrentEnergy = EnergyRules.Derive(x.Sheet).Value!.Reserve - 3999 } } : x)] }; Assert.Equal("ritual_receiver_full", TryRitual(full, On(full, RitualAction.Finish, approve: true, reason: "Fixture")).Error);
        foreach (var bad in new[] { ask with { Amount = null }, ask with { ReceiverId = A }, ask with { ReceiverId = null }, ask with { Amount = 1.5m }, Begin with { Amount = 5 } }) Assert.Equal("ritual_transfer_invalid", TryRitual(Grimoire(), bad).Error);
    }

    [Fact]
    public void KnowledgeOriginFactorAndFightDecideWhoMayBegin()
    {
        var s = Grimoire(); Assert.Equal("ritual_factor_required", TryRitual(s, Begin with { Factor = null }).Error); Assert.Equal("ritual_not_learned", TryRitual(s, Begin with { CharacterId = B }).Error); Assert.Equal("ritual_already_learned", TryRitual(s, new(RitualAction.Teach, A, "rito")).Error);
        Assert.Equal("ritual_not_learned", TryRitual(Ritual(s, new(RitualAction.Forget, A, "rito")), Begin).Error); Assert.Equal("ritual_unknown", TryRitual(s, new(RitualAction.Teach, B, "nenhum")).Error);
        CampaignState Born(RacialOrigin origin) => s with { Characters = [.. s.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { RacialIdentity = new(origin, null, null, "Fixture") } } : c)] };
        Assert.Equal("ritual_incompatible", TryRitual(Born(RacialOrigin.PureGoddess), new(RitualAction.Teach, B, "rito")).Error); foreach (var origin in new[] { RacialOrigin.Human, RacialOrigin.Hybrid, RacialOrigin.PureDemon }) Assert.True(TryRitual(Born(origin), new(RitualAction.Teach, B, "rito")).IsSuccess);
        var ready = Ritual(s, Begin); ready = Ritual(ready, On(ready, RitualAction.Review)); Assert.Equal("ritual_in_combat", TryRitual(ready with { Encounters = Setup().Encounters }, On(ready, RitualAction.Invest, 1)).Error);
        // A vazão de todas as rodadas da execução é o máximo que cabe nela.
        var weak = ready with { Characters = [.. ready.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Secrets = c.Sheet.Secrets with { EnergyStock = 200 }, CurrentEnergy = 1000 } } : c)] }; Assert.Equal("energy_limit_exceeded", TryRitual(weak, On(weak, RitualAction.Invest, 1000)).Error);
        // Catálogo corrigido não muda o que já foi combinado, e quem não sabe nada não recebe o grimório.
        var changed = Ritual(ready, new(RitualAction.Import, Definitions: [Rite with { Energy = 9 }])); Assert.Equal(1000, Now(changed).Cost); Assert.Equal(2, changed.Rituals!.Definitions!.Length);
        Assert.Null(AccessPolicy.Project(ready with { Members = [new(B, CampaignRole.Player)], Access = [new(B, B, true)] }, B)!.Rituals);
        foreach (var bad in new[] { Rite with { Energy = -1 }, Rite with { ExecutionMinutes = 0 }, Rite with { Name = "" }, Rite with { Auxiliaries = ["x", "x"] }, Passing with { TransferShare = 2 } }) Assert.Equal("ritual_catalog_invalid", TryRitual(s, new(RitualAction.Import, Definitions: [bad])).Error);
        var stored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(ready))!; Assert.Equal(JsonSerializer.Serialize(Now(ready)), JsonSerializer.Serialize(Now(stored))); Assert.DoesNotContain("Rituals", JsonSerializer.Serialize(Setup()));
    }

    // O combinado vale até o fim: corrigir o grimório no meio não muda quanto chega, quanto custa nem quanto demora.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ReimportingTheCatalogueNeverChangesARitualAlreadyProposed(int moment)
    {
        CampaignState Revised(CampaignState s, int now) => now != moment ? s : Ritual(s, new(RitualAction.Import, Definitions: [Passing with { TransferShare = .5m, Energy = 900, PreparationMinutes = 50, ExecutionMinutes = 1 }]));
        var s = Ritual(Grimoire(), new(RitualAction.Propose, A, "passagem", Factor: InfernalFactor.InHell, ReceiverId: B, Amount: 5000)); var agreed = Now(s);
        s = Ritual(Revised(s, 0), On(s, RitualAction.Review)); Assert.Equal((agreed.Cost, agreed.PreparationMinutes, agreed.ExecutionMinutes), (Now(s).Cost, Now(s).PreparationMinutes, Now(s).ExecutionMinutes));
        s = Revised(s, 1); s = Ritual(s, On(s, RitualAction.Invest, 200)); s = Revised(s, 2); s = Ritual(s, On(s, RitualAction.Finish, approve: true, reason: "Fixture"));
        Assert.Equal((14_800m, 4000m), (Character(s, A).CurrentEnergy, Character(s, B).CurrentEnergy));
        // O próximo ritual já nasce com a revisão nova.
        s = Ritual(s, new(RitualAction.Propose, A, "passagem", Factor: InfernalFactor.InHell, ReceiverId: B, Amount: 1000)); Assert.Equal(900, Now(s).Cost);
    }
}
