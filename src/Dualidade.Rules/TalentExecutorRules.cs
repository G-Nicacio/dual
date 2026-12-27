using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Autorização operacional explícita do GM, não prova de cânone/baseline nem gate de geração.
public static class TalentExecutorRules
{
    public static string Fingerprint(TalentDefinition definition) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
    public static bool NeedsAuthorization(TalentDefinition definition) => definition.Id is "CJ05" or "CJ-POLIFONICO"
        || ReviewedMasteryLearning.ReservedRevision(definition)
        || (definition.Effects ?? []).Any(e => e is not null && e.Kind != TalentEffectKind.Manual);
    public static bool Authorized(CampaignState state, TalentDefinition definition) => !ReviewedMasteryLearning.ReservedRevision(definition)
        && (!NeedsAuthorization(definition)
            || state.TalentExecutorAuthorizations is null && !ReviewedStarterTalents.RequiresExactDefinition(definition) // legado não concede executor revisado novo.
            || state.TalentExecutorAuthorizations?.Any(a => a.Definition == new DefinitionPin(definition.Id, definition.Version)
                && a.Fingerprint == Fingerprint(definition)) == true);
    public static TalentExecutorAuthorization[] PreserveLegacy(CampaignState state) => state.TalentExecutorAuthorizations
        ?? SheetCatalog.Revisions(state).Where(t => t.Verified && NeedsAuthorization(t) && !ReviewedStarterTalents.RequiresExactDefinition(t))
            .Select(t => new TalentExecutorAuthorization(new(t.Id, t.Version), Fingerprint(t), null, "Preservação do snapshot legado anterior ao gate operacional")).ToArray();
    public static TalentDefinition[] ExecutableRevisions(CampaignState state) => SheetCatalog.Revisions(state).Where(t => Authorized(state, t)).ToArray();
    public static string Status(CampaignState state, TalentDefinition definition) => !NeedsAuthorization(definition) ? "manual_description_only"
        : Authorized(state, definition) ? "gm_executor_authorized" : "executor_authorization_required";

    public static Result<CampaignState> SetAuthorization(CampaignState state, DefinitionPin pin, Guid actor, string reason, bool authorize)
    {
        var definition = SheetCatalog.Revisions(state).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (actor == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Length > 1000 || definition is null || !definition.Verified
            || !NeedsAuthorization(definition) || !SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess)
            return Result<CampaignState>.Fail("talent_executor_unavailable");
        var remaining = PreserveLegacy(state).Where(a => a.Definition != pin).ToArray();
        return Result<CampaignState>.Success(state with
        {
            TalentExecutorAuthorizations = authorize
            ? [.. remaining, new(pin, Fingerprint(definition), actor, reason)] : remaining
        });
    }
    public static CampaignState AuthorizeAll(CampaignState state, Guid actor, string reason)
    {
        foreach (var definition in SheetCatalog.Revisions(state).Where(d => d.Verified && NeedsAuthorization(d) && !Authorized(state, d)).ToArray())
            if (SetAuthorization(state, new(definition.Id, definition.Version), actor, reason, true) is { IsSuccess: true } done) state = done.Value!;
        return state;
    }
}
