using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class AssetEngine
{
    public const string Version = "assets-4";
    private static T[] Upsert<T>(T[]? items, T item, Func<T, string> id) => [.. (items ?? []).Where(i => id(i) != id(item)), item];
    public static string IntegrityBand(decimal? integrity, decimal maximum) => integrity is null ? "indisponível" : integrity <= 0 ? "destruído"
        : integrity / maximum >= .9m ? "intacto" : integrity / maximum > .6m ? "desgastado" : integrity / maximum > .3m ? "danificado"
        : integrity / maximum > .1m ? "grave" : "crítico";
    public static bool TechniqueAccess(AssetState assets, string techniqueId, Guid characterId)
    {
        var technique = (assets.Techniques ?? []).FirstOrDefault(t => t.Id == techniqueId); if (technique is null || technique.Sealed) return false;
        var owner = (assets.Ownership ?? []).FirstOrDefault(o => o.TechniqueId == techniqueId); if (owner is null) return false;
        if ((assets.Souls ?? []).Any(s => s.Id == owner.SoulId && s.CharacterId == characterId)) return true;
        return (assets.Bonds ?? []).Any(b => b.BearerId == characterId && b.End is null
            && (assets.Relics ?? []).Any(r => r.Id == b.RelicId && r.OriginalSoulId == owner.SoulId && r.Integrity > 0));
    }
    private static bool NeedsRelease(ManifestationDefinition definition) => definition.Access.RequiresRelease || definition.Category == ManifestationCategory.Release;
    // Aprendizado vale apenas neste vínculo. Revisões comuns conservam identidade, não concedem acesso novo.
    private static bool Learned(AssetState assets, RelicBond bond, ManifestationDefinition definition)
    {
        if (NeedsRelease(definition) || definition.Origin.RelicId != bond.RelicId) return false;
        bool Matches(ManifestationDefinition prior) => !NeedsRelease(prior) && prior.Id == definition.Id
            && prior.Origin.RelicId == bond.RelicId && prior.Origin.TechniqueId == definition.Origin.TechniqueId;
        return (assets.Instances ?? []).Any(instance => instance.BondId == bond.Id && instance.CasterId == bond.BearerId && instance.Start >= bond.Start
            && (assets.Catalog?.Manifestations ?? []).Any(prior => prior.Id == instance.DefinitionId && prior.Version == instance.DefinitionVersion
                && Matches(prior) && (prior.Access.Known || bond.ManifestationIds.Contains(prior.Id)
                    || (bond.LearnedManifestations ?? []).Any(l => l.InstanceId == instance.Id && l.DefinitionId == prior.Id
                        && l.DefinitionVersion == prior.Version && l.TechniqueId == prior.Origin.TechniqueId))));
    }
    // A revelação explícita é separada da lista inicial legada: adicionar conhecimento
    // agora nunca transforma uma utilização antiga e desconhecida em prova de aprendizado.
    private static bool Revealed(AssetState assets, RelicBond bond, ManifestationDefinition definition) =>
        (bond.Revelations ?? []).Any(r => r.DefinitionId == definition.Id && r.TechniqueId == definition.Origin.TechniqueId
            && (assets.Catalog?.Manifestations ?? []).Any(d => d.Id == r.DefinitionId && d.Version == r.DefinitionVersion
                && d.Origin.RelicId == bond.RelicId && d.Origin.TechniqueId == r.TechniqueId));
    // Conhecimento não é consentimento nem prova de uso. Mantém os registros legados
    // explícitos, mas não deduz revelação da existência de uma instância desconhecida.
    public static bool RelicManifestationKnown(AssetState assets, RelicBond bond, ManifestationDefinition definition) =>
        definition.Origin.RelicId == bond.RelicId && TechniqueOriginRules.MatchesOwnership(assets, definition)
        && (definition.Access.Known || bond.ManifestationIds.Contains(definition.Id) || Revealed(assets, bond, definition) || Learned(assets, bond, definition));

    private static Result<bool> ValidateRelations(CampaignState state)
    {
        var a = state.Assets!; var souls = a.Souls ?? []; var relics = a.Relics ?? []; var owners = a.Ownership ?? [];
        foreach (var inventory in (a.Items ?? []).GroupBy(i => i.OwnerCharacterId))
        {
            var weight = InventoryRules.TotalWeight(inventory.ToArray()); if (!weight.IsSuccess) return Result<bool>.Fail(weight.Error!);
        }
        if (relics.Any(r => r.ReleaseConstraint is { } rule && (!AssetCatalogRules.Text(rule.GroupId, 100) || !AssetCatalogRules.Text(rule.Source)))
            || (a.Bonds ?? []).Where(b => b.End is null && b.Release).Select(b => relics.SingleOrDefault(r => r.Id == b.RelicId)?.ReleaseConstraint?.GroupId)
                .OfType<string>().GroupBy(id => id).Any(g => g.Count() > 1)) return Result<bool>.Fail("release_incompatibility");
        if (souls.Any(s => !AssetCatalogRules.Text(s.Id, 100) || !AssetCatalogRules.Text(s.Name, 100) || s.CharacterId is { } id && !state.Characters.Any(c => c.Id == id))
            || souls.Where(s => s.CharacterId is not null).GroupBy(s => s.CharacterId).Any(g => g.Count() > 1)
            || owners.Any(o => !(a.Techniques ?? []).Any(t => t.Id == o.TechniqueId) || !souls.Any(s => s.Id == o.SoulId))
            || owners.GroupBy(o => o.SoulId).Any(g => g.Count() > 1 && !souls.Single(s => s.Id == g.Key).FrederickException)
            || relics.Any(r => !souls.Any(s => s.Id == r.OriginalSoulId && s.CharacterId is null) || r.MaximumIntegrity <= 0 || r.Integrity < 0 || r.Integrity > r.MaximumIntegrity)
            || relics.GroupBy(r => r.OriginalSoulId).Any(g => g.Count() > 1)) return Result<bool>.Fail("invalid_technique_ownership");
        return Result<bool>.Success(true);
    }
    private static CampaignState Synchronize(CampaignState state)
    {
        var a = state.Assets!; state = state with { Characters = state.Characters.ToList() };
        // Destruição registrada não é retirada de consentimento. Não conservar uma Liberação
        // ativa sem sua Relíquia, nem reativá-la implicitamente em uma correção posterior.
        if ((a.Bonds ?? []).Any(b => b.Release && (b.End is not null
            || !(a.Relics ?? []).Any(r => r.Id == b.RelicId && r.Integrity > 0))))
            a = a with
            {
                Bonds = a.Bonds!.Select(b => b.Release && (b.End is not null
                || !(a.Relics ?? []).Any(r => r.Id == b.RelicId && r.Integrity > 0)) ? b with { Release = false } : b).ToArray()
            };
        foreach (var c in state.Characters.ToArray())
        {
            if (c.Sheet is not { } sheet) continue;
            var soul = (a.Souls ?? []).FirstOrDefault(s => s.CharacterId == c.Id);
            var managedRelic = (a.Bonds ?? []).Any(b => b.BearerId == c.Id);
            if (soul is null && !managedRelic && sheet.ManagedAccess is null) continue;
            var innate = soul is null ? sheet.ManagedAccess?.Innate ?? sheet.Secrets.Access?.Innate ?? false
                : (a.Ownership ?? []).Any(o => o.SoulId == soul.Id && (a.Techniques ?? []).Any(t => t.Id == o.TechniqueId && !t.Sealed));
            var relic = !managedRelic ? sheet.ManagedAccess?.Relic ?? sheet.Secrets.Access?.Relic ?? false
                : (a.Bonds ?? []).Any(b => b.BearerId == c.Id && b.End is null && (a.Relics ?? []).Any(r => r.Id == b.RelicId && r.Integrity > 0));
            state.Characters[state.Characters.IndexOf(c)] = c with { Sheet = SheetRules.PreserveClass(SheetRules.PreserveClass(sheet) with { ManagedAccess = new(innate, relic) }) };
        }
        var instances = (a.Instances ?? []).Select(i =>
        {
            if (i.Status != InstanceStatus.Active || i.VoxOriginalPassive) return i;
            var definition = a.Catalog!.Manifestations!.Single(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion);
            var lost = CapabilitySealRules.Blocked(state, i.CasterId, i.DefinitionId)
                || !TechniqueOriginRules.CanUse(a, definition, i.CasterId)
                || ImpositionRules.Blocked(state, i.CasterId, definition)
                || definition.Origin.RelicId is { } sourceRelic && !(a.Relics ?? []).Any(r => r.Id == sourceRelic && r.Integrity > 0)
                || i.BondId is { } b && !(a.Bonds ?? []).Any(bond => bond.Id == b && bond.End is null
                    && (!(definition.Access.RequiresRelease || definition.Category == ManifestationCategory.Release) || bond.Release));
            return lost && !definition.Duration.SurvivesAccessLoss ? i with { End = state.Timeline?.Seconds ?? 0, Status = InstanceStatus.Ended } : i;
        }).ToArray();
        // Se a raiz paga perdeu acesso, encerrar a flag e reconciliar dependentes
        // nesta mesma operação. Não usar raízes históricas já encerradas para negar nova abertura.
        var endedRoots = (a.Instances ?? []).Where(i => i.Status == InstanceStatus.Active && i.BondId is not null
            && RelicReleaseRules.IsRoot(a, i) && instances.Any(n => n.Id == i.Id && n.Status == InstanceStatus.Ended))
            .Select(i => i.BondId!).ToHashSet(StringComparer.Ordinal);
        var next = state with { Assets = a with { Instances = instances } };
        if ((a.Bonds ?? []).Any(b => b.Release && endedRoots.Contains(b.Id)))
            return Synchronize(next with
            {
                Assets = next.Assets! with
                { Bonds = a.Bonds!.Select(b => endedRoots.Contains(b.Id) ? b with { Release = false } : b).ToArray() }
            });
        var reconciled = ImpositionRules.ReconcileEnded(next);
        return ReferenceEquals(reconciled, next) ? ManifestationScheduleRules.RemoveEndedSchedules(next) : Synchronize(reconciled);
    }
    public static Result<CampaignState> Apply(CampaignState original, Guid commandId, AssetChange change, DateTimeOffset? now = null) =>
        (original.Encounters ?? []).Any(e => e.Pending?.Kind is "racial-manifestation" or "racial-enclosure")
            ? Result<CampaignState>.Fail("combat_resolution_pending") : ApplyCore(original, commandId, change, wallClockNow: now);

    // Somente o candidato de Liberação pode abrir a flag e registrar a ativação tipada.
    // Não é um campo serializável de AssetChange nem uma permissão concedida ao mestre.
    internal static Result<CampaignState> ApplyReleaseStep(CampaignState original, Guid commandId, AssetChange change) =>
        change.Action == AssetAction.RecordManifestation || change.Action == AssetAction.SetRelease && change.Release
            ? ApplyCore(original, commandId, change, releaseStep: true)
            : Result<CampaignState>.Fail("release_executor_required");

    internal static Result<CampaignState> EndLifecycleInstance(CampaignState original, Guid commandId, string id, string reason) =>
        ApplyCore(original, commandId, new(AssetAction.EndManifestation, Id: id, Reason: reason), releaseStep: true);

    internal static CampaignState ReconcileImpositionAccess(CampaignState state) => Synchronize(state);

    internal static Result<CampaignState> ApplyImpositionStep(CampaignState original, Guid commandId, AssetChange change) =>
        change.Action == AssetAction.RecordManifestation ? ApplyCore(original, commandId, change, impositionStep: true)
            : Result<CampaignState>.Fail("imposition_executor_required");

    internal static bool TypedRelease(ManifestationDefinition definition) => definition.Category == ManifestationCategory.Release
        && (definition.Activation.ActionCost != "manual" || (definition.EnergyPolicyIds ?? []).Length > 0
            || (definition.MaintenancePolicyIds ?? []).Length > 0);

    // Entrada interna para um impacto já resolvido; o comando público não aceita estes dados.
    internal static Result<CampaignState> ApplyResolvedImpact(CampaignState original, Guid commandId,
        AssetChange change, DamageResolution damage, DamageSourceNature nature) =>
        change.Action == AssetAction.ApplyManifestationEffect
            ? ApplyCore(original, commandId, change, damage, nature)
            : Result<CampaignState>.Fail("invalid_manifestation_commit");

    private static Result<CampaignState> ApplyCore(CampaignState original, Guid commandId, AssetChange change,
        DamageResolution? resolvedImpact = null, DamageSourceNature nature = DamageSourceNature.Unspecified, VoxRecitationTrace? recitation = null, DateTimeOffset? wallClockNow = null, bool releaseStep = false, bool impositionStep = false)
    {
        if (change.Arbitration is { } evidence && (!ArbitrationRules.Valid(evidence)
            || change.Action is not (AssetAction.ChangeProperty or AssetAction.RestoreProperty or AssetAction.WearItem or AssetAction.RepairItem
                or AssetAction.ApplyManifestationEffect or AssetAction.RecordManifestation or AssetAction.EndManifestation or AssetAction.Retake or AssetAction.RecordConquest)))
            return Result<CampaignState>.Fail("invalid_arbitration_evidence");
        if (!Enum.IsDefined(change.Action) || !AssetCatalogRules.Text(change.Reason)) return Result<CampaignState>.Fail("reason_required");
        if ((change.VoxRolls is not null || change.VoxResolutionRoll is not null || change.VoxAreaSaves is not null || change.VoxAreaHealingTargets is not null) && change.Action != AssetAction.ApplyManifestationEffect)
            return Result<CampaignState>.Fail("invalid_asset_command");
        if (change.VoxUseMovement && change.Action is not (AssetAction.BeginVoxRecitation or AssetAction.CastKnownVox))
            return Result<CampaignState>.Fail("invalid_asset_command");
        if (change.VoxUseMasterBonus && change.Action is not (AssetAction.BeginVoxRecitation or AssetAction.CastKnownVox))
            return Result<CampaignState>.Fail("invalid_asset_command");
        if ((change.Action == AssetAction.CastReactiveVox) != (change.VoxReaction is not null))
            return Result<CampaignState>.Fail("invalid_vox_reaction_command");
        // A composição é uma arbitragem explícita do mestre, autorizada no serviço de campanha.
        // Não inferir execução automática de uma definição nem aceitar parâmetros de outros comandos.
        if (change.Action == AssetAction.RecordScheduledManifestation)
        {
            if (change.ScheduleRequest is not { } request || commandId == Guid.Empty || change.CharacterId is null)
                return Result<CampaignState>.Fail("invalid_manifestation_schedule");
            var activation = new AssetChange(AssetAction.RecordManifestation, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
                BondId: change.BondId, Targets: change.Targets, Space: change.Space, Parameters: change.Parameters,
                ScopeId: change.ScopeId, ResolutionOutcome: change.ResolutionOutcome);
            if (change != (activation with { Action = change.Action, ScheduleRequest = request }))
                return Result<CampaignState>.Fail("invalid_manifestation_schedule");
            // Recorte administrativo fora de encontro ativo: não simular custo de ação nem
            // abrir uma nova ativação durante uma resolução pendente.
            if (!TableRules.SafeBoundary(original) || (original.Encounters ?? []).Any(e => e.Started && !e.Ended))
                return Result<CampaignState>.Fail("manifestation_schedule_requires_adapter");
            return ManifestationScheduleRules.Prepare(original, original.Revision, commandId, activation,
                request.FirstMaintenanceAt, request.IntervalSeconds);
        }
        if (change.Action is AssetAction.ActivateRelicRelease or AssetAction.EndRelicRelease)
        {
            try { return RelicReleaseRules.Execute(original, commandId, change); }
            catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
            catch (InvalidOperationException) { return Result<CampaignState>.Fail("invalid_asset_reference"); }
        }
        if (change.Action == AssetAction.ActivateImposition)
            return ImpositionRules.Execute(original, commandId, change);
        if (change.ScheduleRequest is not null) return Result<CampaignState>.Fail("invalid_asset_command");
        if (VoxRecitationRules.IsAction(change.Action))
        {
            var recited = VoxRecitationRules.Apply(original, commandId, change, (state, activation, trace) =>
                ApplyCore(state, commandId, activation, recitation: trace), wallClockNow);
            return recited.IsSuccess && change.Action == AssetAction.BeginVoxRecitation
                ? Result<CampaignState>.Success(RacialDeclarationRules.Open(recited.Value!, change.CharacterId!.Value, commandId)) : recited;
        }
        if (change.Action == AssetAction.ResolveManifestationImmediate)
        {
            var targets = change.ImmediateTargets;
            if (targets is not { Length: > 0 and <= 100 })
                return Result<CampaignState>.Fail("invalid_manifestation_commit");
            var activation = new AssetChange(AssetAction.RecordManifestation, Id: change.Id, Reason: change.Reason,
                CharacterId: change.CharacterId, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
                BondId: change.BondId, Targets: change.Targets, Space: change.Space, Parameters: change.Parameters,
                ScopeId: change.ScopeId, ResolutionOutcome: change.ResolutionOutcome);
            if (change != (activation with { Action = change.Action, ImmediateTargets = change.ImmediateTargets }))
                return Result<CampaignState>.Fail("invalid_manifestation_commit");
            return ManifestationCommitRules.ResolveImmediate(original, original.Revision, commandId, activation, targets);
        }
        if (change.ImmediateTargets is not null) return Result<CampaignState>.Fail("invalid_asset_command");
        var state = original with { Characters = original.Characters.ToList(), Assets = original.Assets ?? new() };
        var a = state.Assets!; var now = state.Timeline?.Seconds ?? 0; var id = change.Id ?? commandId.ToString("N");
        try
        {
            if (change.TechniqueReading is not null && change.Action != AssetAction.SaveTechniqueReading) return Result<CampaignState>.Fail("invalid_asset_command");
            if (change.BloodSample is not null && change.Action != AssetAction.RecordBloodSample) return Result<CampaignState>.Fail("invalid_asset_command");
            switch (change.Action)
            {
                case AssetAction.RecordBloodSample:
                    if (change.BloodSample is not { } blood || change != new AssetChange(AssetAction.RecordBloodSample, Reason: change.Reason, BloodSample: blood)
                        || !AssetCatalogRules.Text(blood.Id, 100) || !AssetCatalogRules.Text(blood.Source)
                        || blood.CommandId != Guid.Empty || !state.Characters.Any(c => c.Id == blood.HolderId)
                        || !state.Characters.Any(c => c.Id == blood.TargetId) || (a.BloodSamples ?? []).Any(s => s.Id == blood.Id)) return Result<CampaignState>.Fail("invalid_blood_sample");
                    a = a with { BloodSamples = [.. a.BloodSamples ?? [], blood with { CommandId = commandId }] }; id = blood.Id; break;
                case AssetAction.ImportCatalog:
                    if (change.Catalog is null) return Result<CampaignState>.Fail("invalid_asset_catalog");
                    var previousCatalog = a.Catalog ?? new();
                    var imported = AssetCatalogRules.Import(previousCatalog, change.Catalog);
                    if (!imported.IsSuccess) return Result<CampaignState>.Fail(imported.Error!);
                    var previouslyPublished = (previousCatalog.Manifestations ?? [])
                        .Select(d => (d.Id, d.Version)).ToHashSet();
                    var incomingDefinitions = (change.Catalog.Manifestations ?? [])
                        .Select(incoming => (imported.Value!.Manifestations ?? []).Single(d => d.Id == incoming.Id && d.Version == incoming.Version));
                    foreach (var incomingDefinition in incomingDefinitions)
                    {
                        // Uma revisão já publicada pode ser reimportada idempotentemente mesmo
                        // quando sua fonte ativa foi removida por uma correção de snapshot.
                        // Revisões novas continuam exigindo fonte e ownership ativos.
                        if (previouslyPublished.Contains((incomingDefinition.Id, incomingDefinition.Version))) continue;
                        if ((incomingDefinition.Origin.TechniqueId is { } techniqueId && !(a.Techniques ?? []).Any(t => t.Id == techniqueId))
                            || (incomingDefinition.Origin.RelicId is { } relicId && !(a.Relics ?? []).Any(r => r.Id == relicId))
                            || (incomingDefinition.Category is ManifestationCategory.Innate or ManifestationCategory.Expansion && incomingDefinition.Origin.TechniqueId is null)
                            || (incomingDefinition.Category is ManifestationCategory.Relic or ManifestationCategory.Release && incomingDefinition.Origin.RelicId is null))
                            return Result<CampaignState>.Fail("catalog_reference_missing");
                        if (!TechniqueOriginRules.MatchesOwnership(a, incomingDefinition))
                            return Result<CampaignState>.Fail("manifestation_origin_mismatch");
                    }
                    if ((imported.Value!.Manifestations ?? []).Any(d => d.VoxOriginalCreatorId is not null
                        && (!state.Characters.Any(c => c.Id == d.VoxOriginalCreatorId)
                            || (state.MasteryCatalog ?? []).Any(m => m.Id == d.Access.MasteryId))))
                        return Result<CampaignState>.Fail("invalid_vox_original_catalog");
                    var catalogOrigins = AssetCatalogOriginRules.Capture(a, imported.Value!);
                    if (!catalogOrigins.IsSuccess) return Result<CampaignState>.Fail(catalogOrigins.Error!);
                    a = a with { Catalog = imported.Value, CatalogOrigins = catalogOrigins.Value }; break;
                case AssetAction.SaveSoul:
                    if (change.Soul is not { } soul) return Result<CampaignState>.Fail("invalid_soul");
                    var previousSoul = (a.Souls ?? []).FirstOrDefault(s => s.Id == soul.Id);
                    if ((previousSoul is not null && (previousSoul.CharacterId != soul.CharacterId || previousSoul.FrederickException != soul.FrederickException))
                        || !AssetCatalogOriginRules.SoulIdentityMatches(a.CatalogOrigins, soul, previousSoul is not null))
                        return Result<CampaignState>.Fail("soul_identity_pinned");
                    a = a with { Souls = Upsert(a.Souls, soul, s => s.Id) }; id = soul.Id; break;
                case AssetAction.SaveTechnique:
                    if (change.Technique is not { } technique || !AssetCatalogRules.Text(technique.Id, 100) || !AssetCatalogRules.Text(technique.Name, 100)
                        || !AssetCatalogRules.Text(technique.Concept, 10000) || !AssetCatalogRules.Text(technique.Description, 20000, false)
                        || !AssetCatalogRules.Text(technique.Limitations, 10000, false) || !Enum.IsDefined(technique.Visibility)) return Result<CampaignState>.Fail("invalid_technique");
                    a = a with { Techniques = Upsert(a.Techniques, technique, t => t.Id) }; id = technique.Id; break;
                case AssetAction.SaveTechniqueReading:
                    // Só a avaliação muda: técnica, titularidade, definições e fichas ficam como estão.
                    if (change.TechniqueReading is not { } reading || change != new AssetChange(AssetAction.SaveTechniqueReading, Reason: change.Reason, TechniqueReading: reading)
                        || !AssetCatalogRules.Text(reading.Source, 1000) || reading.Axes is not { Length: > 0 }
                        || reading.Axes.Any(axis => axis is null || !Enum.IsDefined(axis.Axis) || !Enum.IsDefined(axis.Level) || axis.Note is not null && !AssetCatalogRules.Text(axis.Note, 500))
                        || reading.Axes.Select(axis => axis.Axis).Distinct().Count() != reading.Axes.Length) return Result<CampaignState>.Fail("invalid_technique_reading");
                    if (!(a.Techniques ?? []).Any(known => known.Id == reading.TechniqueId)) return Result<CampaignState>.Fail("technique_not_found");
                    a = a with { TechniqueReadings = Upsert(a.TechniqueReadings, reading with { Axes = [.. reading.Axes.OrderBy(axis => axis.Axis)] }, saved => saved.TechniqueId) }; id = reading.TechniqueId; break;
                case AssetAction.AssignTechnique:
                    if (change.TechniqueId is null || change.SoulId is null || (a.Ownership ?? []).Any(o => o.TechniqueId == change.TechniqueId)) return Result<CampaignState>.Fail("technique_already_owned");
                    a = a with { Ownership = [.. a.Ownership ?? [], new(change.TechniqueId, change.SoulId)] }; id = change.TechniqueId; break;
                case AssetAction.SaveRelic:
                    if (change.Relic is not { } relic || !AssetCatalogRules.Text(relic.Id, 100) || !AssetCatalogRules.Text(relic.Name, 100) || !Enum.IsDefined(relic.Visibility)
                        || relic.Overlays is not null) return Result<CampaignState>.Fail("invalid_relic");
                    var existingRelic = (a.Relics ?? []).FirstOrDefault(r => r.Id == relic.Id);
                    if ((existingRelic is not null && (existingRelic.OriginalSoulId != relic.OriginalSoulId || existingRelic.MaximumIntegrity != relic.MaximumIntegrity))
                        || !AssetCatalogOriginRules.RelicIdentityMatches(a.CatalogOrigins, relic, existingRelic is not null))
                        return Result<CampaignState>.Fail("relic_identity_pinned");
                    a = a with { Relics = Upsert(a.Relics, relic with { Overlays = existingRelic?.Overlays }, r => r.Id) }; id = relic.Id; break;
                case AssetAction.BindRelic:
                    var binding = RelicBindingRules.Prepare(a, id, change.RelicId, change.CharacterId,
                        state.Characters.Any(c => c.Id == change.CharacterId), now, change.Form, change.ManifestationIds, change.Consent, change.Notes);
                    if (!binding.IsSuccess) return Result<CampaignState>.Fail(binding.Error!);
                    a = a with { Bonds = [.. a.Bonds ?? [], binding.Value!] }; break;
                case AssetAction.RevealRelicManifestation:
                    if (commandId == Guid.Empty || change.Id is null || change.DefinitionId is null || change.DefinitionVersion is null
                        || change != new AssetChange(AssetAction.RevealRelicManifestation, Id: change.Id, Reason: change.Reason,
                            DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion))
                        return Result<CampaignState>.Fail("invalid_asset_command");
                    var revealedBond = (a.Bonds ?? []).FirstOrDefault(b => b.Id == id && b.End is null);
                    if (revealedBond is null || !(a.Relics ?? []).Any(r => r.Id == revealedBond.RelicId && r.Integrity > 0))
                        return Result<CampaignState>.Fail("relic_bond_unavailable");
                    var revealedDefinition = (a.Catalog?.Manifestations ?? []).FirstOrDefault(d => d.Id == change.DefinitionId && d.Version == change.DefinitionVersion && d.Verified);
                    if (revealedDefinition is null || revealedDefinition.Origin.RelicId != revealedBond.RelicId || !TechniqueOriginRules.MatchesOwnership(a, revealedDefinition))
                        return Result<CampaignState>.Fail("relic_revelation_unavailable");
                    if (RelicManifestationKnown(a, revealedBond, revealedDefinition)) return Result<CampaignState>.Fail("relic_manifestation_already_known");
                    a = a with
                    {
                        Bonds = Upsert(a.Bonds, revealedBond with
                        {
                            Revelations = [.. revealedBond.Revelations ?? [],
                        new(revealedDefinition.Id, revealedDefinition.Version, revealedDefinition.Origin.TechniqueId, commandId, now)]
                        }, b => b.Id)
                    }; break;
                case AssetAction.EndBond:
                case AssetAction.SetConsent:
                case AssetAction.SetRelease:
                    var bond = (a.Bonds ?? []).FirstOrDefault(b => b.Id == id && b.End is null);
                    if (bond is null) return Result<CampaignState>.Fail("relic_bond_unavailable");
                    if (change.Action == AssetAction.SetRelease && change.Release)
                    {
                        if (!releaseStep && ((state.Encounters ?? []).Any(e => e.Started && !e.Ended)
                            || (a.Catalog?.Manifestations ?? []).Any(d => d.Origin.RelicId == bond.RelicId && TypedRelease(d))))
                            return Result<CampaignState>.Fail("release_executor_required");
                        if (!bond.Consent) return Result<CampaignState>.Fail("relic_consent_required");
                        if (!(a.Relics ?? []).Any(r => r.Id == bond.RelicId && r.Integrity > 0))
                            return Result<CampaignState>.Fail("relic_bond_unavailable");
                    }
                    if (change.Action == AssetAction.SetRelease && !change.Release
                        && (a.Instances ?? []).Any(i => i.BondId == bond.Id && i.Status == InstanceStatus.Active && RelicReleaseRules.IsRoot(a, i)))
                        return Result<CampaignState>.Fail("release_executor_required");
                    var nextBond = change.Action == AssetAction.EndBond ? bond with { End = now, Release = false }
                        : change.Action == AssetAction.SetConsent ? bond with { Consent = change.Consent } : bond with { Release = change.Release };
                    a = a with { Bonds = Upsert(a.Bonds, nextBond, b => b.Id) }; break;
                case AssetAction.Retake:
                    var retaken = (a.Techniques ?? []).FirstOrDefault(t => t.Id == change.TechniqueId);
                    var currentOwner = (a.Ownership ?? []).FirstOrDefault(o => o.TechniqueId == change.TechniqueId);
                    var destination = (a.Souls ?? []).FirstOrDefault(s => s.Id == change.SoulId && s.FrederickException && s.CharacterId is not null);
                    if (retaken?.FormerlyOwnedByFrederick != true || currentOwner is null || destination is null || currentOwner.SoulId == destination.Id
                        || (a.Relics ?? []).Any(r => r.OriginalSoulId == currentOwner.SoulId)) return Result<CampaignState>.Fail("retake_ineligible");
                    a = a with { Ownership = Upsert(a.Ownership, currentOwner with { SoulId = destination.Id }, o => o.TechniqueId) }; id = retaken.Id; break;
                case AssetAction.CreateItem:
                    var model = (a.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == change.ModelId && m.Version == change.ModelVersion && m.Verified);
                    if (model is null || !state.Characters.Any(c => c.Id == change.CharacterId) || (a.Items ?? []).Any(i => i.Id == id)
                        || change.Quantity <= 0 || change.Ammunition < 0) return Result<CampaignState>.Fail("item_model_unavailable");
                    if (!InventoryRules.CanStack(model.Kind) && change.Quantity != 1) return Result<CampaignState>.Fail("equipment_requires_individual_copy");
                    a = a with
                    {
                        Items = [.. a.Items ?? [], new(id, model.Id, model.Version, change.Name ?? model.Name, change.CharacterId!.Value,
                        change.Position ?? "mochila", change.Slot, model.MaximumIntegrity, change.Quantity, change.Ammunition, model.WeightKg, [change.Reason!], Destroyed: false)]
                    }; break;
                case AssetAction.MoveItem:
                case AssetAction.WearItem:
                case AssetAction.RepairItem:
                case AssetAction.ConsumeItem:
                    var item = (a.Items ?? []).FirstOrDefault(i => i.Id == id); if (item is null) return Result<CampaignState>.Fail("item_unavailable");
                    var itemModel = a.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
                    if (!InventoryRules.CanStack(itemModel.Kind) && item.Quantity != 1) return Result<CampaignState>.Fail("equipment_stack_requires_separation");
                    var currentIntegrity = InventoryRules.EffectiveIntegrity(item);
                    if (currentIntegrity is null) return Result<CampaignState>.Fail("property_consequence_requires_arbitration");
                    if (change.Action == AssetAction.MoveItem)
                    {
                        if (InventoryRules.IsDestroyed(item) || item.Quantity <= 0 || !AssetCatalogRules.Text(change.Position, 100) || change.CharacterId is { } owner && !state.Characters.Any(c => c.Id == owner)) return Result<CampaignState>.Fail("invalid_item_change");
                        item = item with { OwnerCharacterId = change.CharacterId ?? item.OwnerCharacterId, Position = change.Position!, Slot = change.Slot };
                    }
                    else if (change.Action == AssetAction.WearItem)
                    {
                        if (change.Amount <= 0) return Result<CampaignState>.Fail("invalid_item_change");
                        var damage = Math.Min(currentIntegrity.Value, change.Amount); var after = currentIntegrity.Value - damage;
                        item = item with
                        {
                            Integrity = after <= 0 ? 0 : Math.Max(0, item.Integrity - damage),
                            Destroyed = InventoryRules.IsDestroyed(item) || after <= 0,
                            Overlays = (item.Overlays ?? []).Select(o => o.Binding == PropertyBinding.Integrity && o.WrittenValue is { } w ? o with { WrittenValue = Math.Max(0, w - damage) } : o).ToArray()
                        };
                    }
                    else if (change.Action == AssetAction.RepairItem)
                    {
                        if (InventoryRules.IsDestroyed(item) || change.Amount <= 0) return Result<CampaignState>.Fail("destroyed_item_no_repair");
                        var repair = Math.Min(change.Amount, itemModel.MaximumIntegrity - currentIntegrity.Value);
                        item = item with { Integrity = Math.Min(itemModel.MaximumIntegrity, checked(item.Integrity + repair)), Overlays = (item.Overlays ?? []).Select(o => o.Binding == PropertyBinding.Integrity && o.WrittenValue is { } w ? o with { WrittenValue = w + repair } : o).ToArray(), PerkSpent = item.PerkSpent && repair < itemModel.MaximumIntegrity / 2 };
                    }
                    else
                    {
                        if (InventoryRules.IsDestroyed(item) || change.Quantity <= 0 || item.Quantity < change.Quantity || !InventoryRules.CanStack(itemModel.Kind)) return Result<CampaignState>.Fail("invalid_item_consumption");
                        item = item with { Quantity = item.Quantity - change.Quantity };
                    }
                    a = a with { Items = Upsert(a.Items, item with { History = [.. item.History ?? [], change.Reason!] }, i => i.Id) }; break;
                case AssetAction.ReloadItem:
                    // Id é a arma; ModelId é a pilha de munição que enche o carregador.
                    var loaded = ItemMechanicsRules.Reload(a, id, change.ModelId, change.Reason!);
                    if (!loaded.IsSuccess) return Result<CampaignState>.Fail(loaded.Error!);
                    a = a with { Items = loaded.Value! }; break;
                case AssetAction.SeparateEquipment:
                    var stack = (a.Items ?? []).FirstOrDefault(i => i.Id == id);
                    if (stack is null) return Result<CampaignState>.Fail("item_unavailable");
                    var stackModel = a.Catalog!.Items!.Single(m => m.Id == stack.ModelId && m.Version == stack.ModelVersion);
                    if (InventoryRules.CanStack(stackModel.Kind) || stack.Quantity is < 2 or > 1000) return Result<CampaignState>.Fail("invalid_equipment_separation");
                    if ((stack.Overlays ?? []).Length > 0) return Result<CampaignState>.Fail("restore_properties_before_separation");
                    var note = $"Separação explícita de pilha legada com {stack.Quantity} peças; integridade registrada confirmada por peça. Munição e referências permanecem na cópia original.";
                    var pieces = Enumerable.Range(0, stack.Quantity).Select(n => stack with
                    {
                        Id = n == 0 ? stack.Id : $"{commandId:N}:{n}",
                        Quantity = 1,
                        Slot = n == 0 ? stack.Slot : null,
                        Ammunition = n == 0 ? stack.Ammunition : 0,
                        Destroyed = InventoryRules.IsDestroyed(stack),
                        History = [.. stack.History ?? [], note, change.Reason!]
                    }).ToArray();
                    if (pieces.Skip(1).Any(p => a.Items!.Any(i => i.Id == p.Id))) return Result<CampaignState>.Fail("invalid_equipment_separation");
                    a = a with { Items = [.. a.Items!.Where(i => i.Id != stack.Id), .. pieces] }; break;
                case AssetAction.SaveEntity:
                    if (change.Entity is not { } entity || !AssetCatalogRules.Text(entity.Id, 100) || !AssetCatalogRules.Text(entity.Name, 100)
                        || entity.Kind is not (EntityKind.Construction or EntityKind.Scenery) || !Enum.IsDefined(entity.Visibility)
                        || entity.ControllerCharacterId is { } ctrl && !state.Characters.Any(c => c.Id == ctrl)) return Result<CampaignState>.Fail("invalid_asset_entity");
                    var oldEntity = (a.Entities ?? []).FirstOrDefault(e => e.Id == entity.Id);
                    if (oldEntity is not null && oldEntity.Kind != entity.Kind) return Result<CampaignState>.Fail("asset_identity_pinned");
                    a = a with { Entities = Upsert(a.Entities, entity, e => e.Id) }; id = entity.Id; break;
                case AssetAction.RegisterProperty:
                    if (change.Property is not { } property || (a.Properties ?? []).Any(p => p.Id == property.Id)) return Result<CampaignState>.Fail("invalid_property_reference");
                    if (property.EntityKind == EntityKind.Character && Guid.TryParse(property.EntityId, out var characterId)) property = property with { EntityId = characterId.ToString() };
                    var validReference = PropertyRules.ValidateReference(state, property); if (!validReference.IsSuccess) return Result<CampaignState>.Fail(validReference.Error!);
                    a = a with { Properties = [.. a.Properties ?? [], property] }; id = property.Id; break;
                case AssetAction.ChangeProperty:
                case AssetAction.RestoreProperty:
                    var altered = PropertyRules.Change(state, id, change.PropertyAction, change.Value, change.ExpiresAt, change.Action == AssetAction.RestoreProperty);
                    if (!altered.IsSuccess) return altered;
                    state = altered.Value!; a = state.Assets!; break;
                case AssetAction.StartScope:
                    if ((a.Scopes ?? []).Any(s => s.End is null) || (a.Scopes ?? []).Any(s => s.Id == id)) return Result<CampaignState>.Fail("catalog_scope_active");
                    var pins = (a.Catalog?.Manifestations ?? []).GroupBy(d => d.Id).Select(g => new DefinitionPin(g.Key, g.Last().Version)).ToArray();
                    a = a with { Scopes = [.. a.Scopes ?? [], new(id, now, null, pins)] }; break;
                case AssetAction.EndScope:
                    if (!(a.Scopes ?? []).Any(s => s.Id == id && s.End is null)) return Result<CampaignState>.Fail("catalog_scope_unavailable");
                    a = a with { Scopes = a.Scopes!.Select(s => s.Id == id ? s with { End = now } : s).ToArray() }; break;
                case AssetAction.CastOriginalVox:
                case AssetAction.CastReactiveVox:
                case AssetAction.CastKnownVox:
                case AssetAction.RecordManifestation:
                    if (!ManifestationEffects.ValidOutcome(change.ResolutionOutcome ?? "manual")) return Result<CampaignState>.Fail("invalid_manifestation_outcome");
                    var scope = (a.Scopes ?? []).FirstOrDefault(s => s.Id == change.ScopeId && s.End is null);
                    if (scope is null) return Result<CampaignState>.Fail("catalog_scope_unavailable");
                    var pin = scope.Pins.FirstOrDefault(p => p.Id == change.DefinitionId);
                    var definition = (a.Catalog?.Manifestations ?? []).FirstOrDefault(d => d.Id == pin?.Id && d.Version == pin.Version);
                    if (change.DefinitionVersion is not null && change.DefinitionVersion != pin?.Version) return Result<CampaignState>.Fail("manifestation_revision_pinned");
                    if (definition is null || !definition.Verified || !definition.Access.Eligible || !definition.ManualOnly || (a.Instances ?? []).Any(i => i.Id == id)
                        || !state.Characters.Any(c => c.Id == change.CharacterId && c.Sheet is not null)) return Result<CampaignState>.Fail("manifestation_unavailable");
                    if (definition.Targeting.Racial is not null) return Result<CampaignState>.Fail("racial_executor_required");
                    if (definition.Targeting.Regeneration) return Result<CampaignState>.Fail("regeneration_executor_required");
                    if (definition.Targeting.Hartowanie) return Result<CampaignState>.Fail("hartowanie_executor_required");
                    if (CapabilitySealRules.Blocked(state, change.CharacterId!.Value, definition.Id))
                        return Result<CampaignState>.Fail("capability_sealed");
                    // O catálogo tipado de Vox ainda não possui adaptador de execução/autoridade.
                    // O caminho manual genérico não pode contornar conhecimento, recitação ou autoria.
                    var reactiveVox = change.Action == AssetAction.CastReactiveVox;
                    var vox = reactiveVox || change.Action == AssetAction.CastKnownVox;
                    var originalVox = change.Action == AssetAction.CastOriginalVox;
                    if (!vox && !originalVox && (definition.VoxGrade is not null || definition.Category == ManifestationCategory.VoxZero))
                        return Result<CampaignState>.Fail("vox_executor_pending");
                    var instanceEffects = definition.Effects;
                    if (originalVox)
                    {
                        var pinnedEffects = VoxOriginalEffectRules.PinTargets(state, change.Targets ?? [], instanceEffects);
                        if (!pinnedEffects.IsSuccess) return Result<CampaignState>.Fail(pinnedEffects.Error!);
                        instanceEffects = pinnedEffects.Value!;
                        var prepared = VoxOriginalExecutionRules.Prepare(state, commandId, change, definition with { Effects = instanceEffects });
                        if (!prepared.IsSuccess) return prepared;
                        state = prepared.Value!;
                    }
                    else if (reactiveVox)
                    {
                        var response = VoxReactionRules.Prepare(state, commandId, change, definition);
                        if (!response.IsSuccess) return Result<CampaignState>.Fail(response.Error!);
                        var candidate = response.Value!;
                        state = candidate.State;
                        recitation = candidate.Trace;
                        if (candidate.Failure is { } failure)
                            return VoxReactionRules.RecordFailure(state, commandId, change, failure);
                    }
                    else if (vox && recitation is null)
                    {
                        var prepared = VoxInstantRules.PrepareAction(state, commandId, change, definition);
                        if (!prepared.IsSuccess) return prepared;
                        state = prepared.Value!;
                    }
                    if (!TechniqueOriginRules.CanUse(a, definition, change.CharacterId!.Value)
                        || definition.Origin.RelicId is null && change.BondId is not null) return Result<CampaignState>.Fail("manifestation_access_denied");
                    // D0 não é um executor: nenhum registro genérico pode abrir uma
                    // Imposição sem a futura transação de ação, Energy e risco neurológico.
                    if (ImpositionRules.Blocked(state, change.CharacterId!.Value, definition)) return Result<CampaignState>.Fail("imposition_neurological_block");
                    if ((definition.Category == ManifestationCategory.Expansion) != impositionStep)
                        return Result<CampaignState>.Fail("imposition_executor_required");
                    if (definition.Category == ManifestationCategory.Release && !releaseStep
                        && ((state.Encounters ?? []).Any(e => e.Started && !e.Ended)
                            || (a.Catalog?.Manifestations ?? []).Any(d => d.Origin.RelicId == definition.Origin.RelicId && TypedRelease(d))))
                        return Result<CampaignState>.Fail("release_executor_required");
                    if (releaseStep && definition.Category != ManifestationCategory.Release)
                        return Result<CampaignState>.Fail("release_executor_required");
                    RelicBond? manifestationBond = null;
                    if (definition.Origin.RelicId is { } sourceRelic)
                    {
                        manifestationBond = (a.Bonds ?? []).FirstOrDefault(b => b.Id == change.BondId && b.RelicId == sourceRelic && b.End is null && b.BearerId == change.CharacterId);
                        if (manifestationBond is null || !(a.Relics ?? []).Any(r => r.Id == sourceRelic && r.Integrity > 0)
                            || NeedsRelease(definition) && (!manifestationBond.Release
                                || !manifestationBond.Consent && (definition.Category == ManifestationCategory.Release
                                    || !RelicManifestationKnown(a, manifestationBond, definition)))
                            || !NeedsRelease(definition) && !manifestationBond.Consent && !Learned(a, manifestationBond, definition)) return Result<CampaignState>.Fail("relic_consent_required");
                    }
                    if ((change.Targets ?? []).Any(t => !state.Characters.Any(c => c.Id == t))) return Result<CampaignState>.Fail("invalid_manifestation_target");
                    var caster = state.Characters.Single(c => c.Id == change.CharacterId);
                    if (vox && VoxTargetingRules.Typed(definition))
                    {
                        var geometry = VoxTargetingRules.Validate(state, caster.Id, change.Targets ?? [], definition);
                        if (!geometry.IsSuccess) return Result<CampaignState>.Fail(geometry.Error!);
                    }
                    var compositeVox = vox && VoxCompositeRules.Supported(definition);
                    VoxDamageCast? damageCast = null;
                    if (vox && (compositeVox || VoxDamageRules.Supported(definition)))
                    {
                        var damagePreparation = VoxDamageRules.Prepare(state, caster.Id, change.Targets ?? [],
                            compositeVox ? VoxCompositeRules.DamageDefinition(definition) : definition, recitation);
                        if (!damagePreparation.IsSuccess) return Result<CampaignState>.Fail(damagePreparation.Error!);
                        damageCast = damagePreparation.Value!;
                    }
                    VoxConditionCast? conditionCast = null;
                    if (vox && (compositeVox || VoxConditionRules.Supported(definition)))
                    {
                        var conditionPreparation = VoxConditionRules.Prepare(state, caster.Id, change.Targets ?? [],
                            compositeVox ? VoxCompositeRules.ConditionDefinition(definition) : definition, recitation);
                        if (!conditionPreparation.IsSuccess) return Result<CampaignState>.Fail(conditionPreparation.Error!);
                        conditionCast = conditionPreparation.Value!;
                    }
                    VoxHealingCast? integrityCast = null;
                    if (vox && VoxIntegrityRules.Supported(definition))
                    {
                        var eligible = VoxIntegrityRules.ValidateTarget(state, change.Targets ?? [], change.Parameters);
                        if (!eligible.IsSuccess) return Result<CampaignState>.Fail(eligible.Error!);
                        var preparation = VoxHealingRules.Prepare(caster.Sheet!, definition, recitation);
                        if (!preparation.IsSuccess) return Result<CampaignState>.Fail(preparation.Error!);
                        integrityCast = preparation.Value!;
                    }
                    VoxHealingCast? healingCast = null;
                    if (vox && (VoxHealingRules.Supported(definition) || reactiveVox && VoxHealingRules.SupportedReaction(definition)))
                    {
                        if (!VoxHealingRules.ValidTargets(state, change.Targets ?? [], definition)) return Result<CampaignState>.Fail("vox_healing_single_target_required");
                        var healingPreparation = VoxHealingRules.Prepare(caster.Sheet!, definition, recitation);
                        if (!healingPreparation.IsSuccess) return Result<CampaignState>.Fail(healingPreparation.Error!);
                        healingCast = healingPreparation.Value!;
                    }
                    var paymentPlan = vox ? VoxInstantRules.PreparePayment(state, caster.Sheet!, definition, now)
                        : originalVox ? VoxOriginalExecutionRules.Payment(state, caster.Sheet!, definition, now)
                        : ManifestationPaymentRules.Prepare(state, caster.Sheet!, definition, now);
                    if (!paymentPlan.IsSuccess)
                        return reactiveVox && recitation is not null
                            ? VoxReactionRules.RecordFailure(state, commandId, change, paymentPlan.Error!)
                            : Result<CampaignState>.Fail(paymentPlan.Error!);
                    var paid = paymentPlan.Value!;
                    var ownCost = paid.Outcome.OwnCost;
                    var ambientCost = paid.Outcome.AmbientCost;
                    var vitalCost = paid.Outcome.VitalCost;
                    var paidPolicies = paid.Policies;
                    if (paidPolicies.Length > 0)
                        state.Characters[state.Characters.IndexOf(caster)] = caster with { Sheet = paid.Outcome.Sheet };
                    a = a with
                    {
                        Instances = [.. a.Instances ?? [], new(id, definition.Id, definition.Version, caster.Id, change.BondId,
                        change.Targets ?? [], change.Space ?? "manual", change.Parameters ?? "", ownCost, ambientCost, vitalCost, now, null, InstanceStatus.Active,
                        new[] { definition.Origin.TechniqueId, change.BondId }.Where(s => s is not null).Select(s => s!).ToArray(), instanceEffects.OrderBy(e => e.Order).ToArray(), definition.Source, change.Reason!, ResolutionOutcome: change.ResolutionOutcome ?? "manual",
                        ActivationTrace: new(state.Id, original.Revision, commandId, scope.Id, Version, definition.Origin, manifestationBond?.Id,
                            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition))), paidPolicies), Recitation: recitation, VoxReaction: change.VoxReaction,
                        VoxOriginalMasteryRank: originalVox ? CombatMath.Mastery(caster.Sheet!, definition.Access.MasteryId) : null, VoxHealing: healingCast, VoxDamage: damageCast, VoxIntegrity: integrityCast, VoxCondition: conditionCast)]
                    };
                    // Pago e com teste de acerto, é um ataque como outro para o que valia só para o próximo.
                    if (definition.Targeting?.Resolution == ResolutionKind.Attack) state = CombatTalents.Attacked(state, caster.Id);
                    if (manifestationBond is not null && !NeedsRelease(definition)
                        && RelicManifestationKnown(a, manifestationBond, definition))
                    {
                        var learned = manifestationBond.LearnedManifestations ?? [];
                        if (!learned.Any(l => l.DefinitionId == definition.Id && l.TechniqueId == definition.Origin.TechniqueId))
                            a = a with { Bonds = Upsert(a.Bonds, manifestationBond with { LearnedManifestations = [.. learned, new(definition.Id, definition.Version, definition.Origin.TechniqueId, id)] }, b => b.Id) };
                    }
                    break;
                case AssetAction.ReleaseCapabilitySeal:
                    var released = CapabilitySealRules.Release(state, change);
                    if (!released.IsSuccess) return released;
                    state = released.Value!; a = state.Assets!; break;
                case AssetAction.EndManifestation:
                    if ((a.Instances ?? []).Any(i => i.Id == id && i.VoxOriginalPassive && i.Status == InstanceStatus.Active))
                        return Result<CampaignState>.Fail("vox_passive_lifecycle_managed");
                    var ending = (a.Instances ?? []).SingleOrDefault(i => i.Id == id && i.Status == InstanceStatus.Active);
                    if (ending is null) return Result<CampaignState>.Fail("manifestation_unavailable");
                    if (RelicReleaseRules.IsRoot(a, ending))
                    {
                        if (!releaseStep) return Result<CampaignState>.Fail("release_executor_required");
                        a = a with { Bonds = (a.Bonds ?? []).Select(b => b.Id == ending.BondId ? b with { Release = false } : b).ToArray() };
                    }
                    a = a with { Instances = a.Instances!.Select(i => i.Id == id ? i with { End = now, Status = InstanceStatus.Ended } : i).ToArray() }; break;
                case AssetAction.RecordConquest:
                    if (!(a.Souls ?? []).Any(s => s.Id == change.SoulId && s.FrederickException) || !(a.Properties ?? []).Any(p => p.Id == change.Property?.Id)
                        || (a.Conquests ?? []).Any(c => c.Id == id)) return Result<CampaignState>.Fail("invalid_conquest");
                    a = a with { Conquests = [.. a.Conquests ?? [], new(id, change.SoulId!, change.Property!.Id, change.Reason!, now)] }; break;
                case AssetAction.ApplyManifestationEffect:
                    var instance = (a.Instances ?? []).FirstOrDefault(i => i.Id == id && i.Status == InstanceStatus.Active);
                    if (instance is null) return Result<CampaignState>.Fail("manifestation_unavailable");
                    var effectDefinition = (a.Catalog?.Manifestations ?? []).FirstOrDefault(d => d.Id == instance.DefinitionId && d.Version == instance.DefinitionVersion);
                    if (effectDefinition is null || !TechniqueOriginRules.MatchesOwnership(a, effectDefinition))
                        return Result<CampaignState>.Fail("manifestation_access_denied");
                    var applied = instance.AppliedEffectOrders ?? [];
                    var nextEffect = instance.Effects.OrderBy(e => e.Order).FirstOrDefault(e => !applied.Contains(e.Order) && ManifestationEffects.Matches(e, instance.ResolutionOutcome));
                    if (nextEffect is null || change.EffectOrder != nextEffect.Order) return Result<CampaignState>.Fail("manifestation_effect_order");
                    if (change.VoxAreaSaves is not null && instance.VoxDamage is not { Area: true } && instance.VoxCondition is not { Area: true }
                        || change.VoxAreaHealingTargets is not null && instance.VoxHealing is not { Area: true })
                        return Result<CampaignState>.Fail("invalid_vox_area_resolution");
                    VoxAreaExclusion[] exclusions = [];
                    if (instance.VoxDamage is { Area: true } || instance.VoxCondition is { Area: true } || instance.VoxHealing is { Area: true })
                    {
                        var areaGeometry = VoxTargetingRules.AreaExclusions(state, instance);
                        if (!areaGeometry.IsSuccess) return Result<CampaignState>.Fail(areaGeometry.Error!);
                        exclusions = areaGeometry.Value!;
                    }
                    else if (instance.VoxHealing is not null || instance.VoxDamage is not null || instance.VoxIntegrity is not null || instance.VoxCondition is not null)
                    {
                        var geometry = VoxTargetingRules.ValidateInstance(state, instance);
                        if (!geometry.IsSuccess) return Result<CampaignState>.Fail(geometry.Error!);
                    }
                    if (instance.VoxDamage is not null && instance.VoxCondition is not null)
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_composite_resolution");
                        var composite = VoxCompositeRules.Resolve(state, commandId, instance, change);
                        if (!composite.IsSuccess) return composite;
                        state = composite.Value!; a = state.Assets!;
                        break;
                    }
                    if (instance.VoxCondition is { Area: true })
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_area_condition_resolution");
                        var conditionArea = VoxConditionRules.ResolveArea(state, commandId, instance, nextEffect, change, exclusions);
                        if (!conditionArea.IsSuccess) return Result<CampaignState>.Fail(conditionArea.Error!);
                        var candidate = conditionArea.Value!;
                        state = candidate.State;
                        a = state.Assets!;
                        var current = a.Instances!.Single(i => i.Id == instance.Id);
                        a = a with { Instances = Upsert(a.Instances, current with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxAreaConditionResults = candidate.Receipts, VoxAreaExclusions = exclusions }, i => i.Id) };
                        break;
                    }
                    if (instance.VoxHealing is { Area: true })
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_area_healing_resolution");
                        var healingArea = VoxHealingRules.ResolveArea(state, commandId, instance, nextEffect, change, exclusions);
                        if (!healingArea.IsSuccess) return Result<CampaignState>.Fail(healingArea.Error!);
                        var candidate = healingArea.Value!;
                        state = candidate.State;
                        a = state.Assets!;
                        a = a with { Instances = Upsert(a.Instances, instance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxAreaHealingResults = candidate.Receipts, VoxAreaExclusions = exclusions }, i => i.Id) };
                        break;
                    }
                    if (instance.VoxCondition is not null)
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_condition_resolution");
                        var conditionResult = VoxConditionRules.Resolve(state, commandId, instance, nextEffect, change);
                        if (!conditionResult.IsSuccess) return Result<CampaignState>.Fail(conditionResult.Error!);
                        var conditionCandidate = conditionResult.Value!;
                        state = conditionCandidate.State;
                        a = state.Assets!;
                        var currentInstance = a.Instances!.Single(i => i.Id == instance.Id);
                        a = a with { Instances = Upsert(a.Instances, currentInstance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxConditionResult = conditionCandidate.Receipt }, i => i.Id) };
                        break;
                    }
                    if (instance.VoxIntegrity is not null)
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_integrity_resolution");
                        var integrityResult = VoxIntegrityRules.Resolve(state, commandId, instance, nextEffect, change);
                        if (!integrityResult.IsSuccess) return Result<CampaignState>.Fail(integrityResult.Error!);
                        var integrityCandidate = integrityResult.Value!;
                        state = integrityCandidate.State;
                        a = state.Assets!;
                        a = a with { Instances = Upsert(a.Instances, instance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxIntegrityResult = integrityCandidate.Receipt }, i => i.Id) };
                        break;
                    }
                    if (instance.VoxDamage is { Area: true })
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_area_resolution");
                        var areaResult = VoxDamageRules.ResolveArea(state, instance, nextEffect, change, exclusions);
                        if (!areaResult.IsSuccess) return Result<CampaignState>.Fail(areaResult.Error!);
                        var areaCandidate = areaResult.Value!;
                        state = areaCandidate.State;
                        a = state.Assets!;
                        a = a with { Instances = Upsert(a.Instances, instance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxAreaDamageResults = areaCandidate.Receipts, VoxAreaExclusions = exclusions }, i => i.Id) };
                        break;
                    }
                    if (instance.VoxDamage is not null)
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_damage_resolution");
                        var damageResult = VoxDamageRules.Resolve(state, instance, nextEffect, change);
                        if (!damageResult.IsSuccess) return Result<CampaignState>.Fail(damageResult.Error!);
                        var damageCandidate = damageResult.Value!;
                        state = damageCandidate.State;
                        a = state.Assets!;
                        a = a with { Instances = Upsert(a.Instances, instance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxDamageResult = damageCandidate.Receipt }, i => i.Id) };
                        break;
                    }
                    if (change.VoxResolutionRoll is not null) return Result<CampaignState>.Fail("invalid_vox_damage_resolution");
                    var healingReceipt = instance.VoxHealingResult;
                    var effectiveEffect = nextEffect;
                    decimal? hpBefore = null;
                    if (nextEffect.VoxDice is not null)
                    {
                        if (resolvedImpact is not null) return Result<CampaignState>.Fail("invalid_vox_healing_resolution");
                        var safeHealingWindow = instance.VoxReaction is null
                            ? TableRules.SafeBoundary(state, instance.Id) : VoxReactionRules.HealingWindowOpen(state, instance);
                        if (state.Table?.Paused == true || !safeHealingWindow
                            || !(state.Assets?.Scopes ?? []).Any(scope => scope.Id == instance.ActivationTrace?.ScopeId && scope.End is null))
                            return Result<CampaignState>.Fail("vox_healing_window_closed");
                        var magnitude = VoxHealingRules.Magnitude(instance, nextEffect, change);
                        if (!magnitude.IsSuccess) return Result<CampaignState>.Fail(magnitude.Error!);
                        hpBefore = state.Characters.SingleOrDefault(c => c.Id == change.CharacterId)?.Sheet?.CurrentHp;
                        if (hpBefore is null) return Result<CampaignState>.Fail("health_not_recorded");
                        effectiveEffect = nextEffect with { Amount = magnitude.Value, VoxDice = null };
                    }
                    else if (change.VoxRolls is not null) return Result<CampaignState>.Fail("invalid_vox_healing_resolution");
                    var consequences = resolvedImpact is null
                        ? ManifestationEffects.Apply(state, commandId, instance, effectiveEffect, change)
                        : ManifestationEffects.ApplyResolvedDamage(state, instance, effectiveEffect, change, resolvedImpact, nature);
                    if (!consequences.IsSuccess) return consequences;
                    state = consequences.Value!; a = state.Assets!;
                    if (hpBefore is { } before)
                    {
                        var hpAfter = state.Characters.Single(c => c.Id == change.CharacterId).Sheet!.CurrentHp!.Value;
                        healingReceipt = new(nextEffect.Order, change.CharacterId!.Value, change.VoxRolls!.ToArray(), effectiveEffect.Amount!.Value, hpAfter - before);
                    }
                    a = a with { Instances = Upsert(a.Instances, instance with { AppliedEffectOrders = [.. applied, nextEffect.Order], VoxHealingResult = healingReceipt }, i => i.Id) }; break;
                default: return Result<CampaignState>.Fail("invalid_asset_command");
            }
            OwnershipTransfer? transfer = change.Action is AssetAction.Retake or AssetAction.AssignTechnique ? new(change.TechniqueId!,
                (original.Assets?.Ownership ?? []).FirstOrDefault(o => o.TechniqueId == change.TechniqueId)?.SoulId, change.SoulId!) : null;
            state = state with { Assets = a with { History = [.. a.History ?? [], new(commandId, recitation is null || change.Action == AssetAction.CastReactiveVox ? change.Action.ToString() : "CastRecitedVox", id, now, change.Reason!, transfer, change.Arbitration)] } };
            if (change.Action == AssetAction.CastOriginalVox)
            {
                var scheduled = VoxOriginalSustainedRules.Attach(state, id);
                if (!scheduled.IsSuccess) return scheduled;
                state = scheduled.Value!;
            }
            var valid = ValidateRelations(state); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            var reconciled = VoxRecitationRules.InterruptInvalid(VoxOriginalPassiveRules.Reconcile(Synchronize(state), commandId), commandId);
            if (change.Action == AssetAction.RecordManifestation && !releaseStep && !impositionStep && recitation is null
                && (reconciled.Assets?.Instances ?? []).Any(i => i.Id == id && i.CasterId == change.CharacterId && i.Status == InstanceStatus.Active
                    && (reconciled.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion && d.Duration.RequiresConcentration == true)))
                reconciled = RacialDeclarationRules.Open(reconciled, change.CharacterId!.Value, commandId, id);
            return Result<CampaignState>.Success(reconciled);
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<CampaignState>.Fail("invalid_asset_reference"); }
    }
}
