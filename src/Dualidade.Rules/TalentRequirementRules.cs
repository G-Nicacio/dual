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

    // Apenas rascunhos reservados enquanto P01, o vínculo com as capacidades e a visibilidade não estiverem fechados.
    public static bool ValidDraft(TalentDefinition definition)
    {
        if (!HasTypedPrerequisites(definition)) return true;
        var requirements = definition.TypedPrerequisites!;
        return !definition.Public && !definition.Verified && requirements.Length <= 20
            && requirements.All(Valid)
            && requirements.Select(r => (r.Kind, r.RequiredClass, r.CapabilityName)).Distinct().Count() == requirements.Length;
    }

    // O nome documental de uma capacidade nunca é ID nem prova de aprendizado/acesso.
    // Só a classe já existente pode ser diagnosticada; mesmo Satisfied não autoriza aquisição.
    public static TalentRequirementState Assess(TalentRequirement requirement, SheetState sheet)
    {
        if (!Valid(requirement) || requirement.Kind != TalentRequirementKind.CharacterClass)
            return TalentRequirementState.Unknown;
        var actual = SheetRules.Class(sheet);
        if (actual is null || !Enum.IsDefined(actual.Value)) return TalentRequirementState.Unknown;
        return actual == requirement.RequiredClass ? TalentRequirementState.Satisfied : TalentRequirementState.Unsatisfied;
    }
}
