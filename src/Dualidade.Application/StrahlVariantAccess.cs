using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Conhecimento projetável, não concessão de acesso racial nem autorização de execução.
public static class StrahlVariantAccess
{
    public static DefinitionPin[] KnownPins(CampaignState state, CombatProfile profile)
    {
        var policies = state.Characters.FirstOrDefault(c => c.Id == profile.CharacterId)?.Sheet?.Resources?.Policies ?? [];
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        return (profile.StrahlVariants ?? []).Where(pin => definitions.Any(d => d.Id == pin.Id && d.Version == pin.Version
            && d.Verified && d.Visibility != AssetVisibility.MasterOnly && d.Access.Known && d.Access.Eligible
            && AssetCatalogRules.ValidManifestation(d) && d.Targeting.StrahlVariant is not null
            && (d.InheritsId is null || definitions.Any(parent => parent.Id == d.InheritsId && parent.Version == d.InheritsVersion && parent.Visibility >= d.Visibility))
            && d.EnergyPolicyIds!.All(id => policies.Any(p => p.Id == id && p.KnownToController)))).ToArray();
    }

    public static bool CanDeclare(CampaignState state, Guid viewer, CombatProfile profile, DefinitionPin pin) =>
        AccessPolicy.CanControl(state, viewer, profile.CharacterId) && KnownPins(state, profile).Contains(pin);

    public static StrahlDrainAllocation? DrainOptions(CampaignState state, CombatProfile profile)
    {
        if (!KnownPins(state, profile).Any(pin => (state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == pin.Id
            && d.Version == pin.Version && d.Targeting.StrahlVariant == StrahlVariantKind.Lebensraubstrahl))) return null;
        var options = EligibleParcels(state, profile.CharacterId).Select(p => new StrahlDrainOption(Alias(state, profile.CharacterId, p.Id), p.Remaining)).ToArray();
        return new(profile.CharacterId, options);
    }

    private static HealthParcel[] EligibleParcels(CampaignState state, Guid actor)
    {
        var sheet = state.Characters.FirstOrDefault(c => c.Id == actor)?.Sheet;
        if (sheet is null || sheet.Resources?.Health is not { RequiresArbitration: false, Frozen: false, Life: LifeState.Alive } health
            || sheet.CurrentHp is not { } hp || hp >= SheetRules.HpMaximum(sheet)) return [];
        return (health.Parcels ?? []).Where(p => p.Remaining > 0 && (p.Restrictions & (HealingRestriction.NoCure | HealingRestriction.MasterDecision)) == 0).ToArray();
    }

    private static string Alias(CampaignState state, Guid actor, string id) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{state.Id:N}:{actor:N}:drain:{id}")));

    // Só para comandos de jogador já autorizados; o original continua intacto para recibo/auditoria.
    public static Result<CombatChange> ResolveAllocation(CampaignState state, CombatChange change)
    {
        if (change.Action != CombatAction.DeclareStrahlVariant || change.Variant?.DrainParcels is not { } aliases)
            return Result<CombatChange>.Success(change);
        if (change.ActorId is not { } actor || aliases.Length == 0 || aliases.Distinct().Count() != aliases.Length)
            return Result<CombatChange>.Fail("healing_allocation_required");
        var eligible = EligibleParcels(state, actor).ToDictionary(p => Alias(state, actor, p.Id), p => p.Id);
        if (aliases.Any(a => a is null || !eligible.ContainsKey(a))) return Result<CombatChange>.Fail("healing_allocation_required");
        return Result<CombatChange>.Success(change with { Variant = change.Variant! with { DrainParcels = aliases.Select(a => eligible[a]).ToArray() } });
    }
}
