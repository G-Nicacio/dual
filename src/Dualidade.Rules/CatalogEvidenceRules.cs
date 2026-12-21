using Dualidade.Domain;

namespace Dualidade.Rules;

// Diagnóstico reservado. Os vínculos são referências revisadas pelo servidor, não comandos do cliente.
public sealed record CatalogRequirementBinding(CatalogDefinitionKey Talent, int RequirementIndex,
    CatalogDefinitionKey Capability, string Reference);
public enum TalentRequirementDiagnostic
{
    ClassEvaluated, ClassUnknown, CharacterSheetUnavailable, SemanticsPending,
    BindingMissing, BindingAmbiguous, BindingTargetUnavailable, LearningEvidencePending
}
public sealed record TalentRequirementAssessment(CatalogDefinitionKey Talent, int RequirementIndex,
    TalentRequirementState State, TalentRequirementDiagnostic Diagnostic, CatalogDefinitionKey? BoundCapability = null);
public sealed record CatalogRequirementReport(Guid CampaignId, long Revision, Guid CharacterId,
    TalentRequirementAssessment[] Requirements);

public static class CatalogEvidenceRules
{
    private static bool StaticGate(CatalogGate gate) => gate is CatalogGate.RecoveredSource or CatalogGate.AuthorRule
        or CatalogGate.PlaytestBaseline or CatalogGate.CompleteParameters or CatalogGate.TestedExecutor;

    // L00 não comprova acesso contextual nem autoriza automação.
    public static Result<CatalogGateAssessment[]> Inspect(CampaignState state, CatalogGateEvidence[] evidence)
    {
        if (evidence is null || evidence.Any(e => e is null || e.Key is null || !e.Key.HasRevisionIdentity
            || e.Key.CampaignId != state.Id || !StaticGate(e.Gate) || e.Context is not null
            || e.State is not (CatalogGateState.Confirmed or CatalogGateState.Blocked)
            || string.IsNullOrWhiteSpace(e.Reference)))
            return Result<CatalogGateAssessment[]>.Fail("invalid_catalog_evidence");
        var inventory = CatalogGateRules.Inspect(state);
        if (!inventory.IsSuccess) return inventory;
        var reports = inventory.Value!.Select(item => CatalogGateRules.Assess(item.Entry,
        [
            .. evidence,
            new(item.Entry.Key, CatalogGate.AutomaticUse, CatalogGateState.Blocked, "L00: authorization pending"),
            new(item.Entry.Key, CatalogGate.AutomaticGeneration, CatalogGateState.Blocked, "L00: authorization pending")
        ])).ToArray();
        return Result<CatalogGateAssessment[]>.Success(reports);
    }

    private static bool ValidBinding(CatalogRequirementBinding? b, Guid campaignId) => b is not null
        && b.Talent is not null && b.Capability is not null
        && b.Talent.HasRevisionIdentity && b.Capability.HasRevisionIdentity
        && b.Talent.CampaignId == campaignId && b.Capability.CampaignId == campaignId
        && b.Talent.Kind == CatalogDefinitionKind.Talent && b.Capability.Kind == CatalogDefinitionKind.Manifestation
        && b.RequirementIndex >= 0 && !string.IsNullOrWhiteSpace(b.Reference);

    // O resultado é vinculado ao snapshot; não é prova de aprendizado ou recibo de autorização.
    public static Result<CatalogRequirementReport> InspectRequirements(CampaignState state, Guid characterId,
        CatalogRequirementBinding[] bindings)
    {
        if (bindings is null || bindings.Any(b => !ValidBinding(b, state.Id)))
            return Result<CatalogRequirementReport>.Fail("invalid_catalog_binding");
        var characters = state.Characters.Where(c => c.Id == characterId).ToArray();
        if (characterId == Guid.Empty || characters.Length != 1)
            return Result<CatalogRequirementReport>.Fail("character_not_found");
        var inventory = CatalogGateRules.Inspect(state);
        if (!inventory.IsSuccess) return Result<CatalogRequirementReport>.Fail(inventory.Error!);
        var keys = inventory.Value!.Select(r => r.Entry.Key).ToHashSet();
        var talentKeys = keys.Where(k => k.Kind == CatalogDefinitionKind.Talent).ToDictionary(k => (k.Id, k.Version));
        var assessments = new List<TalentRequirementAssessment>();
        foreach (var talent in SheetCatalog.Revisions(state))
        {
            var key = talentKeys[(talent.Id, talent.Version)];
            var requirements = talent.TypedPrerequisites ?? [];
            if (bindings.Any(b => b.Talent == key && (b.RequirementIndex >= requirements.Length
                || requirements[b.RequirementIndex].Kind != TalentRequirementKind.LearnedCapability)))
                return Result<CatalogRequirementReport>.Fail("invalid_catalog_binding");
            for (var index = 0; index < requirements.Length; index++)
            {
                var requirement = requirements[index];
                var unknown = TalentRequirementState.Unknown;
                TalentRequirementAssessment report;
                if (characters[0].Sheet is not { } sheet)
                    report = new(key, index, unknown, TalentRequirementDiagnostic.CharacterSheetUnavailable);
                else if (requirement.Kind == TalentRequirementKind.CharacterClass)
                {
                    var result = TalentRequirementRules.Assess(requirement, sheet);
                    report = new(key, index, result, result == unknown
                        ? TalentRequirementDiagnostic.ClassUnknown : TalentRequirementDiagnostic.ClassEvaluated);
                }
                else if (requirement.Kind == TalentRequirementKind.UnspecifiedCapability)
                    report = new(key, index, unknown, TalentRequirementDiagnostic.SemanticsPending);
                else
                {
                    var matches = bindings.Where(b => b.Talent == key && b.RequirementIndex == index).ToArray();
                    report = matches.Length switch
                    {
                        0 => new(key, index, unknown, TalentRequirementDiagnostic.BindingMissing),
                        > 1 => new(key, index, unknown, TalentRequirementDiagnostic.BindingAmbiguous),
                        _ when !keys.Contains(matches[0].Capability) => new(key, index, unknown, TalentRequirementDiagnostic.BindingTargetUnavailable),
                        _ => new(key, index, unknown, TalentRequirementDiagnostic.LearningEvidencePending, matches[0].Capability)
                    };
                }
                assessments.Add(report);
            }
        }
        return Result<CatalogRequirementReport>.Success(new(state.Id, state.Revision, characterId, assessments.ToArray()));
    }
}
