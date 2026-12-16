using Dualidade.Domain;

namespace Dualidade.Rules;

// Calcula o candidato de pagamento; a aplicação é responsável por autorização e commit.
public sealed record ManifestationPaymentPlan(EnergyUseOutcome Outcome, EnergyPolicy[] Policies);

public static class ManifestationPaymentRules
{
    public static Result<ManifestationPaymentPlan> Prepare(SheetState sheet, ManifestationDefinition definition, decimal time)
    {
        var ids = definition.EnergyPolicyIds ?? [];
        if (ids.Length == 0)
            return Result<ManifestationPaymentPlan>.Success(new(new(sheet, 0, 0, 0), []));
        var policies = ids.Select(id => (sheet.Resources?.Policies ?? []).FirstOrDefault(policy => policy.Id == id)).ToArray();
        if (policies.Any(p => p is null)) return Result<ManifestationPaymentPlan>.Fail("energy_policy_unavailable");
        var resolved = policies.Select(p => p!).ToArray();
        var payment = EnergyRules.Pay(sheet, resolved, true, time);
        return payment.IsSuccess
            ? Result<ManifestationPaymentPlan>.Success(new(payment.Value!, resolved))
            : Result<ManifestationPaymentPlan>.Fail(payment.Error!);
    }
}
