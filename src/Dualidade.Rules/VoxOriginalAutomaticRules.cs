using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Gatilho fechado: início do turno normal do próprio autor. Não interpreta texto,
// não abre uma ação e não executa novamente por consulta, reconexão ou turno extra.
public static class VoxOriginalAutomaticRules
{
    public const string NormalTurnStart = "own-normal-turn-start";

    public static bool Supported(ManifestationDefinition d) => d.Category == ManifestationCategory.VoxZero
        && d.VoxOriginalCreatorId is not null && d.VoxGrade is null && d.Verified && d.ManualOnly
        && d.Visibility == AssetVisibility.MasterOnly && d.Access.Eligible && !d.Access.RequiresRelease
        && d.Access.Requirements.Length == 0 && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.InheritsId is null && d.Activation.Kind == ActivationKind.Automatic && d.Activation.ActionCost == "none"
        && d.Activation.Trigger == NormalTurnStart && string.IsNullOrWhiteSpace(d.Activation.Recitation)
        && d.Targeting.Targets == "self" && d.Targeting.Resolution == ResolutionKind.Manual
        && d.Duration.Unit == "event" && d.Duration.Seconds is null && d.Duration.SurvivesAccessLoss
        && (d.EnergyPolicyIds ?? []).Length <= 1 && (d.MaintenancePolicyIds ?? []).Length == 0
        && d.MaximumUses is null && d.CooldownSeconds is null && d.Effects.Length == 1
        && d.Effects[0] is
        {
            Operation: EffectOperation.Property, OnResult: "always", PropertyAction: PropertyAction.Write,
            PropertyValue: not null, PropertyDurationSeconds: > 0, ReferenceId: not null, TargetProperty: null
        };

    internal static void BeginNormalTurn(CombatSession s, Guid actor)
    {
        if (s.CommandId == Guid.Empty || s.State.Assets is not { } assets || s.Encounter.ScopeId is not { } scopeId
            || s.Encounter.Turn is not { Extra: false } turn || turn.CharacterId != actor
            || s.State.Table?.Paused == true) return;
        var sheet = s.Sheet(actor);
        if (!VoxRules.ValidKnowledge(sheet.VoxKnowledge) || sheet.VoxKnowledge?.Original is not { } original
            || original.CreatorId != actor) return;
        var definition = (assets.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == original.Definition.Id && d.Version == original.Definition.Version);
        var scope = (assets.Scopes ?? []).SingleOrDefault(x => x.Id == scopeId && x.End is null);
        if (definition is null || !Supported(definition) || definition.VoxOriginalCreatorId != actor
            || definition.Access.MasteryId != original.MasteryId || scope is null || !scope.Pins.Contains(original.Definition)) return;
        if (!CombatValidation.Living(sheet) || sheet.Resources?.Health?.Frozen != false
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible
            || CapabilitySealRules.Blocked(s.State, actor, definition.Id)
            || VoxRecitationRules.Pending(s.State, actor) is not null) return;
        var id = $"auto:{s.Encounter.Id}:{s.Encounter.Round}:{actor:N}";
        if ((assets.Instances ?? []).Any(i => i.Id == id) || (assets.History ?? []).Any(h => h.EntityId == id)) return;
        var effect = definition.Effects[0];
        void Skip(string reason) => s.State = s.State with
        {
            Assets = assets with
            {
                History = [.. assets.History ?? [], new(s.CommandId, "SkipOriginalAutomatic", id, s.Time, reason)]
            }
        };
        if (!VoxOriginalPassiveRules.ReferenceAvailable(assets, actor, effect))
        {
            Skip("Referência própria indisponível ou já modificada.");
            return;
        }
        var duration = effect.PropertyDurationSeconds!.Value;
        if (duration > decimal.MaxValue - s.Time || s.Time + duration <= s.Time)
        {
            Skip("Duração inválida na fronteira atual.");
            return;
        }
        var payment = (definition.EnergyPolicyIds ?? []).Length == 0
            ? ManifestationPaymentRules.Prepare(sheet, definition, s.Time)
            : VoxOriginalExecutionRules.OwnPayment(sheet, definition, s.Time);
        if (!payment.IsSuccess)
        {
            Skip(payment.Error!);
            return;
        }
        // Mudança de propriedade independente produz candidato sem mutar a ficha.
        // Só confirmar pagamento e efeito juntos depois de ambos serem válidos.
        var changed = PropertyRules.Change(s.State, effect.ReferenceId!, PropertyAction.Write, effect.PropertyValue, s.Time + duration);
        if (!changed.IsSuccess)
        {
            Skip(changed.Error!);
            return;
        }
        var paid = payment.Value!;
        var instance = new ManifestationInstance(id, definition.Id, definition.Version, actor, null, [actor], "self", "",
            paid.Outcome.OwnCost, paid.Outcome.AmbientCost, paid.Outcome.VitalCost, s.Time, s.Time, InstanceStatus.Ended,
            [], [effect], definition.Source, "Gatilho de início de turno normal; consequência já aplicada.", AppliedEffectOrders: [effect.Order],
            ActivationTrace: new(s.State.Id, s.State.Revision, s.CommandId, scopeId, AssetEngine.Version, definition.Origin, null,
                Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition))), paid.Policies),
            VoxOriginalMasteryRank: CombatMath.Mastery(sheet, definition.Access.MasteryId));
        var updated = changed.Value!;
        var nextAssets = updated.Assets!;
        s.State = updated with
        {
            Assets = nextAssets with
            {
                Instances = [.. nextAssets.Instances ?? [], instance],
                History = [.. nextAssets.History ?? [], new(s.CommandId, "TriggerOriginalAutomatic", id, s.Time, "Propriedade temporária aplicada no início do turno normal.")]
            }
        };
        if (paid.Policies.Length > 0) s.SetSheet(actor, paid.Outcome.Sheet);
    }
}
