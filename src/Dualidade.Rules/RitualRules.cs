using Dualidade.Domain;

namespace Dualidade.Rules;

// Parâmetros do CCO de 27/12/2026. Execução manual e narrativa: aqui ficam só conhecimento, tempo, custo, etapas de Energy e registro.
public static class RitualRules
{
    public const int Kept = 50;
    private static Result<CampaignState> Fail(string error) => Result<CampaignState>.Fail(error);
    private static bool Text(string? value, int maximum, bool required = true) => AssetCatalogRules.Text(value, maximum, required);
    private static bool Open(RitualCasting c) => c.Status is RitualStatus.Proposed or RitualStatus.Ready;
    private static SheetState? Sheet(CampaignState state, Guid? id) => state.Characters.FirstOrDefault(c => c.Id == id)?.Sheet;
    private static CampaignState Store(CampaignState state, RitualState rituals) => state with { Rituals = rituals };
    private static CampaignState Store(CampaignState state, Guid id, SheetState sheet) => state with { Characters = [.. state.Characters.Select(c => c.Id == id ? c with { Sheet = sheet } : c)] };

    private static bool Parts(string[]? parts) => parts is { Length: <= 20 } && parts.All(p => Text(p, 200)) && parts.Distinct(StringComparer.Ordinal).Count() == parts.Length;
    public static bool Valid(RitualDefinition? d) => d is not null && Text(d.Id, 80) && Text(d.Name, 100) && Text(d.Translation, 100, false) && Text(d.Description, 2000) && Text(d.Source, 1000) && Text(d.Limits, 2000, false)
        && d.PreparationMinutes is >= 0 and <= 100_000 && d.ExecutionMinutes is > 0 and <= 100_000 && d.Energy is >= 0 and <= 1_000_000_000 && d.Energy == decimal.Truncate(d.Energy)
        && Parts(d.Essentials) && Parts(d.Auxiliaries) && Parts(d.Substitutes) && d.TransferShare is null or (> 0 and <= 1);

