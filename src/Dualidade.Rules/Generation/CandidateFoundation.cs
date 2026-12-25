using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum CandidateCheck { Compatible, Incompatible, MissingEvidence, ImpossibleInContext, Inconclusive, Situational }

public sealed record CandidateIssue(CandidateCheck State, string Code, string Subject);

public sealed class CandidateFoundation
{
    private CandidateFoundation(CandidateMasteries masteries, CandidateTalentBuild talents, SheetSpent spent)
    {
        Masteries = masteries;
        Talents = talents;
        Spent = spent;
    }

    public CandidateMasteries Masteries { get; }
    public CandidateSkills Skills => Masteries.Skills;
    public CandidateAttributes Attributes => Talents.Attributes;
    public CandidateTalentBuild Talents { get; }
    public SheetSpent Spent { get; }

    internal string CandidateId => Attributes.CandidateId;

    public static Result<CandidateFoundation> Bind(CandidateMasteries masteries, CandidateTalentBuild talents)
    {
        ArgumentNullException.ThrowIfNull(masteries);
        ArgumentNullException.ThrowIfNull(talents);
        if (!ReferenceEquals(masteries, talents.SourceMasteries))
            return Result<CandidateFoundation>.Fail("candidate_component_mismatch");
        var sheet = Project(masteries, talents);
        var valid = SheetRules.Validate(sheet, masteries.Definitions.ToArray());
        if (!valid.IsSuccess)
            return Result<CandidateFoundation>.Fail(valid.Error!);
        var spent = SheetRules.Spent(sheet);
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet));
        return spent == new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents)
            ? Result<CandidateFoundation>.Success(new(masteries, talents, spent))
            : Result<CandidateFoundation>.Fail("candidate_budgets_not_satisfied");
    }

    internal SheetState Project() => Project(Masteries, Talents);

    private static SheetState Project(CandidateMasteries masteries, CandidateTalentBuild talents) =>
        masteries.Project() with
        {
            Attributes = talents.Attributes.Attributes.Select(item => item.Allocation).ToArray(),
            Talents = talents.Talents.Select(item => item.Acquisition).ToArray(),
            ConventionalAscensionActive = talents.Attributes.Identity.RealIdentity.Stage
                is HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance ? false : null
        };
}
