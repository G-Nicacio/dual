using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Canonical administrative correction, not a generated replacement sheet. The campaign command
// pipeline supplies the current locked snapshot, handles revision checks, receipts and audit/history.
public static class GenerationAdministrativeEdit
{
    public static Result<SheetState> Prepare(CampaignState state, Guid characterId, SheetChange change, bool gm)
    {
        if (!gm)
            return Fail("forbidden");
        if (string.IsNullOrWhiteSpace(change.Reason) || change.Reason.Length > 1000
            || change != new SheetChange(SheetAction.AdministrativeRebalance, Reason: change.Reason,
                Investments: change.Investments, SkillPoints: change.SkillPoints, MasteryInvestments: change.MasteryInvestments, TalentInvestments: change.TalentInvestments)
            || change.Investments is null && change.SkillPoints is null && change.MasteryInvestments is null && change.TalentInvestments is null)
            return Fail("invalid_administrative_rebalance");
        var character = state.Characters.FirstOrDefault(c => c.Id == characterId);
        if (character?.Sheet is not { } original)
            return Fail("sheet_not_initialized");
        if (state.Access.Any(a => a.CharacterId == characterId && a.Control
            && state.Members.Any(m => m.UserId == a.UserId && m.Role == CampaignRole.Player)))
            return Fail("administrative_rebalance_player_controlled");
        if (!TableRules.SafeBoundary(state) || (state.Encounters ?? []).Any(e => !e.Ended
            && e.Participants.Any(p => p.Profile.CharacterId == characterId)))
            return Fail("administrative_rebalance_unsafe_boundary");
        // Attribute and skill points still have the first supported subset only: they can silently change equipment
        // feasibility, Vox knowledge or exceptional history, and those need a separate adapter.
        if ((change.Investments is not null || change.SkillPoints is not null)
            && (original.RacialIdentity?.Origin != RacialOrigin.Human || SheetRules.Class(original) != CharacterClass.Martial
                || original.AvatarAcquisition is not null || original.Secrets.Access is { FirstEcho: true } or { Avatar: true }
                || original.VoxKnowledge is { } knowledge && (knowledge.Learned.Length != 0 || knowledge.Original is not null)
                || (state.Assets?.Items ?? []).Any(i => i.OwnerCharacterId == characterId)
                || (state.Assets?.Bonds ?? []).Any(b => b.BearerId == characterId && b.End is null)))
            return Fail("administrative_rebalance_unsupported_context");
        // Em qualquer troca: nada enquanto um efeito, uma forma ou um estado excepcional estiver valendo.
        if (original.Resurgence is not null || original.ConventionalAscensionActive == true
            || original.Resources is not { Health: { Frozen: false }, RacialEffects: null, Arsenal: null, Imposition: null, Regeneration: null } || original.CurrentHp is null
            || (original.Resources.Health.MaximumNeutralizations ?? []).Length != 0
            || (original.PropertyOverlays ?? []).Length != 0 || original.Modifiers.Any(m => m.Active && m.Layer == ModifierLayer.Temporary)
            || (state.Assets?.Instances ?? []).Any(i => i.Status == InstanceStatus.Active && (i.CasterId == characterId || i.Targets.Contains(characterId)))
            || (state.Timeline?.Effects ?? []).Any(e => e.CharacterId == characterId))
            return Fail("administrative_rebalance_unsupported_context");
        var definitions = SheetCatalog.AllMasteries(state);
        var initial = SheetRules.Validate(original, definitions);
        if (!initial.IsSuccess)
            return Fail(initial.Error!);
        var investments = change.Investments;
        var skills = change.SkillPoints;
        if (investments is not null && (investments.Length != original.Attributes.Length
            || investments.Any(i => i is null || !Enum.IsDefined(i.Kind) || i.InvestedPoints < 0)
            || investments.Select(i => i.Kind).Distinct().Count() != original.Attributes.Length)
            || skills is not null && (skills.Length != original.Skills.Length
            || skills.Any(s => s is null || !SheetCatalog.Skills.Contains(s.Id) || s.Points is < 0 or > 10)
            || skills.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != original.Skills.Length))
            return Fail("invalid_administrative_rebalance");
        try
        {
            var next = original with
            {
                Attributes = investments is null ? original.Attributes : original.Attributes.Select(a => a with
                {
                    InvestedPoints = investments.Single(i => i.Kind == a.Kind).InvestedPoints
                }).ToArray(),
                Skills = skills is null ? original.Skills : original.Skills.Select(s => s with
                {
                    Points = skills.Single(i => i.Id == s.Id).Points
                }).ToArray()
            };
            if (change.MasteryInvestments is { } ranks)
            {
                var trained = Masteries(next, ranks, definitions);
                if (!trained.IsSuccess)
                    return trained;
                next = trained.Value!;
            }
            if (change.TalentInvestments is { } chosen)
            {
                var learned = Talents(state, next, chosen);
                if (!learned.IsSuccess)
                    return learned;
                next = learned.Value!;
            }
            // Preserve expenditure, even on a legacy/pending sheet. Do not allocate new points,
            // reset the existing allocation lock or touch the other two budgets.
            // Talento tem preço inteiro: a sobra que não compra nada volta para o orçamento e a ficha avisa que há pontos a gastar.
            var (before, after) = (SheetRules.Spent(original), SheetRules.Spent(next));
            if (after with { Talents = before.Talents } != before || after.Talents > before.Talents)
                return Fail("administrative_rebalance_spend_changed");
            if (after.Talents < before.Talents)
                next = next with { AllocationPending = true };
            if (next.Attributes.SequenceEqual(original.Attributes) && next.Skills.SequenceEqual(original.Skills) && next.Talents.SequenceEqual(original.Talents)
                && next.Masteries.SequenceEqual(original.Masteries))
                return Fail("administrative_rebalance_no_change");
            var reconciled = EnergyRules.Reconcile(original, next, false);
            if (!reconciled.IsSuccess)
                return Fail(reconciled.Error!);
            var sheet = reconciled.Value!;
            var valid = SheetRules.Validate(sheet, definitions);
            return valid.IsSuccess ? Result<SheetState>.Success(sheet) : Fail(valid.Error!);
        }
        catch (OverflowException) { return Fail("numeric_overflow"); }
    }

