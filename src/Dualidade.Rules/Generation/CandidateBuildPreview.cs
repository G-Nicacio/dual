using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum PreviewDiagnosticKind
{
    MandatoryInvalidity, UnmetRequirement, MissingEvidence, PartialEvaluation, Situational, DeliberateExclusion, OptionalPreference
}

public sealed record PreviewDiagnostic(PreviewDiagnosticKind Kind, bool Blocking, CandidateIssue Issue);

public sealed record CandidateBuildPreview(CandidateFoundation Foundation, CandidateEquipmentResult Equipment,
    CandidateCapabilityResult Capabilities, CandidateResourcePreview Resources, IReadOnlyList<CandidateIssue> Pending)
{
    public IReadOnlyList<PreviewDiagnostic> Diagnostics { get; init; } = [];
    internal CandidateBuildPreview? AssemblyOwner { get; set; }
    public bool HasBlockingDiagnostics => Diagnostics.Any(item => item.Blocking);
}

public static class CandidateBuildPreviewRules
{
    public static Result<CandidateBuildPreview> Assemble(CandidateFoundation foundation, CandidateEquipmentResult equipment,
        CandidateResourceRecipe resourceRecipe, CandidateCapabilityRecipe capabilityRecipe, VerifiedCapabilityContext capabilityAuthority,
        GenerationSeed seed, string recipeId, ulong slot, VerifiedInitialResources? resourceAuthority = null)
    {
        ArgumentNullException.ThrowIfNull(foundation);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(capabilityAuthority);
        if (!ReferenceEquals(equipment.Source, foundation))
            return Result<CandidateBuildPreview>.Fail("candidate_component_mismatch");

        var resources = CandidateResourceInitialization.Initialize(foundation, resourceRecipe, seed, recipeId, slot, resourceAuthority, capabilityAuthority.Campaign);
        if (!resources.IsSuccess)
            return Result<CandidateBuildPreview>.Fail(resources.Error!);
        var states = resources.Value!;
        var capabilities = CandidateCapabilityGeneration.Build(foundation, equipment, states, capabilityRecipe,
            capabilityAuthority, seed, recipeId, slot);
        if (!capabilities.IsSuccess)
            return Result<CandidateBuildPreview>.Fail(capabilities.Error!);

        var diagnostics = new List<PreviewDiagnostic>();
        void Add(PreviewDiagnosticKind kind, bool blocking, CandidateCheck state, string code, string subject) =>
            diagnostics.Add(new(kind, blocking, new(state, code, subject)));

        if (equipment.Selected is null)
            Add(equipment.Domain.Status == FiniteSearchStatus.InvalidConfiguration ? PreviewDiagnosticKind.MandatoryInvalidity
                : equipment.Status == CandidateCheck.MissingEvidence ? PreviewDiagnosticKind.MissingEvidence
                : PreviewDiagnosticKind.UnmetRequirement, true, equipment.Status,
                equipment.Domain.Diagnostic ?? "candidate_loadout_unavailable", "equipment");

        var acquired = capabilities.Value!;
        foreach (var assessment in acquired.Capabilities.Where(item => item.Status != CandidateCheck.Compatible))
        {
            var blocking = !assessment.DeliberatelyExcluded && !assessment.Selected && assessment.Required;
            var kind = assessment.DeliberatelyExcluded ? PreviewDiagnosticKind.DeliberateExclusion
                : assessment.Status == CandidateCheck.MissingEvidence ? PreviewDiagnosticKind.MissingEvidence
                : assessment.Status == CandidateCheck.Situational ? PreviewDiagnosticKind.Situational
                : blocking ? PreviewDiagnosticKind.UnmetRequirement
                : !assessment.Selected ? PreviewDiagnosticKind.OptionalPreference : PreviewDiagnosticKind.PartialEvaluation;
            Add(kind, blocking, assessment.Status, assessment.Diagnostic ?? "candidate_capability_unresolved", assessment.Pin.Id);
        }
        foreach (var narrative in acquired.Narrative.Where(item => !item.Facts.ImplementedExecutor))
            Add(PreviewDiagnosticKind.PartialEvaluation, false, CandidateCheck.MissingEvidence,
                "candidate_narrative_executor_unavailable", narrative.Kind.ToString());
        if (states.Energy is null)
            Add(PreviewDiagnosticKind.MissingEvidence, false, CandidateCheck.MissingEvidence,
                "candidate_energy_stock_not_recorded", "resources");

        var pending = Array.AsReadOnly(diagnostics.Where(item => item.Kind != PreviewDiagnosticKind.DeliberateExclusion)
            .Select(item => item.Issue).ToArray());
        var preview = new CandidateBuildPreview(foundation, equipment, acquired, states, pending)
        {
            Diagnostics = diagnostics.AsReadOnly()
        };
        preview.AssemblyOwner = preview;
        return Result<CandidateBuildPreview>.Success(preview);
    }
}
