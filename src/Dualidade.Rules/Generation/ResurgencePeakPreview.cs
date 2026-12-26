using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Trusted server-side snapshot pins; a reference to the existing kit is not authorization to execute it.
public sealed record ResurgencePeakScope(Guid CampaignId, long CampaignRevision, Guid CharacterId, string KitRevision);

public sealed record ResurgencePeakAttribute(AttributeAllocation Allocation, AttributeDerived Derived, decimal Weight);

// Deliberately not a SheetState. Never publish the original private snapshot to a player.
public sealed record ResurgencePeakPreview(ResurgencePeakScope Scope, string Version, string OriginalSheetJson,
    string OriginalFingerprint, CharacterClass Class, int OriginalLevel, int PeakLevel, decimal Potential,
    decimal EffectivePotential, int AttributeBudget, IReadOnlyList<ResurgencePeakAttribute> Attributes,
    SheetSpent PreservedSpent, decimal HpMaximum, decimal EnergyStock, decimal ProtectedEnergy,
    decimal EnergyMaximum, decimal ExperimentalIntegrity, string AllocationMethod, IReadOnlyList<string> Pending)
{
    public bool ActivationAvailable => false;
    public PowerIndexContext IndexContext => PowerIndexContext.Resurgence;
}

public static class ResurgencePeakGeneration
{
    public const string Version = "g09-12a1-peak-preview-1";

    // Weights must come from a pinned kit assessment or explicit author selection. No fallback to the
    // ordinary identity generator. The optional explicit proposal is validated, not trusted as optimal.
    public static Result<ResurgencePeakPreview> Build(SheetState original, ResurgencePeakScope scope,
        bool? alreadyUsedInCampaign, IReadOnlyDictionary<AttributeKind, decimal> weights,
        IReadOnlyDictionary<AttributeKind, int>? proposedInvestments = null, MasteryDefinition[]? definitions = null)
    {
        if (scope.CampaignId == Guid.Empty || scope.CampaignRevision < 0 || scope.CharacterId == Guid.Empty
            || string.IsNullOrWhiteSpace(scope.KitRevision))
            return Fail("invalid_resurgence_peak_scope");
        if (original.Resurgence is not null || alreadyUsedInCampaign == true)
            return Fail("resurgence_already_used_in_campaign");
        if (alreadyUsedInCampaign is null)
            return Fail("resurgence_usage_not_confirmed");
        if (original.RacialIdentity is not
            {
                Origin: RacialOrigin.Hybrid,
                Nature: RacialEnergyNature.Demonic or RacialEnergyNature.Divine,
                Stage: HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance
            })
            return Fail("resurgence_peak_identity_not_eligible");
        if (original.Resources is not { Health: { Frozen: false, Life: LifeState.Alive or LifeState.Dying or LifeState.Dead } health } resources)
            return Fail("resurgence_peak_health_not_confirmed");
        // The first adapter handles settled snapshots only. Do not silently discard an active effect
        // or guess how to transfer a Trwanie maximum, passive allocation, or conventional ascension.
        if (health.RequiresArbitration || health.Trwanie is not null || (health.MaximumNeutralizations ?? []).Any(n => !n.Released)
            || original.Modifiers.Any(m => m.Active && m.Layer == ModifierLayer.Temporary)
            || original.PropertyOverlays is { Length: > 0 } || (resources.Passive ?? []).Any(p => p.Amount != 0)
            || original.ConventionalAscensionActive == true || original.AscensionRound is { Debited: false }
            || resources.Imposition?.ActiveInstanceId is not null || resources.Arsenal is not null
            || resources.RacialEffects is not null)
            return Fail("resurgence_peak_effect_resolution_required");

        var valid = SheetRules.Validate(original, definitions);
        if (!valid.IsSuccess)
            return Fail(valid.Error!);
        var level = RacialResurgencePeakPolicy.PeakLevel(original);
        var usable = RacialResurgencePeakPolicy.UsableStock(original);
        if (!level.IsSuccess)
            return Fail(level.Error!);
        if (!usable.IsSuccess)
            return Fail(usable.Error!);
        var kinds = Enum.GetValues<AttributeKind>();
        if (weights.Count != kinds.Length || kinds.Any(k => !weights.ContainsKey(k) || weights[k] < 0)
            || kinds.All(k => weights[k] == 0))
            return Fail("invalid_resurgence_peak_weights");
        if (original.Level > level.Value)
            return Fail("resurgence_peak_level_inconsistent");

        try
        {
            var potential = SheetRules.Potential(original);
            var budget = SheetRules.Budget(level.Value, potential).Attributes;
            var ordered = original.Attributes.OrderBy(a => a.Kind).ToArray();
            var naturalCost = ordered.Sum(a => (long)a.NaturalBudgetCost);
            if (naturalCost > budget)
                return Fail("resurgence_peak_natural_cost_exceeds_budget");
            var available = budget - (int)naturalCost;
            int[] investments;
            if (proposedInvestments is not null)
            {
                if (proposedInvestments.Count != kinds.Length || kinds.Any(k => !proposedInvestments.ContainsKey(k) || proposedInvestments[k] < 0)
                    || kinds.Sum(k => (long)proposedInvestments[k]) != available)
                    return Fail("invalid_resurgence_peak_investments");
                investments = kinds.Select(k => proposedInvestments[k]).ToArray();
            }
            else
            {
                var allocated = CandidatePointAllocation.Allocate(available, kinds.Select(k => new AllocationPreference(0, available, weights[k])).ToArray());
                if (!allocated.IsSuccess)
                    return Fail(allocated.Error!);
                investments = allocated.Value!;
            }

            var attributes = ordered.Select((a, i) => a with { InvestedPoints = investments[i] }).ToArray();
            // Local calculation projection only. It must never enter the conventional validator/persistence
            // as a new level, unlock acquisitions, or be used for payment through EnergyRules.Pay.
            var projection = original with { Level = level.Value, Attributes = attributes };
            var derived = SheetRules.Derive(projection);
            if (!derived.IsSuccess)
                return Fail(derived.Error!);
            if (SheetRules.Spent(projection).Attributes != budget || derived.Value!.Any(a => !a.Available))
                return Fail("resurgence_peak_attribute_budget_invalid");
            var hp = SheetRules.HpMaximum(projection);
            var snapshot = JsonSerializer.Serialize(original);
            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));
            var stock = original.Secrets.EnergyStock!.Value;
            var result = new ResurgencePeakPreview(scope, Version, snapshot, fingerprint,
                SheetRules.Class(original)!.Value, original.Level, level.Value, original.Secrets.Potential, potential,
                budget, Array.AsReadOnly(attributes.Select((a, i) => new ResurgencePeakAttribute(a, derived.Value![i], weights[a.Kind])).ToArray()),
                SheetRules.Spent(original), hp, stock, stock - usable.Value, usable.Value, ResurgenceIntegrityRules.Maximum(original.Level),
                proposedInvestments is null ? "weighted-proportional" : "explicit-investments",
                Array.AsReadOnly(new[] { "resurgence_kit_evaluator_pending", "resurgence_arsenal_and_limit_pending",
                    "resurgence_power_index_pending", "resurgence_peak_and_bot_required" }));
            return Result<ResurgencePeakPreview>.Success(result);
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
        catch (InvalidOperationException error)
        {
            return Fail(error.Message);
        }
        catch (ArgumentException error)
        {
            return Fail(error.Message);
        }
    }

    private static Result<ResurgencePeakPreview> Fail(string error) => Result<ResurgencePeakPreview>.Fail(error);
}
