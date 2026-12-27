using Dualidade.Domain;

namespace Dualidade.Rules;

// Resultado de diagnóstico interno; não concede acesso nem substitui os gates.
public enum TalentRequirementState { Unknown, Satisfied, Unsatisfied }

public static class TalentRequirementRules
{
    private static bool ValidText(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 1000;

    public static bool Valid(TalentRequirement? requirement)
    {
        if (requirement is null || !ValidText(requirement.SourceText) || !ValidText(requirement.Source)) return false;
        return requirement.Kind switch
        {
            TalentRequirementKind.CharacterClass => requirement.RequiredClass is { } required && Enum.IsDefined(required) && requirement.CapabilityName is null,
            TalentRequirementKind.LearnedCapability or TalentRequirementKind.UnspecifiedCapability =>
                requirement.RequiredClass is null && ValidText(requirement.CapabilityName),
            _ => false
        };
    }

    public static bool HasTypedPrerequisites(TalentDefinition definition) => definition.TypedPrerequisites is { Length: > 0 };

    // Classe é o único requisito fora da árvore que a ficha comprova sozinha, então só ele pode ser publicado.
    // Uma capacidade aprendida continua reservada até existir o vínculo com a revisão dela.
    public static bool Publishable(TalentDefinition definition) =>
        (definition.TypedPrerequisites ?? []).All(r => Valid(r) && r.Kind == TalentRequirementKind.CharacterClass);

    // Vale só para comprar. Perder o acesso depois não desfaz a compra.
    public static bool AllowsAcquisition(TalentDefinition definition, SheetState sheet) =>
        (definition.TypedPrerequisites ?? []).All(r => Assess(r, sheet) == TalentRequirementState.Satisfied);

    public static bool ValidDraft(TalentDefinition definition)
    {
        if (!HasTypedPrerequisites(definition)) return true;
        var requirements = definition.TypedPrerequisites!;
        var reserved = !definition.Public && !definition.Verified;
        var published = definition.Public && definition.Verified && Publishable(definition);
        return (reserved || published) && requirements.Length <= 20
            && requirements.All(Valid)
            && requirements.Select(r => (r.Kind, r.RequiredClass, r.CapabilityName)).Distinct().Count() == requirements.Length;
    }

    // O nome documental de uma capacidade nunca é ID nem prova de aprendizado/acesso.
    // Só a classe já existente pode ser diagnosticada; num rascunho, mesmo Satisfied não autoriza aquisição.
    public static TalentRequirementState Assess(TalentRequirement requirement, SheetState sheet)
    {
        if (!Valid(requirement) || requirement.Kind != TalentRequirementKind.CharacterClass)
            return TalentRequirementState.Unknown;
        var actual = SheetRules.Class(sheet);
        if (actual is null || !Enum.IsDefined(actual.Value)) return TalentRequirementState.Unknown;
        return actual == requirement.RequiredClass ? TalentRequirementState.Satisfied : TalentRequirementState.Unsatisfied;
    }
}
