using Dualidade.Domain;

namespace Dualidade.Rules;

// Calcula o candidato de pagamento; a aplicação é responsável por autorização e commit.
public sealed record ManifestationPaymentPlan(EnergyUseOutcome Outcome, EnergyPolicy[] Policies);

public static class ManifestationPaymentRules
{
    public static Result<ManifestationPaymentPlan> Prepare(SheetState sheet, ManifestationDefinition definition, decimal time) =>
        Prepare(null, sheet, definition, time);

    public static Result<ManifestationPaymentPlan> Prepare(CampaignState? state, SheetState sheet, ManifestationDefinition definition, decimal time)
    {
        if (definition.Targeting.StrahlSalvo is not null || definition.Targeting.StrahlVariant is not null) return Result<ManifestationPaymentPlan>.Fail("strahl_joint_executor_required");
        if (definition.Targeting.Trwanie) return Result<ManifestationPaymentPlan>.Fail("trwanie_executor_required");
        if (definition.Targeting.Hartowanie) return Result<ManifestationPaymentPlan>.Fail("hartowanie_executor_required");
        var ids = definition.EnergyPolicyIds ?? [];
        if (ids.Length == 0)
            return Result<ManifestationPaymentPlan>.Success(new(new(sheet, 0, 0, 0), []));
        var policies = ids.Select(id => (sheet.Resources?.Policies ?? []).FirstOrDefault(policy => policy.Id == id)).ToArray();
        if (policies.Any(p => p is null)) return Result<ManifestationPaymentPlan>.Fail("energy_policy_unavailable");
        var resolved = policies.Select(p => p!).ToArray();
        // Uma ativação manual não valida o acesso racial nem resolve disparo antes do sacrifício.
        // Políticas Strahl pertencem ao executor conjunto de combate, não ao atalho genérico.
        if (resolved.Any(p => p.Category == EnergyCategory.Strahl))
            return Result<ManifestationPaymentPlan>.Fail("strahl_joint_executor_required");
        var payment = EnergyRules.Pay(state, sheet, resolved, true, time);
        return payment.IsSuccess
            ? Result<ManifestationPaymentPlan>.Success(new(payment.Value!, resolved))
            : Result<ManifestationPaymentPlan>.Fail(payment.Error!);
    }
}
