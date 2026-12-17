using Dualidade.Domain;

namespace Dualidade.Rules;

// ADR 0014: registro narrativo de até duas escolhas; não habilita capacidade ou aprendizado.
public static class AcceptanceCapacityRules
{
    public const decimal MaximumReferenceCost = 500m;

    public static bool ValidSelection(AcceptanceCapacity[] choices) => choices.Length <= 2
        && choices.All(c => c is not null && c.Name is not null && AssetCatalogRules.Text(c.Name, 100) && c.Name == c.Name.Trim()
            && AssetCatalogRules.Text(c.Source) && (c.VariableReference
                ? c.FixedReferenceCost is null : c.FixedReferenceCost is >= 0 and <= MaximumReferenceCost))
        && choices.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == choices.Length;

    public static Result<bool> Validate(SheetState sheet)
    {
        // null preserva uma seleção legada desconhecida; [] é a decisão explícita de não escolher.
        if (sheet.AcceptanceCapacities is not { } choices) return Result<bool>.Success(true);
        if (sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid, Stage: HybridStage.Acceptance or HybridStage.Assimilation } identity
            || choices.Length > 0 && identity.Nature is not (RacialEnergyNature.Demonic or RacialEnergyNature.Divine)
            || !ValidSelection(choices)) return Result<bool>.Fail("invalid_acceptance_capacities");
        return Result<bool>.Success(true);
    }

    // Diagnóstico do limite da exceção fora da forma. O chamador futuro deve resolver a identidade
    // da capacidade e o custo de referência efetivo antes do controle, além de aprendizado e demais gates.
    // A evidência narrativa NÃO autoriza a execução e não substitui catálogo ou políticas de pagamento.
    public static bool AllowsReference(SheetState sheet, string name, decimal referenceCost) =>
        Validate(sheet).IsSuccess && sheet.RacialIdentity?.Stage == HybridStage.Acceptance
        && referenceCost is >= 0 and <= MaximumReferenceCost
        && sheet.AcceptanceCapacities?.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)
            && (c.VariableReference || c.FixedReferenceCost == referenceCost)) == true;
}
