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

    // A ficha comprova sozinha a classe e a capacidade racial que o sistema conhece pelo nome. Outro texto continua reservado.
    public static bool Publishable(TalentDefinition definition) => (definition.TypedPrerequisites ?? []).All(r => Valid(r)
        && (r.Kind == TalentRequirementKind.CharacterClass || r.Kind == TalentRequirementKind.LearnedCapability && RacialKnowledgeRules.ByName(r.CapabilityName) is not null));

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

    // Capacidade racial é provada pela natureza e pelo que a ficha registra como aprendido, nunca pela forma em que a pessoa está agora.
    public static TalentRequirementState Assess(TalentRequirement requirement, SheetState sheet)
    {
        if (!Valid(requirement)) return TalentRequirementState.Unknown;
        if (requirement.Kind == TalentRequirementKind.LearnedCapability && RacialKnowledgeRules.ByName(requirement.CapabilityName) is { } ability)
            return RacialKnowledgeRules.Knows(sheet, ability) ? TalentRequirementState.Satisfied : TalentRequirementState.Unsatisfied;
        if (requirement.Kind != TalentRequirementKind.CharacterClass) return TalentRequirementState.Unknown;
        var actual = SheetRules.Class(sheet);
        if (actual is null || !Enum.IsDefined(actual.Value)) return TalentRequirementState.Unknown;
        return actual == requirement.RequiredClass ? TalentRequirementState.Satisfied : TalentRequirementState.Unsatisfied;
    }
}