    // D09-171: só ranks comprados mudam de lugar, um por ponto. Aprendizado, treino, XP e progresso para o próximo posto ficam na família deles.
    private static Result<SheetState> Masteries(SheetState sheet, MasteryInvestment[] ranks, MasteryDefinition[] definitions)
    {
        if (ranks.Any(item => item is null || item.PurchasedPoints is < 0 or > 5) || ranks.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != ranks.Length)
            return Fail("invalid_administrative_rebalance");
        // A lista é completa: família comprada que faltasse nela perderia pontos sem ninguém ver.
        if (sheet.Masteries.Any(item => item.PurchasedPoints > 0 && !RebalanceProvenance.Protected(item) && ranks.All(asked => asked.Id != item.GroupId)))
            return Fail("invalid_administrative_rebalance");
        var next = sheet.Masteries.ToList();
        foreach (var asked in ranks)
        {
            var index = next.FindIndex(item => item.GroupId == asked.Id);
            var current = index < 0 ? new MasteryProgress(asked.Id, 0, 0) : next[index];
            if (asked.PurchasedPoints == current.PurchasedPoints)
                continue;
            if (RebalanceProvenance.Protected(current))
                return Fail("administrative_rebalance_protected");
            var rank = RebalanceProvenance.Learned(current) + asked.PurchasedPoints;
            if (rank > 5 || definitions.All(item => item.Id != asked.Id))
                return Fail("invalid_mastery");
            if (asked.PurchasedPoints > current.PurchasedPoints && (RacialKnowledgeRules.ByMastery(asked.Id) is { } ability && !RacialKnowledgeRules.Knows(sheet, ability)
                || asked.Id == "vox" && RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible))
                return Fail("racial_ability_unknown");
            // No posto 5 não existe progresso a guardar, e a ficha com ele seria inválida: o mestre escolhe outra família em vez de perdê-lo.
            if (rank == 5 && current.LearningPercent > 0)
                return Fail("administrative_rebalance_learning_in_progress");
            var changed = current with { Rank = rank, PurchasedPoints = asked.PurchasedPoints };
            if (index < 0)
                next.Add(changed);
            else
                next[index] = changed;
        }
        next.RemoveAll(item => item is { Rank: 0, PurchasedPoints: 0, Experience: 0, LearningPercent: 0 } && sheet.Masteries.Any(old => old.GroupId == item.GroupId && old.PurchasedPoints > 0));
        // Quem só provava saber a capacidade pelo posto continua sabendo: o que se devolve é ponto, não aprendizado.
        var trained = sheet with { Masteries = [.. next] };
        var forgotten = RacialKnowledgeRules.Known(sheet).Except(RacialKnowledgeRules.Known(trained)).ToArray();
        return Result<SheetState>.Success(forgotten.Length == 0 ? trained : trained with { RacialKnowledge = [.. (sheet.RacialKnowledge ?? []).Concat(forgotten).Order()] });
    }