    // Deusa pura é incompatível; qualquer outra origem pode aprender.
    public static bool Incompatible(SheetState sheet) => sheet.RacialIdentity?.Origin == RacialOrigin.PureGoddess;
    public static decimal Preparation(CampaignState state, SheetState sheet, RitualDefinition d) => d.PreparationMinutes * (1 - TalentEffects.Value(state, sheet, TalentEffectKind.RitualPreparation));
    // O desconto é sobre o custo do ritual. A Energy transferida é entregue inteira.
    public static decimal Cost(CampaignState state, SheetState sheet, RitualDefinition d, decimal extra = 0) => Numbers.Ceil((d.Energy + extra) * (1 - TalentEffects.Value(state, sheet, TalentEffectKind.RitualSaving)));
    public static decimal Received(RitualDefinition d, decimal given) => Numbers.Floor(given * (d.TransferShare ?? 0));

    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, RitualChange c, bool gm)
    {
        if (!Enum.IsDefined(c.Action) || !Text(c.Reason ?? "", 1000, false)) return Fail("invalid_ritual_command");
        if (!gm && c.Action is not (RitualAction.Propose or RitualAction.Invest or RitualAction.Cancel)) return Fail("forbidden");
        var rituals = state.Rituals ?? new();
        if (c.Action == RitualAction.Import)
        {
            if (c.Definitions is not { Length: > 0 and <= 200 } incoming || !incoming.All(Valid) || incoming.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count() != incoming.Length) return Fail("ritual_catalog_invalid");
            // Execução aberta guarda os próprios números: corrigir o catálogo não muda o que já foi combinado.
            return Result<CampaignState>.Success(Store(state, rituals with { Definitions = [.. (rituals.Definitions ?? []).Where(d => incoming.All(n => n.Id != d.Id)), .. incoming] }));
        }
        if (c.CharacterId is not { } id || Sheet(state, id) is not { } sheet) return Fail("sheet_not_initialized");
        if (c.Action is RitualAction.Teach or RitualAction.Forget or RitualAction.Propose)
        {
            if ((rituals.Definitions ?? []).FirstOrDefault(d => d.Id == c.RitualId) is not { } definition) return Fail("ritual_unknown");
            var known = rituals.Known ?? []; var entry = new RitualKnowledge(id, definition.Id);
            if (c.Action == RitualAction.Forget) return !known.Contains(entry) ? Fail("ritual_not_learned") : Result<CampaignState>.Success(Store(state, rituals with { Known = [.. known.Where(k => k != entry)] }));
            if (Incompatible(sheet)) return Fail("ritual_incompatible");
            if (c.Action == RitualAction.Teach) return known.Contains(entry) ? Fail("ritual_already_learned") : Result<CampaignState>.Success(Store(state, rituals with { Known = [.. known, entry] }));
            return !known.Contains(entry) ? Fail("ritual_not_learned") : Propose(state, rituals, commandId, c, id, sheet, definition);
        }
        if ((rituals.Castings ?? []).FirstOrDefault(r => r.Id == c.CastingId && r.CharacterId == id && Open(r)) is not { } casting) return Fail("ritual_casting_unavailable");
        CampaignState Put(CampaignState s, RitualCasting next)
        {
            var all = (rituals.Castings ?? []).Select(r => r.Id == next.Id ? next : r).ToArray(); var closed = all.Where(r => !Open(r)).TakeLast(Kept).ToHashSet();
            return Store(s, rituals with { Castings = [.. all.Where(r => Open(r) || closed.Contains(r))] });
        }
        switch (c.Action)
        {
            case RitualAction.Cancel: return Result<CampaignState>.Success(Put(state, casting with { Status = RitualStatus.Cancelled }));
            case RitualAction.Review:
                if (c.Amount is < 0 or > 1_000_000_000 || c.Amount is { } more && more != decimal.Truncate(more) || !Text(c.Flaw ?? "", 1000, false)) return Fail("invalid_ritual_command");
                if ((rituals.Definitions ?? []).FirstOrDefault(d => d.Id == casting.RitualId) is not { } current) return Fail("ritual_unknown");
                // Depois que a Energy começou a sair, o custo não muda mais; dizer que o erro foi corrigido ainda pode.
                if (casting.Paid > 0 && c.Amount is not null) return Fail("ritual_already_invested");
                return Result<CampaignState>.Success(Put(state, casting with
                {
                    Status = RitualStatus.Ready,
                    PreparationMinutes = Preparation(state, sheet, current),
                    Cost = casting.Paid > 0 ? casting.Cost : Cost(state, sheet, current, c.Amount ?? 0),
                    Flaw = string.IsNullOrWhiteSpace(c.Flaw) ? null : c.Flaw,
                    Swap = casting.Swap is null ? null : casting.Swap with { Approved = c.Approve }
                }));
            case RitualAction.Invest:
                if (casting.Status != RitualStatus.Ready) return Fail("ritual_not_reviewed");
                if (c.Amount is not (> 0 and { } invested) || invested != decimal.Truncate(invested) || casting.Paid + invested > casting.Cost) return Fail("ritual_investment_invalid");
                if (Flow(state, id, sheet, invested, casting.Paid, casting.ExecutionMinutes) is { } refusal) return Fail(refusal);
                return Result<CampaignState>.Success(Put(Store(state, id, sheet with { CurrentEnergy = sheet.CurrentEnergy - invested }), casting with { Paid = casting.Paid + invested }));
            default: return Finish(state, rituals, casting, c, Put);
        }
    }
    // A execução dura rodadas de 10 segundos, e a vazão vale em cada uma. Pagar em etapas não passa do que caberia nelas todas.
    private static string? Flow(CampaignState state, Guid id, SheetState sheet, decimal amount, decimal already, decimal minutes)
    {
        if (CyberneticsRules.Fight(state, id) is not null) return "ritual_in_combat";
        if (state.Timeline?.ActiveRestId is not null) return "rest_in_progress";
        if (sheet.Resources?.Health?.Life == LifeState.Dead) return "ritual_character_unavailable";
        var derived = EnergyRules.Derive(state, sheet); if (!derived.IsSuccess || sheet.CurrentEnergy is not { } balance) return "resources_not_initialized";
        return amount > balance ? "insufficient_energy" : already + amount > derived.Value!.Limit * Numbers.Floor(minutes * 6) ? "energy_limit_exceeded" : null;
    }
    private static Result<CampaignState> Propose(CampaignState state, RitualState rituals, Guid commandId, RitualChange c, Guid id, SheetState sheet, RitualDefinition d)
    {
        if (c.Factor is not { } factor || !Enum.IsDefined(factor)) return Fail("ritual_factor_required");
        if (sheet.Resources?.Health?.Life == LifeState.Dead) return Fail("ritual_character_unavailable");
        if ((rituals.Castings ?? []).Any(r => r.CharacterId == id && Open(r))) return Fail("ritual_already_open");
        if (c.Swap is { } swap)
        {
            if (!TalentEffects.Has(state, sheet, TalentEffectKind.RitualSubstitution)) return Fail("ritual_substitution_requires_talent");
            if (!d.Auxiliaries.Contains(swap.Component)) return Fail("ritual_component_essential");
            if (!Text(swap.Replacement, 200)) return Fail("invalid_ritual_command");
        }
        var donor = c.DonorId ?? id;
        if (d.TransferShare is null ? c.Amount is not null || c.DonorId is not null || c.ReceiverId is not null
            : c.Amount is not (> 0 and <= 1_000_000_000 and { } given) || given != decimal.Truncate(given) || Sheet(state, donor) is null || c.ReceiverId == donor || Sheet(state, c.ReceiverId) is null) return Fail("ritual_transfer_invalid");
        var casting = new RitualCasting(commandId.ToString("N"), d.Id, d.Name, id, state.Timeline?.Seconds ?? 0, factor, RitualStatus.Proposed, Preparation(state, sheet, d), d.ExecutionMinutes, Cost(state, sheet, d),
            Swap: c.Swap is null ? null : c.Swap with { Approved = false }, DonorId: d.TransferShare is null ? null : donor, ReceiverId: c.ReceiverId, Transfer: c.Amount);
        return Result<CampaignState>.Success(Store(state, rituals with { Castings = [.. rituals.Castings ?? [], casting] }));
    }
    // Erro invalida o ritual e nada mais: nenhum efeito colateral sai sozinho. A Energy já investida não volta.
    private static Result<CampaignState> Finish(CampaignState state, RitualState rituals, RitualCasting casting, RitualChange c, Func<CampaignState, RitualCasting, CampaignState> put)
    {
        if (string.IsNullOrWhiteSpace(c.Reason)) return Fail("reason_required");
        if (!c.Approve) return Result<CampaignState>.Success(put(state, casting with { Status = RitualStatus.Failed, Outcome = c.Reason }));
        if (casting.Status != RitualStatus.Ready) return Fail("ritual_not_reviewed");
        if (casting.Flaw is not null) return Fail("ritual_flawed");
        if (casting.Swap is { Approved: false }) return Fail("ritual_swap_refused");
        if (casting.Paid != casting.Cost) return Fail("ritual_energy_missing");
        if (casting is { Transfer: { } given, DonorId: { } donor, ReceiverId: { } receiver })
        {
            if ((rituals.Definitions ?? []).FirstOrDefault(d => d.Id == casting.RitualId) is not { TransferShare: not null } definition) return Fail("ritual_unknown");
            if (Sheet(state, donor) is not { } giver || Sheet(state, receiver) is not { CurrentEnergy: { } held } taker) return Fail("resources_not_initialized");
            if (Flow(state, donor, giver, given, donor == casting.CharacterId ? casting.Paid : 0, casting.ExecutionMinutes) is { } refusal) return Fail(refusal);
            var gain = Received(definition, given); var reserve = EnergyRules.Derive(state, taker);
            if (!reserve.IsSuccess) return Fail(reserve.Error!); if (held + gain > reserve.Value!.Reserve) return Fail("ritual_receiver_full");
            state = Store(Store(state, donor, giver with { CurrentEnergy = giver.CurrentEnergy - given }), receiver, taker with { CurrentEnergy = held + gain });
        }
        return Result<CampaignState>.Success(put(state, casting with { Status = RitualStatus.Succeeded, Outcome = c.Reason }));
    }

    // O mestre vê o grimório inteiro. Quem joga vê o que o próprio personagem sabe, e o erro do preparo só com o talento que o percebe.
    public static RitualState? Project(CampaignState state, bool gm, Func<Guid, bool> mine)
    {
        if (state.Rituals is not { } all) return null; if (gm) return all;
        var known = (all.Known ?? []).Where(k => mine(k.CharacterId)).ToArray();
        var castings = (all.Castings ?? []).Where(r => mine(r.CharacterId)).Select(r => r.Flaw is null || Sheet(state, r.CharacterId) is { } sheet && TalentEffects.Has(state, sheet, TalentEffectKind.RitualFlaws) ? r : r with { Flaw = null }).ToArray();
        return known.Length == 0 && castings.Length == 0 ? null : new((all.Definitions ?? []).Where(d => known.Any(k => k.RitualId == d.Id)).ToArray(), known, castings);
    }
}
