using Dualidade.Domain;

namespace Dualidade.Rules;

// Despacho de consequências já existentes, selecionadas pelo mestre. Não resolve acerto, defesa ou poderes.
public static class ManifestationEffects
{
    public static bool ValidOutcome(string? value) => value is "always" or "manual" or "success" or "failure" or "critical";
    public static bool Matches(StructuredEffect effect, string outcome) => effect.OnResult is "always" or "manual" || effect.OnResult == outcome || outcome == "critical" && effect.OnResult == "success";
    // Recorte de impacto fixo convencional, já resolvido por um adaptador confiável.
    // A origem é derivada da instância; não vem do contrato HTTP de Assets.
    internal static Result<CampaignState> ApplyResolvedDamage(CampaignState state, ManifestationInstance instance,
        StructuredEffect effect, AssetChange change, DamageResolution damage, DamageSourceNature nature)
    {
        if (effect.Operation != EffectOperation.Damage || effect.Amount != damage.Gross
            || effect.DamageKind is not (null or HealthParcelKind.Conventional)
            || damage.Components is not { Length: > 0 and <= 32 }
            || damage.Components.Any(c => c is null || c.Type is DamageType.Solar or DamageType.Cursed
                || (c.Restrictions & effect.Restrictions) != effect.Restrictions)
            || !Enum.IsDefined(nature))
            return Result<CampaignState>.Fail("manifestation_commit_requires_arbitration");
        if (change.CharacterId is not { } target || !instance.Targets.Contains(target))
            return Result<CampaignState>.Fail("invalid_manifestation_target");
        var matches = state.Characters.Where(c => c.Id == target).ToArray();
        if (matches.Length != 1 || matches[0].Sheet is not { } sheet || sheet.Resources?.Health is null)
            return Result<CampaignState>.Fail("resources_not_initialized");
        var source = new DamageComponentSource(instance.CasterId, instance.Id, instance.DefinitionId, instance.DefinitionVersion, nature);
        var sources = damage.Components.Select(_ => (DamageComponentSource?)source).ToArray();
        var result = CombatImpactRules.ApplyResolved(sheet, damage, instance.Id + ":effect:" + effect.Order,
            state.Timeline?.Seconds ?? 0, sources: sources, campaign: state, receiver: target);
        if (!result.IsSuccess) return Result<CampaignState>.Fail(result.Error!);
        var next = result.Value!.Sheet;
        var valid = EnergyRules.Validate(next);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        return Result<CampaignState>.Success(state with
        {
            Characters = state.Characters.Select(c => c.Id == target ? c with { Sheet = next } : c).ToList()
        });
    }

    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, ManifestationInstance instance, StructuredEffect effect, AssetChange change)
    {
        if (instance.VoxOriginalMasteryRank is not null && VoxOriginalEffectRules.FixedReference(effect))
        {
            var reference = VoxOriginalEffectRules.ValidateReference(state, instance.CasterId, instance.Targets, effect);
            if (!reference.IsSuccess) return Result<CampaignState>.Fail(reference.Error!);
            if (change.CharacterId is { } selected && selected != reference.Value)
                return Result<CampaignState>.Fail("invalid_manifestation_target");
            if (change.ExpiresAt is not null || change.Value is not null || change.Amount != 0)
                return Result<CampaignState>.Fail("invalid_vox_original_effect_command");
        }
        if (effect.Operation == EffectOperation.SealCapability)
            return instance.VoxOriginalMasteryRank is not null
                ? CapabilitySealRules.Apply(state, instance, effect, change)
                : Result<CampaignState>.Fail("capability_seal_requires_adapter");
        if (effect.Operation is EffectOperation.Damage or EffectOperation.Heal or EffectOperation.Energy or EffectOperation.Anatomy)
        {
            var target = change.CharacterId ?? instance.CasterId;
            if (target != instance.CasterId && !instance.Targets.Contains(target)) return Result<CampaignState>.Fail("invalid_manifestation_target");
            var character = state.Characters.FirstOrDefault(c => c.Id == target);
            if (character?.Sheet?.Resources is null) return Result<CampaignState>.Fail("resources_not_initialized");
            var sheet = character.Sheet; var time = state.Timeline?.Seconds ?? 0;
            if (effect.Operation == EffectOperation.Energy)
            {
                if (effect.Amount is not { } gain) return Result<CampaignState>.Fail("invalid_manifestation_effect");
                var balance = checked(sheet.CurrentEnergy!.Value + gain); if (balance < 0) return Result<CampaignState>.Fail("insufficient_energy");
                return ResourceEngine.Apply(state, commandId, target, new(ResourceAction.SetBalance, Balance: Math.Min(EnergyRules.Derive(sheet).Value!.Reserve, balance), Reason: change.Reason));
            }
            HealthCommand health;
            if (effect.Operation == EffectOperation.Anatomy)
                health = new(HealthAction.RecordInjury, Injury: new(instance.Id + ":" + effect.Order, effect.ReferenceId ?? "Região arbitrada", effect.Description));
            else
            {
                if (effect.Amount is not > 0) return Result<CampaignState>.Fail("invalid_manifestation_effect");
                health = effect.Operation == EffectOperation.Damage ? new(HealthAction.Damage, effect.Amount.Value, effect.DamageKind ?? HealthParcelKind.Conventional,
                    "Manifestação " + instance.Id + ", efeito " + effect.Order, effect.Restrictions)
                    : new(HealthAction.Heal, effect.Amount.Value, Method: effect.HealingMethod, ParcelIds: change.HealingParcelIds);
            }
            var effectId = instance.Id + ":effect:" + effect.Order;
            // Dano que a própria pessoa causa a si não desgasta a Máscara nem a Auréola.
            var result = health.Action == HealthAction.Damage && instance.CasterId == target
                ? HealthRules.Damage(sheet, health, effectId, time) : HealthRules.Apply(sheet, health, effectId, time);
            if (!result.IsSuccess) return Result<CampaignState>.Fail(result.Error!);
            var next = effect.Operation == EffectOperation.Anatomy ? result.Value! : VitalJournal.Credit(result.Value!, effectId,
                effect.Operation == EffectOperation.Damage ? VitalCause.Damage : VitalCause.Healing, instance.CasterId);
            if (effect.Operation == EffectOperation.Damage && next.Resources!.Health!.Frozen)
            {
                var ledger = next.Resources.Health; var source = new DamageComponentSource(instance.CasterId, instance.Id, instance.DefinitionId, instance.DefinitionVersion);
                next = next with { Resources = next.Resources with { Health = ledger with { Trwanie = ledger.Trwanie! with { Impacts = ledger.Trwanie.Impacts.Select(i => i.Id == effectId ? i with { Components = i.Components.Select(c => c with { Source = source }).ToArray() } : i).ToArray() } } } };
            }
            if (effect.Operation == EffectOperation.Damage && next.CurrentHp < sheet.CurrentHp)
            {
                // Arbitragem legada não informa tipo elemental, natureza ou dano direto/residual.
                // Conservar apenas o que a instância já prova, sem mudar a resolução de HP.
                var ledger = next.Resources!.Health!;
                var trace = new ImpactParcelTrace(effectId, Source: new(instance.CasterId, instance.Id, instance.DefinitionId, instance.DefinitionVersion));
                next = next with
                {
                    Resources = next.Resources! with
                    {
                        Health = ledger with
                        {
                            Parcels = (ledger.Parcels ?? []).Select(p => p.Id == effectId ? p with { Impact = trace } : p).ToArray()
                        }
                    }
                };
            }
            var valid = EnergyRules.Validate(next); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            state = state with { Characters = state.Characters.ToList() };
            state.Characters[state.Characters.IndexOf(character)] = character with { Sheet = next }; return Result<CampaignState>.Success(state);
        }
        if (effect.Operation == EffectOperation.Property)
        {
            if (effect.ReferenceId is null || effect.PropertyAction is null) return Result<CampaignState>.Fail("invalid_manifestation_effect");
            var expiration = instance.VoxOriginalMasteryRank is not null
                ? effect.PropertyDurationSeconds is { } seconds ? checked((state.Timeline?.Seconds ?? 0) + seconds) : (decimal?)null
                : change.ExpiresAt;
            return PropertyRules.Change(state, effect.ReferenceId, effect.PropertyAction.Value, effect.PropertyValue, expiration);
        }
        if (effect.Operation == EffectOperation.Integrity)
        {
            if (effect.ReferenceId is null || effect.Amount is null or 0) return Result<CampaignState>.Fail("invalid_manifestation_effect");
            return AssetEngine.Apply(state, commandId, new(effect.Amount > 0 ? AssetAction.WearItem : AssetAction.RepairItem, Id: effect.ReferenceId, Amount: Math.Abs(effect.Amount.Value), Reason: change.Reason));
        }
        return change.ManualAcknowledgement ? Result<CampaignState>.Success(state) : Result<CampaignState>.Fail("manual_effect_acknowledgement_required");
    }
}