    // A lista é a dos talentos comprados depois da troca. Concedido, de versão antiga ou de preço que não bate não entra nela e não sai da ficha.
    private static Result<SheetState> Talents(CampaignState state, SheetState sheet, DefinitionPin[] chosen)
    {
        if (chosen.Any(pin => pin is null) || chosen.Select(pin => pin.Id).Distinct(StringComparer.Ordinal).Count() != chosen.Length)
            return Fail("invalid_administrative_rebalance");
        var next = sheet.Talents.Where(item => RebalanceProvenance.Purchased(state, item) is null || chosen.Any(pin => pin.Id == item.DefinitionId)).ToList();
        if (chosen.Any(pin => sheet.Talents.Any(item => item.DefinitionId == pin.Id && (item.Version != pin.Version || RebalanceProvenance.Purchased(state, item) is null))))
            return Fail("administrative_rebalance_protected");
        foreach (var pin in chosen.Where(pin => sheet.Talents.All(item => item.DefinitionId != pin.Id)))
        {
            if ((state.TalentCatalog ?? []).Where(item => item.Id == pin.Id).ToArray() is not [{ } definition] || definition.Version != pin.Version || definition.Cost < 1
                || !SheetCatalog.IsPublishedTalent(definition) || definition.MinimumLevel > sheet.Level || !TalentRequirementRules.AllowsAcquisition(definition, sheet)
                || (definition.Effects ?? []).Any(effect => effect.Kind == TalentEffectKind.AttributeBudgetPotential))
                return Fail("talent_unavailable");
            if (!TalentExecutorRules.Authorized(state, definition))
                return Fail("talent_executor_authorization_required");
            // Entra sem uso disponível: rebalancear não é descanso.
            next.Add(new(definition.Id, definition.Version, definition.Cost, null, definition.MaxUses, definition.MaxUses is null ? null : 0, definition.RestRecharge));
        }
        var known = (state.TalentCatalog ?? []).GroupBy(item => item.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        bool Whole(IEnumerable<TalentAcquisition> all, TalentAcquisition item) => !known.TryGetValue(item.DefinitionId, out var definition) || definition.Prerequisites.All(id => all.Any(other => other.DefinitionId == id));
        // Dependência que já estava quebrada antes não é culpa desta troca.
        if (next.Any(item => !Whole(next, item) && !(sheet.Talents.Contains(item) && !Whole(sheet.Talents, item))))
            return Fail("administrative_rebalance_broken_dependency");
        var changed = sheet with { Talents = [.. next] };
        if (sheet.VoxKnowledge is { Learned.Length: > 0 } vox && (VoxRules.LearningSlots(changed) is not { IsSuccess: true } slots || slots.Value < vox.Learned.Length))
            return Fail("vox_slots_full");
        return Result<SheetState>.Success(changed);
    }

    private static Result<SheetState> Fail(string error) => Result<SheetState>.Fail(error);
}
