using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidato puro para a fronteira de Hartowanie + Trwanie. O adaptador de combate
// deve verificar acesso, pins, vencimento e contexto antes de fornecer as políticas.
// Não abre uma janela, não termina instâncias e não grava a ficha por conta própria.
public sealed record DivineMaintenanceOutcome(SheetState Sheet, bool KeepHartowanie, bool KeepTrwanie, decimal HartowaniePaid, decimal TrwaniePaid);

public static class DivineMaintenanceRules
{
    private sealed record Candidates(DivineMaintenanceOffer Offer, EnergyUseOutcome? Hartowanie, EnergyUseOutcome? Trwanie, EnergyUseOutcome? Both);

    private static bool Valid(EnergyPolicy p) => p is
    {
        Category: EnergyCategory.Conventional, Origin: EnergyOrigin.Own, Maintenance: true,
        IgnoreLimit: false, VitalPayment: false, EcoEligible: false, ReferenceCost: > 0
    } && EnergyRules.ValidatePolicy(p).IsSuccess;

    private static bool Unaffordable(string? error) => error is "insufficient_energy" or "energy_limit_exceeded";

    private static Result<Candidates> Evaluate(CampaignState? campaign, SheetState sheet, EnergyPolicy hartowanie, EnergyPolicy trwanie, decimal time)
    {
        if (!Valid(hartowanie) || !Valid(trwanie) || hartowanie.Id == trwanie.Id
            || EnergyRules.Manifestation(hartowanie) == EnergyRules.Manifestation(trwanie))
            return Result<Candidates>.Fail("invalid_divine_maintenance_pair");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<Candidates>.Fail(valid.Error!);
        if (sheet.Resources?.Health is not { Life: LifeState.Alive, Frozen: true })
            return Result<Candidates>.Fail("divine_maintenance_boundary_unavailable");

        // Os candidatos individuais usam a MESMA ficha original. Não debitar um
        // para descobrir se sobra saldo para o outro, nem confundir erro técnico com falta de Energy.
        var h = EnergyRules.Pay(campaign, sheet, [hartowanie], false, time);
        var t = EnergyRules.Pay(campaign, sheet, [trwanie], false, time);
        if (!h.IsSuccess && !Unaffordable(h.Error)) return Result<Candidates>.Fail(h.Error!);
        if (!t.IsSuccess && !Unaffordable(t.Error)) return Result<Candidates>.Fail(t.Error!);
        var hc = EnergyRules.KnownCost(campaign, sheet, hartowanie);
        var tc = EnergyRules.KnownCost(campaign, sheet, trwanie);
        if (hc is null || tc is null) return Result<Candidates>.Fail("divine_maintenance_cost_unavailable");

        // A regra geral da Energy soma a demanda simultânea contra o Limite.
        // A manutenção não cria sobrecarga; políticas contextuais já foram resolvidas pelo chamador.
        var both = EnergyRules.Pay(campaign, sheet, [hartowanie, trwanie], true, time);
        if (!both.IsSuccess && !Unaffordable(both.Error)) return Result<Candidates>.Fail(both.Error!);
        return Result<Candidates>.Success(new(new(hc.Value, tc.Value, h.IsSuccess, t.IsSuccess, both.IsSuccess), h.Value, t.Value, both.Value));
    }

    public static Result<DivineMaintenanceOffer> Preview(SheetState sheet, EnergyPolicy hartowanie, EnergyPolicy trwanie, decimal time) =>
        Preview(null, sheet, hartowanie, trwanie, time);

    public static Result<DivineMaintenanceOffer> Preview(CampaignState? campaign, SheetState sheet, EnergyPolicy hartowanie, EnergyPolicy trwanie, decimal time)
    {
        var evaluated = Evaluate(campaign, sheet, hartowanie, trwanie, time);
        return evaluated.IsSuccess ? Result<DivineMaintenanceOffer>.Success(evaluated.Value!.Offer) : Result<DivineMaintenanceOffer>.Fail(evaluated.Error!);
    }

    public static Result<DivineMaintenanceOutcome> Prepare(SheetState sheet, EnergyPolicy hartowanie, EnergyPolicy trwanie, decimal time, DivineMaintenancePriority? priority = null) =>
        Prepare(null, sheet, hartowanie, trwanie, time, priority);

    public static Result<DivineMaintenanceOutcome> Prepare(CampaignState? campaign, SheetState sheet, EnergyPolicy hartowanie, EnergyPolicy trwanie, decimal time, DivineMaintenancePriority? priority = null)
    {
        var evaluated = Evaluate(campaign, sheet, hartowanie, trwanie, time);
        if (!evaluated.IsSuccess) return Result<DivineMaintenanceOutcome>.Fail(evaluated.Error!);
        var c = evaluated.Value!;
        if (c.Both is { } both)
            return priority is null
                ? Result<DivineMaintenanceOutcome>.Success(new(both.Sheet, true, true, c.Offer.HartowanieCost, c.Offer.TrwanieCost))
                : Result<DivineMaintenanceOutcome>.Fail("divine_maintenance_choice_unavailable");
        if (!c.Offer.RequiresChoice)
            return priority is null
                ? Result<DivineMaintenanceOutcome>.Success(new(sheet, false, false, 0, 0))
                : Result<DivineMaintenanceOutcome>.Fail("divine_maintenance_choice_unavailable");
        if (priority is null) return Result<DivineMaintenanceOutcome>.Fail("divine_maintenance_choice_required");
        return priority switch
        {
            DivineMaintenancePriority.Hartowanie when c.Hartowanie is { } h => Result<DivineMaintenanceOutcome>.Success(new(h.Sheet, true, false, h.OwnCost, 0)),
            DivineMaintenancePriority.Trwanie when c.Trwanie is { } t => Result<DivineMaintenanceOutcome>.Success(new(t.Sheet, false, true, 0, t.OwnCost)),
            _ => Result<DivineMaintenanceOutcome>.Fail("divine_maintenance_choice_unavailable")
        };
    }
}
