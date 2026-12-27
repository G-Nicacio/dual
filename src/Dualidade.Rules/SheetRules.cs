using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SheetRules
{
    // Event/audit version. Generation keeps its historical seed version so a mastery-budget
    // correction cannot perturb attributes, races, skills, perks or unrelated random streams.
    public const string Version = "sheets-4-mastery-budget-n-plus-one";
    public const string GenerationSeedVersion = "sheets-3-milestones";
    public const string MasteryBudgetVersion = "mastery-budget-n-plus-one-v1";
    public static SheetState Create() => new(new(), new(), 1, 0,
        Enum.GetValues<AttributeKind>().Select(a => new AttributeAllocation(a, 10, 10, 0)).ToArray(),
        SheetCatalog.Skills.Select(id => new SkillAllocation(id, 0)).ToArray(), [], [], [], null, null, true, false,
        HistoricalClass: CharacterClass.Martial);
    public static SheetBudget Budget(int level, decimal potential = 1)
    {
        if (level is < 1 or > 10 || potential <= 0) throw new ArgumentOutOfRangeException(nameof(level));
        decimal growth = 1; for (var i = 1; i < level; i++) growth = checked(growth * 1.5m);
        return new(checked((int)Numbers.RoundAway(Numbers.RoundAway(120 * growth) * potential)), 18 + 3 * (level - 1), level + 1, 4 * level);
    }
    // Compatibility ceiling only: the previous approved implementation allowed 3 + 2*(N-1)
    // paid points. This is not the current spendable budget; it rejects only impossible legacy ledgers.
    private static int HistoricalMasteryBudget(int level) => checked(3 + 2 * (level - 1));
    public static long ExperienceToReach(int level) => level is >= 1 and <= 10 ? 1000L * ((1L << (level - 1)) - 1) : throw new ArgumentOutOfRangeException(nameof(level));
    public static decimal Potential(SheetState sheet)
    {
        var effects = sheet.Talents.Where(t => t.BudgetPotential is not null).ToArray();
        if (effects.Length > 1 || effects.Length == 1 && sheet.Secrets.Potential != 1) throw new InvalidOperationException("potential_policy_pending");
        return effects.Length == 0 ? sheet.Secrets.Potential : effects[0].BudgetPotential!.Value;
    }
    public static bool HasSupernaturalAccess(SheetState sheet) => (sheet.ManagedAccess?.Innate ?? sheet.Secrets.Access?.Innate ?? false)
        || (sheet.ManagedAccess?.Relic ?? sheet.Secrets.Access?.Relic ?? false) || sheet.Secrets.Access?.OtherSupernatural == true;
    // Acesso vigente prova a classe Sobrenatural; ausência de acesso não prova o passado de um legado.
    public static CharacterClass? Class(SheetState sheet) => HasSupernaturalAccess(sheet) ? CharacterClass.Supernatural : sheet.HistoricalClass;
    public static SheetState PreserveClass(SheetState sheet) => sheet with { HistoricalClass = Class(sheet) };
    public static int? Cap(SheetState sheet)
    {
        var unlocked = sheet.AvatarAcquisition is not null || sheet.Secrets.Access is { } a && (a.FirstEcho || a.Avatar);
        return Class(sheet) switch
        {
            CharacterClass.Martial => unlocked ? 6 : 4,
            CharacterClass.Supernatural => unlocked ? 10 : 6,
            _ => null
        };
    }
    public static SheetSpent Spent(SheetState sheet) => new(checked(sheet.Attributes.Sum(a => checked(a.NaturalBudgetCost + a.InvestedPoints))),
        sheet.Skills.Sum(s => s.Points), sheet.Masteries.Sum(m => m.PurchasedPoints), sheet.Talents.Sum(t => t.Cost));

    // PurchasedPoints is the persisted evidence of paid mastery investment. Never infer it
    // from Rank: GM grants, natural learning and historical non-unit cost policies break that relation.
    public static Result<AttributeDerived[]> Derive(SheetState sheet)
    {
        try
        {
            var output = new List<AttributeDerived>();
            foreach (var allocation in sheet.Attributes)
            {
                decimal Layer(decimal input, ModifierLayer layer)
                {
                    var mods = sheet.Modifiers.Where(m => m.Active && m.Attribute == allocation.Kind && m.Layer == layer).ToArray();
                    var value = checked(input + mods.Where(m => m.Operation == ModifierOperation.Add).Sum(m => m.Value));
                    foreach (var multiplier in mods.Where(m => m.Operation == ModifierOperation.Multiply)) value = checked(value * multiplier.Value);
                    var overrides = mods.Where(m => m.Operation == ModifierOperation.Override).OrderByDescending(m => m.Priority).ToArray();
                    if (overrides.Length > 1 && overrides[0].Priority == overrides[1].Priority) throw new InvalidOperationException("modifier_conflict_requires_gm");
                    return overrides.Length == 0 ? value : overrides[0].Value;
                }
                var basis = Layer(checked(allocation.NaturalValue + allocation.InvestedPoints), ModifierLayer.Permanent);
                var property = (sheet.PropertyOverlays ?? []).SingleOrDefault(p => p.Binding == (PropertyBinding)((int)allocation.Kind + 1));
                if (property?.Unavailable == true) { output.Add(new(allocation.Kind, 0, 0, 0, false)); continue; }
                if (property?.WrittenValue is { } written) basis = written;
                var passive = (sheet.Resources?.Passive ?? []).Where(a => a.Attribute == allocation.Kind).Sum(a => a.Amount);
                var effective = Layer(checked(basis + passive), ModifierLayer.Temporary);
                if (property?.WrittenValue is { } effectiveWrite) effective = effectiveWrite;
                if (basis <= 0 || effective <= 0) return Result<AttributeDerived[]>.Fail("invalid_attribute_domain");
                output.Add(new(allocation.Kind, basis, effective, Numbers.AttributeModifier(new(effective))));
            }
            return Result<AttributeDerived[]>.Success(output.ToArray());
        }
        catch (OverflowException) { return Result<AttributeDerived[]>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<AttributeDerived[]>.Fail(error.Message); }
    }
    public static decimal HpMaximum(SheetState sheet)
        => checked(NaturalHpMaximum(sheet) + TrwanieMaximumRules.Contribution(sheet));
    public static decimal NaturalHpMaximum(SheetState sheet)
    {
        var derived = Derive(sheet); if (!derived.IsSuccess) throw new ArgumentException(derived.Error);
        return checked(LevelHp(sheet.Level) + 3 * derived.Value!.Single(a => a.Kind == AttributeKind.Constitution).Effective);
    }
    // A parte do HP que vem só do nível.
    public static decimal LevelHp(int level)
    {
        decimal growth = 1; for (var i = 1; i < level; i++) growth *= 1.5m;
        return 2 * Numbers.RoundAway(20 * growth);
    }
    public static Result<bool> Validate(SheetState sheet, MasteryDefinition[]? definitions = null)
    {
        try
        {
            if (sheet.Level is < 1 or > 10 || sheet.Experience < 0 || sheet.Secrets.Potential <= 0
                || sheet.Secrets.EnergyStock < 0 || sheet.CurrentHp < 0 || sheet.CurrentEnergy < 0
                || !SheetDisclosureRules.Valid(sheet.Disclosure)
                || sheet.VoxKnowledge is not null && !VoxRules.ValidKnowledge(sheet.VoxKnowledge)
                || sheet.HistoricalClass is { } historicalClass && !Enum.IsDefined(historicalClass)
                || sheet.Attributes.Length != 6 || sheet.Attributes.Select(a => a.Kind).Distinct().Count() != 6
                || sheet.Attributes.Any(a => !Enum.IsDefined(a.Kind) || a.NaturalValue < 1 || a.NaturalBudgetCost < 0 || a.InvestedPoints < 0)
                || sheet.Skills.Length != SheetCatalog.Skills.Length || sheet.Skills.Select(s => s.Id).Distinct().Count() != sheet.Skills.Length
                || sheet.Skills.Any(s => !SheetCatalog.Skills.Contains(s.Id) || s.Points is < 0 or > 10)
                || sheet.Masteries.Select(m => m.GroupId).Distinct().Count() != sheet.Masteries.Length
                || sheet.Masteries.Any(m => (!(definitions ?? SheetCatalog.Masteries).Any(d => d.Id == m.GroupId) && !VoxOriginalRules.OwnMastery(sheet, m.GroupId)) || m.Rank is < 0 or > 5 || m.Experience < 0 || m.PurchasedPoints < 0
                    || !MasteryLearningPercentageAdvance.IsValid(new(m.Rank, m.LearningPercent)))
                || sheet.Talents.Select(t => t.DefinitionId).Distinct().Count() != sheet.Talents.Length
                || sheet.Talents.Any(t => t.Cost < 1 || string.IsNullOrWhiteSpace(t.DefinitionId) || string.IsNullOrWhiteSpace(t.Version)
                    || t.BudgetPotential <= 0 || t.MaxUses < 1 || t.RemainingUses < 0 || t.RemainingUses > t.MaxUses)
                || sheet.Modifiers.Length > 200 || sheet.Modifiers.Select(m => m.Id).Distinct().Count() != sheet.Modifiers.Length
                || sheet.Modifiers.Any(m => string.IsNullOrWhiteSpace(m.Id) || !Enum.IsDefined(m.Attribute) || !Enum.IsDefined(m.Layer) || !Enum.IsDefined(m.Operation)))
                return Result<bool>.Fail("invalid_sheet");
            if (sheet.Profile.Age < 0 || sheet.Profile.HeightMetres <= 0 || sheet.Profile.WeightKg < 0
                || sheet.Profile.Portrait.Length > 2000 || sheet.Profile.Biography.Length > 10000 || sheet.Profile.Titles.Length > 1000
                || sheet.Profile.ApparentRace.Length > 200) return Result<bool>.Fail("invalid_profile");
            if (sheet.Profile.Portrait.Length > 0 && (!Uri.TryCreate(sheet.Profile.Portrait, UriKind.Absolute, out var uri) || uri.Scheme != "https")) return Result<bool>.Fail("invalid_portrait");
            var budget = Budget(sheet.Level, Potential(sheet)); var spent = Spent(sheet);
            // Only a historically possible PurchasedPoints ledger may exceed the new N+1 budget.
            // The previous implementation capped paid mastery points at 3 + 2*(N-1); retain that
            // ceiling solely as a compatibility sanity bound, not as a current spendable budget.
            if (spent.Attributes > budget.Attributes || spent.Skills > budget.Skills || spent.Talents > budget.Talents
                || spent.Masteries > HistoricalMasteryBudget(sheet.Level))
                return Result<bool>.Fail("budget_exceeded");
            var derived = Derive(sheet); if (!derived.IsSuccess) return Result<bool>.Fail(derived.Error!);
            if (sheet.Resources?.Health?.Frozen != true && sheet.CurrentHp > HpMaximum(sheet)) return Result<bool>.Fail("resource_reconciliation_required");
            var identity = RacialIdentityRules.Validate(sheet.RacialIdentity); if (!identity.IsSuccess) return identity;
            if (!RacialKnowledgeRules.Valid(sheet)) return Result<bool>.Fail("invalid_racial_knowledge");
            var acceptance = AcceptanceCapacityRules.Validate(sheet); if (!acceptance.IsSuccess) return acceptance;
            var avatar = AvatarAcquisitionRules.Validate(sheet); if (!avatar.IsSuccess) return avatar;
            if (!SurvivalRules.Valid(sheet.Survival)) return Result<bool>.Fail("invalid_survival_policy");
            var immortal = ImmortalityRules.Validate(sheet); if (!immortal.IsSuccess) return immortal;
            var ascension = AscensionBudgetRules.Validate(sheet); if (!ascension.IsSuccess) return ascension;
            var resurgence = RacialResurgenceRules.Validate(sheet); if (!resurgence.IsSuccess) return resurgence;
            var resources = EnergyRules.Validate(sheet); if (!resources.IsSuccess) return resources;
            return Result<bool>.Success(true);
        }
        catch (OverflowException) { return Result<bool>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<bool>.Fail(error.Message); }
    }
    public static bool CanEnterEncounter(SheetState sheet) => !sheet.AllocationPending || !string.IsNullOrWhiteSpace(sheet.PendingEncounterOverride);
    public static SheetView Project(SheetState sheet, bool gm, decimal time = 0, CampaignState? campaign = null)
    {
        var pending = new List<string> { "talent_catalog_import_pending", "mastery_experience_curve_P14" };
        if (gm && Class(sheet) is null) pending.Add("historical_class_resolution_required");
        return new(sheet.Profile with { WeightKg = PropertyRules.EffectiveWeight(sheet) }, sheet.Level, Budget(sheet.Level, Potential(sheet)), Spent(sheet), Derive(sheet).Value!,
            sheet.Skills, gm ? sheet.Masteries : sheet.Masteries.Where(m => !VoxOriginalRules.OwnMastery(sheet, m.GroupId)).ToArray(), sheet.Talents, HpMaximum(sheet), sheet.CurrentHp, sheet.CurrentEnergy,
            sheet.AllocationPending, sheet.AllocationLocked, CanEnterEncounter(sheet), pending.ToArray(), sheet.History ?? [],
            sheet.Attributes.Select(a => new AttributeInvestment(a.Kind, a.InvestedPoints)).ToArray(),
            gm ? new(sheet.Secrets, sheet.Attributes, sheet.Modifiers, Class(sheet), Cap(sheet), Class(sheet) is null, sheet.Experience, sheet.RacialIdentity, sheet.AvatarAcquisition, sheet.AscensionUsage, sheet.ConventionalAscensionActive, sheet.AscensionRound, sheet.AcceptanceCapacities, sheet.AssimilationHistory, sheet.Resurgence, sheet.Disclosure, sheet.Immortality, sheet.Survival, RacialKnowledge: RacialKnowledgeRules.Known(sheet) is { Length: > 0 } known ? known : null) : null, sheet.Resources is not null ? EnergyRules.Project(campaign, sheet, gm, time) : null, SheetDisclosureRules.Project(sheet), VoxLearningRules.Project(sheet, gm, campaign), campaign is null ? null : ReviewedStarterTalents.SkillBonuses(campaign, sheet),
            campaign is null ? null : ReviewedStarterTalents.ContextualBonuses(campaign, sheet));
    }
    public static Result<SheetState> Change(SheetState original, SheetChange change, bool gm, TalentDefinition[] talents, int[]? masteryCosts, MasteryDefinition[]? definitions = null)
    {
        if (!Enum.IsDefined(change.Action)) return Result<SheetState>.Fail("invalid_command");
        if (VoxLearningRules.IsAction(change.Action) || change.VoxDefinition is not null)
            return Result<SheetState>.Fail(gm ? "vox_campaign_context_required" : "forbidden");
        if (change.Attributes?.Any(a => a is null) == true || change.Skills?.Any(s => s is null) == true || change.Investments?.Any(a => a is null) == true
            || change.SkillPoints?.Any(s => s is null) == true || change.RelevantMasteries?.Any(string.IsNullOrWhiteSpace) == true) return Result<SheetState>.Fail("invalid_command");
        if (change.Reason?.Length > 1000 || change.Secrets is { } secret && (secret.RealRace is null || secret.Nature is null || secret.Threat is null || secret.AvatarAspect is null
            || secret.RealRace.Length > 200 || secret.Nature.Length > 200 || secret.Threat.Length > 100 || secret.AvatarAspect.Length > 200 || secret.Motivations?.Length > 2000)) return Result<SheetState>.Fail("invalid_sheet");
        if (change.Profile is { } profile && (profile.Titles is null || profile.Portrait is null || profile.Biography is null || profile.ApparentRace is null)) return Result<SheetState>.Fail("invalid_profile");
        if (!gm && change.Action is not (SheetAction.Allocate or SheetAction.BuyMastery or SheetAction.AcquireTalent or SheetAction.FinishAllocation))
            return Result<SheetState>.Fail("forbidden");
        if (!gm && (change.Secrets is not null || change.Profile is not null || change.Modifier is not null || change.ModifierId is not null
            || change.CurrentHp is not null || change.CurrentEnergy is not null || change.LevelExperience != 0 || change.MasteryExperience != 0
            || change.RelevantMasteries is not null || change.Locked || change.Reason is not null || change.HistoricalClass is not null)) return Result<SheetState>.Fail("forbidden");
        if (change.LevelExperience != 0) return Result<SheetState>.Fail("general_experience_retired");
        if (change.MasteryExperience != 0) return Result<SheetState>.Fail("mastery_experience_retired");
        if (change.Disclosure is not null && change.Action != SheetAction.SetDisclosure)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.SetDisclosure)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.Disclosure is not { } disclosure || !SheetDisclosureRules.Valid(disclosure)
                || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.SetDisclosure, Reason: change.Reason, Disclosure: disclosure))
                return Result<SheetState>.Fail("invalid_sheet_disclosure");
            // Permitir ocultar informações mesmo que uma ficha legada tenha pendências mecânicas.
            return Result<SheetState>.Success(original with { Disclosure = disclosure });
        }
        if (change.Survival is not null && change.Action != SheetAction.SetSurvival)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.SetSurvival)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            // Sem política, a ficha volta à leitura automática.
            if (!SurvivalRules.Valid(change.Survival) || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.SetSurvival, Reason: change.Reason, Survival: change.Survival))
                return Result<SheetState>.Fail("invalid_survival_policy");
            return Result<SheetState>.Success(original with { Survival = change.Survival });
        }
        if (change.RacialKnowledge is not null && change.Action != SheetAction.RecordRacialKnowledge)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.RecordRacialKnowledge)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.RacialKnowledge is null || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.RecordRacialKnowledge, Reason: change.Reason, RacialKnowledge: change.RacialKnowledge))
                return Result<SheetState>.Fail("invalid_racial_knowledge");
            // A lista inteira de cada vez. Vazia apaga o registro.
            var recorded = original with { RacialKnowledge = change.RacialKnowledge.Length == 0 ? null : [.. change.RacialKnowledge.Order()] };
            return RacialKnowledgeRules.Valid(recorded) ? Result<SheetState>.Success(recorded) : Result<SheetState>.Fail("invalid_racial_knowledge");
        }
        if (change.HistoricalClass is { } requestedClass && (!Enum.IsDefined(requestedClass) || change.Action != SheetAction.Configure)) return Result<SheetState>.Fail("invalid_historical_class");
        if (change.AvatarMoment is not null || change.Action == SheetAction.AcquireAvatar)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if ((change.TargetHybridStage is not null || change.AcceptanceCapacities is not null) && change.Action != SheetAction.AdvanceHybridStage)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.AdvanceHybridStage)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.TargetHybridStage is null || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.AdvanceHybridStage, Reason: change.Reason, TargetHybridStage: change.TargetHybridStage, AcceptanceCapacities: change.AcceptanceCapacities))
                return Result<SheetState>.Fail("invalid_hybrid_stage_change");
            return RacialIdentityRules.PrepareStageAdvance(original, change.TargetHybridStage.Value, definitions, change.AcceptanceCapacities);
        }
        if (change.AscensionUsage is not null && change.Action != SheetAction.RecordAscensionUsage)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.RecordInactiveAscension)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.RecordInactiveAscension, Reason: change.Reason))
                return Result<SheetState>.Fail("invalid_ascension_form_record");
            if (original.ConventionalAscensionActive is not null || original.AscensionRound is not null)
                return Result<SheetState>.Fail("ascension_form_already_recorded");
            var before = Validate(original, definitions);
            if (!before.IsSuccess) return Result<SheetState>.Fail(before.Error!);
            var candidate = original with { ConventionalAscensionActive = false };
            var validation = Validate(candidate, definitions);
            return validation.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(validation.Error!);
        }
        if (change.Action == SheetAction.RecordAscensionUsage)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.AscensionUsage is null || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.RecordAscensionUsage, Reason: change.Reason, AscensionUsage: change.AscensionUsage))
                return Result<SheetState>.Fail("invalid_ascension_usage_record");
            if (original.AscensionUsage is not null) return Result<SheetState>.Fail("ascension_usage_already_recorded");
            var candidate = original with { AscensionUsage = change.AscensionUsage };
            var validation = Validate(candidate, definitions);
            return validation.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(validation.Error!);
        }
        if (change.Action == SheetAction.RecordRacialIdentity)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.RacialIdentity is null || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.RecordRacialIdentity, Reason: change.Reason, RacialIdentity: change.RacialIdentity))
                return Result<SheetState>.Fail("invalid_racial_identity_record");
            if (original.RacialIdentity is not null) return Result<SheetState>.Fail("racial_identity_already_recorded");
            var candidate = original with { RacialIdentity = change.RacialIdentity };
            var validation = Validate(candidate, definitions);
            return validation.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(validation.Error!);
        }
        if (change.RacialIdentity is not null) return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        var sheet = PreserveClass(original);
        if (!gm && VoxOriginalRules.OwnMastery(original, change.MasteryId))
            return Result<SheetState>.Fail("invalid_mastery");
        var masteryDefinitions = VoxOriginalRules.WithMastery(original, definitions ?? SheetCatalog.Masteries);
        try
        {
            switch (change.Action)
            {
                case SheetAction.EditProfile: sheet = sheet with { Profile = change.Profile ?? sheet.Profile }; break;
                case SheetAction.Configure:
                    if (change.Secrets is null || string.IsNullOrWhiteSpace(change.Reason)) return Result<SheetState>.Fail("reason_required");
                    if ((sheet.Secrets.Access?.Avatar == true) != (change.Secrets.Access?.Avatar == true))
                        return Result<SheetState>.Fail(sheet.Secrets.Access?.Avatar == true ? "avatar_cannot_be_revoked" : "avatar_requires_acquisition");
                    if (change.HistoricalClass == CharacterClass.Martial && Class(sheet) == CharacterClass.Supernatural) return Result<SheetState>.Fail("historical_class_cannot_regress");
                    if (change.Attributes is not null && change.Attributes.Any(a => !sheet.Attributes.Any(old => old.Kind == a.Kind && old.InvestedPoints == a.InvestedPoints))) return Result<SheetState>.Fail("invalid_allocation");
                    if (change.Skills is not null && change.Skills.Any(s => !sheet.Skills.Any(old => old.Id == s.Id && old.Points == s.Points))) return Result<SheetState>.Fail("invalid_allocation");
                    sheet = PreserveClass(sheet with
                    {
                        Secrets = change.Secrets,
                        Attributes = change.Attributes ?? sheet.Attributes,
                        Skills = change.Skills ?? sheet.Skills,
                        HistoricalClass = change.HistoricalClass ?? sheet.HistoricalClass
                    }); break;
                case SheetAction.Allocate:
                    if (sheet.AllocationLocked) return Result<SheetState>.Fail("allocation_locked");
                    if (change.Investments is not null)
                    {
                        if (change.Attributes is not null || change.Investments.Length != 6 || change.Investments.Select(a => a.Kind).Distinct().Count() != 6
                            || change.Investments.Any(a => !Enum.IsDefined(a.Kind))) return Result<SheetState>.Fail("invalid_allocation");
                        change = change with { Attributes = sheet.Attributes.Select(a => a with { InvestedPoints = change.Investments.Single(i => i.Kind == a.Kind).InvestedPoints }).ToArray() };
                    }
                    if (change.SkillPoints is not null)
                    {
                        if (change.Skills is not null || change.SkillPoints.Length != SheetCatalog.Skills.Length || change.SkillPoints.Select(s => s.Id).Distinct().Count() != SheetCatalog.Skills.Length
                            || change.SkillPoints.Any(s => !SheetCatalog.Skills.Contains(s.Id))) return Result<SheetState>.Fail("invalid_allocation");
                        change = change with { Skills = sheet.Skills.Select(s => s with { Points = change.SkillPoints.Single(i => i.Id == s.Id).Points }).ToArray() };
                    }
                    if (change.Attributes is not null)
                    {
                        if (change.Attributes.Any(a => !sheet.Attributes.Any(old => old.Kind == a.Kind && old.NaturalValue == a.NaturalValue && old.NaturalBudgetCost == a.NaturalBudgetCost && a.InvestedPoints >= old.InvestedPoints)))
                            return Result<SheetState>.Fail("invalid_allocation");
                        sheet = sheet with { Attributes = change.Attributes };
                    }
                    if (change.Skills is not null)
                    {
                        if (change.Skills.Any(s => !sheet.Skills.Any(old => old.Id == s.Id && old.ExternalBonus == s.ExternalBonus && s.Points >= old.Points))) return Result<SheetState>.Fail("invalid_allocation");
                        sheet = sheet with { Skills = change.Skills };
                    }
                    break;
                case SheetAction.AddModifier:
                    if (change.Modifier is null || string.IsNullOrWhiteSpace(change.Reason) || sheet.Modifiers.Any(m => m.Id == change.Modifier.Id)
                        // Estes dois prefixos são refeitos a cada comando: um modificador do mestre com eles sumiria sozinho.
                        || change.Modifier.Id is { } id && (id.StartsWith(CyberneticsRules.ModifierPrefix, StringComparison.Ordinal) || id.StartsWith(EquipmentAttributeRules.ModifierPrefix, StringComparison.Ordinal))) return Result<SheetState>.Fail("invalid_modifier");
                    sheet = sheet with { Modifiers = [.. sheet.Modifiers, change.Modifier] }; break;
                case SheetAction.ExpireModifier:
                    if (!sheet.Modifiers.Any(m => m.Id == change.ModifierId)) return Result<SheetState>.Fail("invalid_modifier");
                    sheet = sheet with { Modifiers = sheet.Modifiers.Select(m => m.Id == change.ModifierId ? m with { Active = false } : m).ToArray() }; break;
                case SheetAction.GrantExperience:
                    // Integer XP is archived and percentage awards only open with the combat integration (gate F).
                    return Result<SheetState>.Fail("mastery_learning_pending");
                case SheetAction.AdvanceLevel:
                    if (string.IsNullOrWhiteSpace(change.Reason)) return Result<SheetState>.Fail("reason_required");
                    if (Class(sheet) is null) return Result<SheetState>.Fail("historical_class_resolution_required");
                    if (sheet.Level >= Cap(sheet)) return Result<SheetState>.Fail("level_cap_reached");
                    sheet = sheet with { Level = checked(sheet.Level + 1), AllocationPending = true, PendingEncounterOverride = null };
                    break;
                case SheetAction.BuyMastery:
                    if (sheet.AllocationLocked) return Result<SheetState>.Fail("allocation_locked");
                    if (masteryCosts is null) return Result<SheetState>.Fail("mastery_cost_policy_pending");
                    if (masteryCosts.Length != 6 || masteryCosts[0] != 0 || masteryCosts.Skip(1).Any(c => c < 1)) return Result<SheetState>.Fail("invalid_mastery_policy");
                    if (!masteryDefinitions.Any(m => m.Id == change.MasteryId)) return Result<SheetState>.Fail("invalid_mastery");
                    // Ponto de maestria aprofunda uma capacidade racial que a pessoa já conhece; não a ensina.
                    if (RacialKnowledgeRules.ByMastery(change.MasteryId) is { } ability && !RacialKnowledgeRules.Knows(sheet, ability)) return Result<SheetState>.Fail("racial_ability_unknown");
                    var previous = sheet.Masteries.FirstOrDefault(m => m.GroupId == change.MasteryId) ?? new(change.MasteryId!, 0, 0);
                    if (change.Rank <= previous.Rank || change.Rank > 5) return Result<SheetState>.Fail("invalid_mastery");
                    var masterySpent = Spent(sheet).Masteries;
                    var masteryBudget = Budget(sheet.Level, Potential(sheet)).Masteries;
                    if (masterySpent > masteryBudget)
                        return Result<SheetState>.Fail("budget_exceeded");
                    // The author-approved current rule is one point per purchased rank. Historical
                    // campaign vectors remain stored unchanged, but cannot price new purchases.
                    // The GM must explicitly adopt [0,1,1,1,1,1] before another purchase is allowed.
                    if (masteryCosts.Skip(1).Any(c => c != 1))
                        return Result<SheetState>.Fail("mastery_cost_policy_incompatible");
                    var cost = masteryCosts.Skip(previous.Rank + 1).Take(change.Rank - previous.Rank).Sum();
                    if (cost > masteryBudget - masterySpent)
                        return Result<SheetState>.Fail("budget_exceeded");
                    sheet = sheet with { Masteries = [.. sheet.Masteries.Where(m => m.GroupId != previous.GroupId), previous with { Rank = change.Rank, LearningPercent = 0, PurchasedPoints = checked(previous.PurchasedPoints + cost) }] }; break;
                case SheetAction.GrantMastery:
                    if (!masteryDefinitions.Any(m => m.Id == change.MasteryId) || change.Rank is < 0 or > 5 || string.IsNullOrWhiteSpace(change.Reason)) return Result<SheetState>.Fail("invalid_mastery");
                    var mastery = sheet.Masteries.FirstOrDefault(m => m.GroupId == change.MasteryId) ?? new(change.MasteryId!, 0, 0);
                    if (change.Rank <= mastery.Rank) return Result<SheetState>.Fail("invalid_mastery");
                    sheet = sheet with { Masteries = [.. sheet.Masteries.Where(m => m.GroupId != mastery.GroupId), mastery with { Rank = change.Rank, LearningPercent = 0 }] }; break;
                case SheetAction.AcquireTalent:
                    if (sheet.AllocationLocked) return Result<SheetState>.Fail("allocation_locked");
                    var node = talents.FirstOrDefault(t => t.Id == change.TalentId && SheetCatalog.IsPublishedTalent(t));
                    if (node is null || node.MinimumLevel > sheet.Level || !TalentRequirementRules.AllowsAcquisition(node, sheet) || node.Prerequisites.Any(id => !sheet.Talents.Any(a => a.DefinitionId == id)) || sheet.Talents.Any(t => t.DefinitionId == node.Id)) return Result<SheetState>.Fail("talent_unavailable");
                    sheet = sheet with
                    {
                        Talents = [.. sheet.Talents, new(node.Id, node.Version, node.Cost,
                        node.Effects?.SingleOrDefault(e => e.Kind == TalentEffectKind.AttributeBudgetPotential)?.Value, node.MaxUses, node.MaxUses, node.RestRecharge)]
                    }; break;
                case SheetAction.FinishAllocation:
                    if (sheet.AllocationLocked) return Result<SheetState>.Fail("allocation_locked");
                    var budget = Budget(sheet.Level, Potential(sheet)); var spent = Spent(sheet);
                    // Spent.Masteries is the sum of persisted PurchasedPoints, never Rank.
                    // Historical overspend satisfies allocation without refunding or rewriting it.
                    var masteryComplete = spent.Masteries >= budget.Masteries;
                    if (spent.Attributes != budget.Attributes || spent.Skills != budget.Skills
                        || !masteryComplete || spent.Talents != budget.Talents)
                        return Result<SheetState>.Fail("allocation_incomplete");
                    sheet = sheet with { AllocationPending = false, PendingEncounterOverride = null }; break;
                case SheetAction.SetAllocationLock:
                    if (change.Locked && sheet.AllocationPending && string.IsNullOrWhiteSpace(change.Reason)) return Result<SheetState>.Fail("pending_allocation");
                    sheet = sheet with { AllocationLocked = change.Locked, PendingEncounterOverride = change.Locked ? change.Reason : null }; break;
                case SheetAction.SetResourceSnapshot:
                    if (sheet.Resources is not null) return Result<SheetState>.Fail("resource_admin_required");
                    if (string.IsNullOrWhiteSpace(change.Reason)) return Result<SheetState>.Fail("reason_required");
                    sheet = sheet with { CurrentHp = change.CurrentHp, CurrentEnergy = change.CurrentEnergy }; break;
                default: return Result<SheetState>.Fail("invalid_command");
            }
            var temporaryCon = change.Action == SheetAction.AddModifier && change.Modifier is { Attribute: AttributeKind.Constitution, Layer: ModifierLayer.Temporary }
                || change.Action == SheetAction.ExpireModifier && original.Modifiers.Any(m => m.Id == change.ModifierId && m.Attribute == AttributeKind.Constitution && m.Layer == ModifierLayer.Temporary);
            var reconciled = EnergyRules.Reconcile(original, sheet, temporaryCon);
            if (!reconciled.IsSuccess) return Result<SheetState>.Fail(reconciled.Error!);
            sheet = reconciled.Value!;
            var valid = Validate(sheet, masteryDefinitions);
            return valid.IsSuccess ? Result<SheetState>.Success(sheet) : Result<SheetState>.Fail(valid.Error!);
        }
        catch (OverflowException) { return Result<SheetState>.Fail("numeric_overflow"); }
    }
}
