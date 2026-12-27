using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationStarterRequest(long ExpectedDraftRevision, long ExpectedCampaignRevision, GenerationQuickReviewRow[] Review,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ManualEquipmentChoice[]? Equipment = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool AssistedEquipment = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? InitialVox = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? AssistedVoxLimit = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? AssistedVoxPolicy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AcceptanceCapacity[]? InitialAcceptanceCapacities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialNarrativeInnate[]? InitialInnates = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialCandidateRelic[]? InitialRelics = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialProfane[]? InitialProfanes = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationQuickAvatarChoice[]? InitialAvatars = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? AvatarCommand = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationQuickFirstEchoChoice[]? InitialFirstEchoes = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialImmortal[]? InitialImmortals = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? ImmortalCommand = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    EquipmentRarityWeight[]? AssistedRarityWeights = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StarterTalentPreference[]? TalentPreferences = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    LegendaryEquipmentRecipe? LegendaryEquipment = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PriorInjuryRecipe? PriorInjury = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    NarrativeRecipe? Narrative = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? TalentDepth = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? VoxPercent = null,
    // Só com equipamento sorteado: posições que o mestre segurou, por candidato.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    EquipmentLock[]? EquipmentLocks = null,
    // Sistema e implantes sorteados do catálogo da campanha. Não passa pelo equipamento nem pelo dinheiro da ficha.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CandidateCyberRecipe? Cybernetics = null,
    // Sem este pedido, confirmar não compra nada nem mexe em estoque.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StarterPurchaseRecipe? Purchase = null,
    // Pesos do sorteio de aptidões. Sem eles, a ficha nasce sem aptidão registrada e o mestre decide depois.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal[]? AptitudeWeights = null);
public sealed record GenerationStarterTalent(string Id, string Name, string Effect, string Version);
public sealed record GenerationStarterRow(int Slot, string Name, string PrivateDescription, GenerationStarterTalent[] Talents,
    SheetSpent Spent, decimal? Hp, decimal? Energy, PassiveCombatBonuses Bonuses,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationQuickIndividualGenetics? Genetics = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ManualEquipmentPlan? Equipment = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ManualVoxPlan? Vox = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AcceptanceCapacity[]? InitialAcceptanceCapacities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialNarrativeInnate? InitialInnate = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialCandidateRelicPlan? InitialRelic = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialProfanePlan? InitialProfane = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AvatarAcquisition? AvatarAcquisition = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    InitialFirstEchoPlan? InitialFirstEcho = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ImmortalityState? Immortality = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationQuickInitialState? InitialState = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationQuickNaturalGrant[]? InitialNaturals = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? Level = null,
    // Só com preferências: o que foi pedido e a chance real de cada talento neste candidato. Entra no selo junto da linha.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationStarterTalentPlan? TalentPlan = null,
    // Só com porcentagem pedida: em quanto ela deu nesta ficha. Recurso que ficou cheio não aparece.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    GenerationStarterDeficits? InitialDeficits = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    // Só quando a lesão antiga saiu no sorteio deste candidato, registrada ou não.
    PriorInjuryOutcome? PriorInjury = null,
    // Só com a chance autorizada: por que o corpo deste candidato não aceita a marca, mesmo que o evento não tenha saído.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    PriorInjuryProblem? PriorInjuryUnavailable = null,
    // Só com a chance autorizada: a chance real, em porcentagem, de a marca entrar nesta ficha. Conta o corpo dele e as lesões já digitadas.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? PriorInjuryEffective = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    // Só com faixas pedidas. O nome sorteado já é o Name da linha.
    NarrativeBody? Body = null,
    // Só com a receita pedida e a sorte favorável: o conjunto, ou o motivo de este candidato ficar sem.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CandidateCyberOutcome? Cybernetics = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StarterPurchasePlan? Purchase = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    MasteryAptitudeChoice[]? Aptitudes = null);
public sealed record GenerationStarterDeficits(
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Hp,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Energy);
// Suggested diz quais preferências vieram da escolha inteligente, e não do mestre.
public sealed record GenerationStarterTalentPlan(StarterTalentPreference[] Preferences, StarterTalentChance[] Chances,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string[]? Suggested = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? Depth = null,
    // Pares que a escolha inteligente pesou nesta ficha. Vazio diz que a sinergia foi medida e nenhum par mudou nada; ausente, que não foi pedida.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] StarterTalentPair[]? Pairs = null,
    // Só no catálogo inteiro: quantos foram avaliados e por que cada um entrou. Ali não há chance exata a mostrar, e Chances vem vazia.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CatalogTalentReading? Catalog = null);
public sealed record GenerationStarterPreview(Guid DraftId, long DraftRevision, long CampaignRevision, string Seal, GenerationStarterRow[] Candidates);
// Sem Error, este candidato sozinho fecharia com o mesmo pedido.
public sealed record GenerationStarterCheckRow(int Slot,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Error = null);
// Together: os que fecham sozinhos não fecham juntos, e este é o motivo. É do conjunto, então não vai para ninguém em particular.
public sealed record GenerationStarterCheck(long DraftRevision, GenerationStarterCheckRow[] Candidates,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Together = null);
public sealed record GenerationStarterCommit(Guid CommandId, string Seal, GenerationStarterRequest Selection);
public sealed record GenerationStarterScenarioRequest([property: System.Text.Json.Serialization.JsonRequired] string Seal,
    [property: System.Text.Json.Serialization.JsonRequired] GenerationStarterRequest Selection, [property: System.Text.Json.Serialization.JsonRequired] ScenarioInput Scenario);
public sealed record GenerationStarterScenarioRow(int Slot, string Name, ScenarioReport Report);
public sealed record GenerationStarterScenario(string Seal, string Version, ScenarioInput Scenario, GenerationStarterScenarioRow[] Candidates);
public sealed record GenerationStarterInstall(Guid CommandId, long ExpectedRevision);

// Complete, narrow server-owned replay of a saved quick draft; never accepts a sheet or gate from the browser.
public sealed class GenerationStarterConfirmation(IGenerationConfirmationStore store, TimeProvider clock)
{
    private sealed record Prepared(GenerationStarterPreview Preview, SheetState[] Sheets, CandidateAttributes?[] ProfaneAttributes,
        GenerationSheetExplanation.Source[] Sources);
    private static Result<T> Fail<T>(string error) => Result<T>.Fail(error);
    private static string Digest<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    private static GenerationQuickReviewRow Normalize(GenerationQuickReviewRow row) => row with { Name = row.Name ?? "", Description = row.Description ?? "" };

    private static async Task<Result<Prepared>> PrepareLocked(IGenerationConfirmationTransaction tx, Guid campaign, UserIdentity actor,
        Guid draft, GenerationStarterRequest input, CancellationToken ct, IReadOnlySet<int>? only = null)
    {
        var state = tx.State;
        if (!AccessPolicy.IsGameMaster(state, actor.Id)) return Fail<Prepared>("not_found");
        if (input is null || state.Revision != input.ExpectedCampaignRevision || state.Revision == long.MaxValue)
            return Fail<Prepared>("stale_revision");
        if (!TableRules.SafeBoundary(state) || state.Table?.Paused == true || (state.Encounters ?? []).Any(e => e.Started && !e.Ended))
            return Fail<Prepared>("generation_confirmation_unsafe_boundary");
        var doc = await tx.ReadLatest(draft, ct);
        if (doc is null) return Fail<Prepared>("not_found");
        if (!GenerationDraftService.Valid(doc, campaign, draft)) return Fail<Prepared>("generation_draft_integrity_invalid");
        if (doc.Revision != input.ExpectedDraftRevision) return Fail<Prepared>("stale_generation_draft_revision");
        if (doc.CampaignRevision != state.Revision) return Fail<Prepared>("stale_revision");
        if (GenerationQuickDrafts.Decode(doc) is not { } snapshot) return Fail<Prepared>("generation_quick_draft_format_invalid");
        var old = snapshot.Preview;
        if (old.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
            return Fail<Prepared>("generation_quick_draft_mastery_budget_version_invalid");
        if (old.RecipeVersion != GenerationQuickPreview.Version || old.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
            return Fail<Prepared>("generation_quick_draft_version_invalid");
        var immortal = old.ImmortalPlans is not null;
        var echo = old.FirstEchoPlans is not null;
        if (echo && old.Level > 6 && !CatalogTalentPolicies.Active(state))
            return Fail<Prepared>("generation_first_echo_materialization_pending");
        var avatar = old.AvatarPlans is not null;
        if (avatar && old.Level > 6 && !CatalogTalentPolicies.Active(state))
            return Fail<Prepared>("generation_avatar_materialization_pending");
        var profane = old.ProfanePlans is not null;
        var highRelic = old.RelicPlans is not null;
        var pure = QuickOriginRules.NeedsNarrativeInnate(old.OriginPreset);
        if (!QuickOriginRules.CanConfirm(old.OriginPreset) && !pure && !profane && !avatar && !echo && !immortal && !QuickOriginRules.NarrativeUnawareness(old.OriginPreset))
            return Fail<Prepared>("starter_requires_supported_origin");
        if ((profane || avatar || echo || immortal || QuickOriginRules.NarrativeUnawareness(old.OriginPreset)) && input.InitialVox is not null)
            return Fail<Prepared>("generation_vox_access_unavailable");
        if (old.Level < 1 || old.Level > (avatar || echo ? 10 : pure || highRelic || profane || immortal ? 6 : 4)) return Fail<Prepared>("starter_requires_supported_level");
        if (input.Review is null || input.Review.Length != snapshot.Review.Length || input.Review.Any(row => row is null)
            || !input.Review.OrderBy(row => row.Slot).Select(Normalize).SequenceEqual(snapshot.Review.OrderBy(row => row.Slot).Select(Normalize)))
            return Fail<Prepared>("generation_quick_readiness_unsaved_review");
        var selected = snapshot.Review.Where(row => row.Selected && !row.Discarded).OrderBy(row => row.Slot).ToArray();
        if (selected.Length == 0) return Fail<Prepared>("selection_empty");
        // D09-153: a conferência um por um julga só estes. O pedido é lido contra a seleção inteira, como sempre: forma, posições e planos salvos
        // valem para todos. O que é de um candidato (nome, uso anterior, concessão, Relíquia escolhida, nível) só pesa sobre ele.
        var judged = only is null ? selected : [.. selected.Where(row => only.Contains(row.Slot))];
        if (immortal)
        {
            if (input.ImmortalCommand is not { } immortalCommand || immortalCommand == Guid.Empty
                || input.InitialImmortals is not { } confirmedImmortals || confirmedImmortals.Any(choice => !InitialImmortalRules.Valid(choice))
                || !confirmedImmortals.OrderBy(choice => choice.Slot).SequenceEqual(old.ImmortalPlans!
                    .Where(plan => selected.Any(row => row.Slot == plan.Choice.Slot)).Select(plan => plan.Choice).OrderBy(choice => choice.Slot))
                || input.InitialRelics is not null)
                return Fail<Prepared>("generation_immortal_invalid_plan");
        }
        else if (input.InitialImmortals is not null || input.ImmortalCommand is not null)
            return Fail<Prepared>("generation_immortal_invalid_plan");
        if (echo)
        {
            if (input.InitialFirstEchoes is not { } confirmedEchoes
                || confirmedEchoes.Any(choice => choice is null || !InitialFirstEchoRules.Valid(choice.Acquisition))
                || !confirmedEchoes.OrderBy(choice => choice.Acquisition.Slot).SequenceEqual(old.FirstEchoPlans!
                    .Where(plan => selected.Any(row => row.Slot == plan.Choice.Acquisition.Slot)).Select(plan => plan.Choice).OrderBy(choice => choice.Acquisition.Slot))
                || input.InitialRelics is not null)
                return Fail<Prepared>("generation_first_echo_invalid_plan");
        }
        else if (input.InitialFirstEchoes is not null)
            return Fail<Prepared>("generation_first_echo_invalid_plan");
        if (avatar)
        {
            if (input.AvatarCommand is not { } avatarCommand || avatarCommand == Guid.Empty
                || input.InitialAvatars is not { } confirmedAvatars || confirmedAvatars.Any(choice => choice is null || !InitialAvatarRules.Valid(choice.Acquisition))
                || !confirmedAvatars.OrderBy(choice => choice.Acquisition.Slot).SequenceEqual(old.AvatarPlans!
                    .Where(plan => selected.Any(row => row.Slot == plan.Choice.Acquisition.Slot)).Select(plan => plan.Choice).OrderBy(choice => choice.Acquisition.Slot))
                || input.InitialRelics is not null)
                return Fail<Prepared>("generation_avatar_invalid_plan");
        }
        else if (input.InitialAvatars is not null || input.AvatarCommand is not null)
            return Fail<Prepared>("generation_avatar_invalid_plan");
        if (profane)
        {
            if (input.InitialProfanes is not { } confirmedProfanes || confirmedProfanes.Any(choice => !InitialProfaneRules.Valid(choice))
                || !confirmedProfanes.OrderBy(choice => choice.Slot).SequenceEqual(old.ProfanePlans!
                    .Where(plan => selected.Any(row => row.Slot == plan.Choice.Slot)).Select(plan => plan.Choice).OrderBy(choice => choice.Slot)))
                return Fail<Prepared>("generation_profane_invalid_plan");
        }
        else if (input.InitialProfanes is not null) return Fail<Prepared>("generation_profane_invalid_plan");
        if (pure || immortal)
        {
            if (input.InitialInnates is not { } innates || innates.Length != selected.Length
                || innates.Any(choice => choice is null) || !innates.Select(choice => choice.Slot).Order().SequenceEqual(selected.Select(row => row.Slot))
                || innates.Any(choice => judged.Any(row => row.Slot == choice.Slot) && !InitialNarrativeInnateRules.Valid(choice)))
                return Fail<Prepared>("generation_innate_invalid_plan");
            // Only pure demons lack conventional Vox eligibility. Pure goddesses use the existing resolver.
            if (old.OriginPreset == "pure-demon" && input.InitialVox is not null)
                return Fail<Prepared>("generation_vox_access_unavailable");
        }
        else if (input.InitialInnates is not null) return Fail<Prepared>("generation_innate_invalid_plan");
        if (input.InitialRelics is { } relicChoices
            && (!QuickOriginRules.SupportsInitialRelic(old.OriginPreset) || relicChoices.Length == 0 || relicChoices.Length > selected.Length
                || relicChoices.Any(choice => choice is null || !selected.Any(row => row.Slot == choice.Slot))
                || relicChoices.Select(choice => choice.Slot).Distinct().Count() != relicChoices.Length
                || relicChoices.Where(choice => judged.Any(row => row.Slot == choice.Slot)).ToArray() is var own
                    && (own.Any(choice => !InitialCandidateRelicRules.Valid(choice)) || own.Select(choice => choice.RelicId).Distinct(StringComparer.Ordinal).Count() != own.Length)))
            return Fail<Prepared>("generation_relic_invalid_plan");
        if (highRelic && (input.InitialRelics is not { } confirmedRelics
            || !confirmedRelics.OrderBy(choice => choice.Slot).SequenceEqual(old.RelicPlans!
                .Where(plan => selected.Any(row => row.Slot == plan.Choice.Slot)).Select(plan => plan.Choice).OrderBy(choice => choice.Slot))))
            return Fail<Prepared>("generation_relic_invalid_plan");
        // Nome digitado vale como está. Em branco só passa quando há lista para sortear.
        if (judged.Any(row => !(string.IsNullOrWhiteSpace(row.Name) && input.Narrative?.Names is not null) && !NarrativeTraits.ValidName(row.Name)))
            return Fail<Prepared>("generation_confirmation_name_required");
        if (input.Narrative is { } described && NarrativeTraits.Error(described) is { } narrativeError) return Fail<Prepared>(narrativeError);
        var consumed = (await tx.ConfirmedCandidates(draft, ct)).ToHashSet(StringComparer.Ordinal);
        if (judged.Any(row => consumed.Contains($"quick-{row.Slot}"))) return Fail<Prepared>("generation_candidate_already_confirmed");
        var grants = (old.InitialNaturals ?? []).Where(grant => judged.Any(row => row.Slot == grant.Slot)).Select(grant => grant.Id).ToArray();
        if (grants.Length > 0 && (await tx.UsedNaturalGrants(grants, ct)).Length > 0) return Fail<Prepared>("generation_natural_already_used");
        if (input.AssistedEquipment && input.Equipment is not { Length: > 0 }) return Fail<Prepared>("generation_equipment_invalid_plan");
        if (input.AssistedRarityWeights is not null && !input.AssistedEquipment) return Fail<Prepared>("generation_equipment_rarity_weights_invalid");
        if (input.LegendaryEquipment is not null && !input.AssistedEquipment) return Fail<Prepared>("generation_legendary_invalid");
        if (input.EquipmentLocks is { } locks && (!input.AssistedEquipment || !AssistedCandidateEquipment.ValidLocks(locks, input.Equipment!, input.Review.Select(row => row.Slot))))
            return Fail<Prepared>(AssistedCandidateEquipment.InvalidLock);
        if (!CandidateCybernetics.Valid(input.Cybernetics)) return Fail<Prepared>("generation_cyber_invalid");
        if (StarterPurchases.Error(state, input.Purchase) is { } purchaseError) return Fail<Prepared>(purchaseError);
        if (!MasteryAptitudeDraw.ValidWeights(input.AptitudeWeights)) return Fail<Prepared>("generation_aptitude_weights_invalid");
        if (input.PriorInjury is { } asked && !PriorInjury.Valid(asked)) return Fail<Prepared>("generation_prior_injury_invalid");
        if (input.AssistedVoxLimit is not null && (input.AssistedVoxLimit is < 1 or > 28 || input.InitialVox is not { Length: > 0 }))
            return Fail<Prepared>("generation_vox_invalid_plan");
        if (input.VoxPercent is { } chance && (input.InitialVox is not { Length: > 0 } || !ManualCandidateVox.ValidPercent(chance)))
            return Fail<Prepared>(ManualCandidateVox.InvalidPercent);
        if (input.AssistedVoxPolicy is not null && (input.AssistedVoxLimit is null
            || !ManualCandidateVox.ValidPolicy(input.AssistedVoxPolicy)))
            return Fail<Prepared>("generation_vox_invalid_plan");
        // These are explicit narrative choices, not executor grants or fabricated stage transitions.
        if (input.InitialAcceptanceCapacities is { } choices
            && (QuickOriginRules.Resolve(old.OriginPreset)?.Stage is not (HybridStage.Acceptance or HybridStage.Assimilation)
                || immortal && choices.Length > 0 || !AcceptanceCapacityRules.ValidSelection(choices)))
            return Fail<Prepared>("invalid_acceptance_capacities");
        var policies = CatalogTalentPolicies.Policies(state);
        var wholeCatalog = CatalogTalentPolicies.Active(state);
        var highest = judged.Max(row => old.Candidates.Single(candidate => candidate.Slot == row.Slot).Level ?? old.Level);
        if (policies.Length < highest * 4) return Fail<Prepared>("starter_catalog_not_ready");
        StarterTalentPreference[]? preferences = null;
        if (!StarterTalentPreferences.ValidDepth(input.TalentDepth)) return Fail<Prepared>(StarterTalentPreferences.InvalidDepth);
        if (input.TalentPreferences is { } wanted)
        {
            var allowed = CatalogTalentPolicies.CheckPreferences(state, wanted, policies);
            if (!allowed.IsSuccess) return Fail<Prepared>(allowed.Error!);
            preferences = allowed.Value;
        }
        var builds = new Dictionary<int, CandidateMasteries>();
        var recipe = new GenerationQuickRequest(state.Revision, old.Seed, old.Candidates.Length, old.Level, old.Potential,
            old.EnergyStock, old.Variability, old.Specialization, old.Primary, old.Secondary, old.SeedOverrides, old.SkillPriorities, old.MasteryPriorities, old.Genetics, old.OriginPreset,
            old.RelicPlans?.Select(plan => plan.Choice).ToArray(), old.ProfanePlans?.Select(plan => plan.Choice).ToArray(),
            old.AvatarPlans?.Select(plan => plan.Choice).ToArray(),
            old.FirstEchoPlans?.Select(plan => plan.Choice).ToArray(),
            old.ImmortalPlans?.Select(plan => plan.Choice).ToArray(), old.Limits, old.InitialNaturals, old.LevelChoices, old.VariabilityOverrides, old.ExtremeChance, old.Optimization);
        var quick = GenerationQuickPreview.BuildCore(state, actor.Id, recipe, (slot, build) => builds.Add(slot, build), old, consumed, isolateRelicFailures: true);
        if (!quick.IsSuccess) return Fail<Prepared>(quick.Error!);
        if (!GenerationQuickDrafts.SamePreview(old, quick.Value!)) return Fail<Prepared>("generation_quick_draft_content_changed");
        if (quick.Value!.RelicFailures?.FirstOrDefault(failure => judged.Any(row => row.Slot == failure.Slot)) is { } failed)
            return Fail<Prepared>(failed.Error);
        var seed = new GenerationSeed(ulong.Parse(old.Seed, CultureInfo.InvariantCulture), old.AlgorithmVersion,
            SheetRules.GenerationSeedVersion, wholeCatalog ? CatalogTalentPolicies.Version : policies.Any(p => p.Definition.Version == ReviewedStarterTalents.ExtendedContextVersion)
                ? ReviewedStarterTalents.ExtendedContextVersion : policies.Any(p => p.Definition.Version == ReviewedStarterTalents.ContextVersion)
                    ? ReviewedStarterTalents.ContextVersion : policies.Any(p => p.Definition.Version == ReviewedStarterTalents.ExpansionVersion)
                        ? ReviewedStarterTalents.ExpansionVersion : ReviewedStarterTalents.Version, GenerationQuickPreview.Version);
        IReadOnlyDictionary<int, string>? names = null;
        if (input.Narrative?.Names is not null)
        {
            var drawn = NarrativeTraits.Names(input.Narrative, [.. judged.Select(row => (row.Slot, row.Name))], state.Characters.Select(character => character.Name), seed, "starter");
            if (!drawn.IsSuccess) return Fail<Prepared>(drawn.Error!);
            names = drawn.Value;
        }
        var rows = new List<GenerationStarterRow>();
        var sheets = new List<SheetState>();
        var profaneAttributes = new List<CandidateAttributes?>();
        var seals = new List<string>();
        var sources = new List<GenerationSheetExplanation.Source>();
        foreach (var row in judged)
        {
            ct.ThrowIfCancellationRequested();
            if (!builds.TryGetValue(row.Slot, out var mastery)) return Fail<Prepared>("generation_stage_masteries_unavailable");
            var id = $"quick-{row.Slot}";
            var prospectiveRelic = old.RelicPlans?.Single(plan => plan.Choice.Slot == row.Slot);
            var savedProfane = old.ProfanePlans?.Single(plan => plan.Choice.Slot == row.Slot);
            var prospectiveProfane = savedProfane is null ? null : new InitialProfanePlan(savedProfane.Choice, savedProfane.RelicPlan);
            var savedAvatar = old.AvatarPlans?.Single(plan => plan.Choice.Acquisition.Slot == row.Slot);
            var prospectiveAvatar = savedAvatar is null ? null : new InitialAvatarPlan(savedAvatar.Choice.Acquisition,
                mastery.Skills.Attributes.Identity.AvatarEvidence!, savedAvatar.RelicPlan);
            var savedEcho = old.FirstEchoPlans?.Single(plan => plan.Choice.Acquisition.Slot == row.Slot);
            var prospectiveEcho = savedEcho is null ? null : new InitialFirstEchoPlan(savedEcho.Choice.Acquisition, savedEcho.RelicPlan);
            var prospectiveImmortal = old.ImmortalPlans?.Single(plan => plan.Choice.Slot == row.Slot);
            var authority = CatalogTalentPolicies.Resolve(state, mastery, prospectiveRelic, prospectiveProfane, prospectiveAvatar, prospectiveEcho, prospectiveImmortal);
            if (!authority.IsSuccess) return Fail<Prepared>(authority.Error!);
            GenerationStarterTalentPlan? talentPlan = null;
            Result<CandidateTalentRecipe> talentRecipe;
            if (wholeCatalog)
            {
                var drawn = CatalogTalentChoice.Choose(mastery, authority.Value!, preferences ?? [], TalentContext(state, old, input), old.Optimization is { Quality: > 0 } wise
                    ? wise.Recipe(GenerationQuickVariability.ForAttributes(old.Variability, old.VariabilityOverrides)) : null, old.Optimization?.Synergy / 100m, seed, (ulong)row.Slot, input.TalentDepth);
                if (!drawn.IsSuccess) return Fail<Prepared>(drawn.Error!);
                talentRecipe = Result<CandidateTalentRecipe>.Success(drawn.Value!.Recipe);
                talentPlan = new(preferences ?? [], [], Depth: input.TalentDepth, Catalog: drawn.Value.Reading);
            }
            else
            {
                var picks = preferences;
                StarterTalentPreference[] suggested = [];
                StarterTalentPair[]? pairs = null;
                if (old.Optimization is { Quality: > 0 } smart)
                {
                    string[] offered = [.. policies.Select(policy => policy.Definition.Id)];
                    var search = smart.Recipe(GenerationQuickVariability.ForAttributes(old.Variability, old.VariabilityOverrides));
                    var skillWeights = GenerationQuickPreview.SkillWeights(old.SkillPriorities, old.Limits);
                    var advised = ReviewedStarterTalents.Suggest(mastery, offered, preferences ?? [], search, skillWeights);
                    if (!advised.IsSuccess) return Fail<Prepared>(advised.Error!);
                    if (smart.Synergy is { } synergy)
                    {
                        var paired = ReviewedStarterTalents.SuggestPairs(mastery, offered, preferences ?? [], search, skillWeights, synergy / 100m);
                        if (!paired.IsSuccess) return Fail<Prepared>(paired.Error!);
                        pairs = paired.Value!;
                    }
                    suggested = advised.Value!;
                    if (suggested.Length > 0)
                        picks = [.. (preferences ?? []).Concat(suggested).OrderBy(item => item.Id, StringComparer.Ordinal)];
                }
                if (input.TalentDepth is not null || pairs is not null)
                    picks ??= [];
                if (picks is null)
                    talentRecipe = ReviewedStarterTalents.ChooseRecipe(mastery, authority.Value!, seed, (ulong)row.Slot);
                else
                {
                    var drawn = ReviewedStarterTalents.ChoosePreferred(mastery, authority.Value!, picks, seed, (ulong)row.Slot, input.TalentDepth, pairs);
                    if (!drawn.IsSuccess) return Fail<Prepared>(drawn.Error!);
                    talentRecipe = Result<CandidateTalentRecipe>.Success(drawn.Value!.Recipe);
                    // Talento que este candidato não pode ter aparece com chance zero, em vez de sumir da lista.
                    talentPlan = new(picks, policies.Select(policy => policy.Definition.Id).Order(StringComparer.Ordinal)
                        .Select(talentId => new StarterTalentChance(talentId, state.TalentCatalog!.Single(d => d.Id == talentId).Name, drawn.Value!.Chances.GetValueOrDefault(talentId))).ToArray(),
                        suggested.Length == 0 ? null : [.. suggested.Select(item => item.Id).Order(StringComparer.Ordinal)], input.TalentDepth, pairs);
                }
            }
            if (!talentRecipe.IsSuccess) return Fail<Prepared>(talentRecipe.Error!);
            var talent = CandidateTalentGeneration.Build(mastery, talentRecipe.Value!, authority.Value!);
            if (talent.Build is not { } talentBuild) return Fail<Prepared>("starter_talent_budget_unavailable");
            var foundation = CandidateFoundation.Bind(mastery, talentBuild);
            if (!foundation.IsSuccess) return Fail<Prepared>(foundation.Error!);
            var equipment = CandidateEquipmentGeneration.Build(foundation.Value!, new([]),
                new(state, id, "starter-no-equipment", [], [], 2), seed, "starter", (ulong)row.Slot);
            if (!equipment.IsSuccess) return Fail<Prepared>(equipment.Error!);
            var typed = row.InitialState?.Injuries ?? [];
            (string, string)[] known = [.. typed.Select(injury => (injury.Region, injury.Condition))];
            var prior = input.PriorInjury is { } rare ? PriorInjury.Draw(mastery.Skills.Attributes, rare, known,
                GenerationQuickInitialState.MaximumInjuries, seed, "starter", (ulong)row.Slot) : null;
            var injuries = Injuries(row.InitialState, prior);
            var preview = CandidateBuildPreviewRules.Assemble(foundation.Value!, equipment.Value!, new(row.InitialState?.Hp, row.InitialState?.Energy,
                HpShare: row.InitialState?.HpShare, EnergyShare: row.InitialState?.EnergyShare), new([]),
                new(state, id, "starter-no-capabilities", [], []), seed, "starter", (ulong)row.Slot,
                injuries is null ? null : new(id, "g09/initial-state", Injuries: [.. injuries.Select((injury, index) =>
                    new VerifiedInitialInjury(new(GenerationQuickInitialState.InjuryId(index), injury.Region, injury.Condition, injury.Neurological), injury.Source))]));
            if (!preview.IsSuccess) return Fail<Prepared>(preview.Error!);
            // HP 0 é estado moribundo, com regras próprias; um déficit inicial não o cria.
            var resources = preview.Value!.Resources;
            if ((row.InitialState?.Hp is not null || row.InitialState?.HpShare is not null) && resources.CurrentHp <= 0)
                return Fail<Prepared>("initial_hp_deficit_exceeds_maximum");
            static InitialResourceDeficit? Missing(InitialResourceDeficit? typed, InitialResourceShare? share, decimal? missing) =>
                share is null ? typed : missing > 0 ? new(missing.Value, share.Source) : null;
            var deficits = (row.InitialState?.HpShare ?? row.InitialState?.EnergyShare) is null ? null
                : new GenerationStarterDeficits(Missing(row.InitialState!.Hp, row.InitialState.HpShare, resources.HpMaximum - resources.CurrentHp),
                    Missing(row.InitialState.Energy, row.InitialState.EnergyShare, resources.Energy?.Reserve - resources.CurrentEnergy));
            var seal = CandidateReplaySeal.Capture(preview.Value!, campaign, state.Revision, id, state);
            if (!seal.IsSuccess) return Fail<Prepared>(seal.Error!);
            var innate = input.InitialInnates?.Single(choice => choice.Slot == row.Slot);
            var canonical = CandidateCanonicalSheet.Materialize(preview.Value!, state, id, echo ? null : innate, prospectiveRelic, prospectiveProfane, prospectiveAvatar, input.AvatarCommand, prospectiveEcho, prospectiveImmortal, input.ImmortalCommand);
            if (!canonical.IsSuccess) return Fail<Prepared>(canonical.Error!);
            var sheet = canonical.Value!;
            if (input.InitialAcceptanceCapacities is { } capacities)
            {
                sheet = sheet with { AcceptanceCapacities = capacities.ToArray() };
                var valid = SheetRules.Validate(sheet, SheetCatalog.AllMasteries(state));
                if (!valid.IsSuccess) return Fail<Prepared>(valid.Error!);
            }
            NarrativeBody? body = null;
            if (input.Narrative?.Bodies is not null)
            {
                var drawn = NarrativeTraits.Body(input.Narrative, prospectiveImmortal?.Choice.AgeAtAcquisition, seed, "starter", (ulong)row.Slot);
                if (!drawn.IsSuccess) return Fail<Prepared>(drawn.Error!);
                body = drawn.Value!;
                sheet = sheet with { Profile = sheet.Profile with { Age = body.Age ?? sheet.Profile.Age, HeightMetres = body.HeightMetres, WeightKg = body.WeightKg } };
                var valid = SheetRules.Validate(sheet, SheetCatalog.AllMasteries(state));
                if (!valid.IsSuccess) return Fail<Prepared>(valid.Error!);
            }
            InitialCandidateRelicPlan? initialRelic = prospectiveRelic ?? prospectiveAvatar?.RelicPlan ?? prospectiveEcho?.RelicPlan;
            if (!highRelic && input.InitialRelics?.SingleOrDefault(choice => choice.Slot == row.Slot) is { } relicChoice)
            {
                var planned = InitialCandidateRelicRules.Prepare(state.Assets, sheet, relicChoice);
                if (!planned.IsSuccess) return Fail<Prepared>(planned.Error!);
                initialRelic = planned.Value!;
                var beforeAccess = sheet;
                sheet = InitialCandidateRelicRules.WithAccess(sheet);
                var validated = SheetRules.Validate(sheet, SheetCatalog.AllMasteries(state));
                if (!validated.IsSuccess) return Fail<Prepared>(validated.Error!);
                if (SheetRules.Class(sheet) != initialRelic.Class || SheetRules.Cap(sheet) != initialRelic.Cap
                    || sheet.RacialIdentity != beforeAccess.RacialIdentity
                    || sheet.AscensionUsage != beforeAccess.AscensionUsage
                    || sheet.ConventionalAscensionActive != beforeAccess.ConventionalAscensionActive
                    || sheet.AcceptanceCapacities != beforeAccess.AcceptanceCapacities
                    || SheetRules.Spent(sheet) != SheetRules.Spent(beforeAccess)
                    || SheetRules.HpMaximum(sheet) != SheetRules.HpMaximum(beforeAccess)
                    || EnergyRules.Derive(sheet).Value != EnergyRules.Derive(beforeAccess).Value)
                    return Fail<Prepared>("generation_relic_projection_changed");
            }
            ManualEquipmentPlan? loadout = null;
            if (input.Equipment is { Length: > 0 } requestedEquipment)
            {
                // A lista inteira é conferida antes, para uma peça ocasional inválida ser recusada mesmo sem sair no sorteio.
                if (requestedEquipment.Any(choice => choice?.Percent is not null) && (input.AssistedEquipment ? AssistedCandidateEquipment.Error(state, requestedEquipment, input.AssistedRarityWeights, input.LegendaryEquipment)
                    : ManualCandidateEquipment.Check(state, requestedEquipment).Error) is { } invalidPool)
                    return Fail<Prepared>(invalidPool);
                var certain = requestedEquipment.Where(choice => choice?.Percent is null).ToArray();
                var equipped = input.AssistedEquipment && certain.Length > 0
                    ? AssistedCandidateEquipment.Prepare(state, sheet, certain, seed, (ulong)row.Slot, input.AssistedRarityWeights, input.LegendaryEquipment,
                        old.Optimization is { Quality: > 0 } fitted ? AssistedCandidateEquipment.Advise(state, sheet, certain, fitted.Recipe(GenerationQuickVariability.ForAttributes(old.Variability, old.VariabilityOverrides)), ReviewedStarterTalents.Bonuses(state, sheet)) : null, input.EquipmentLocks)
                    : ManualCandidateEquipment.Prepare(state, sheet, certain);
                if (equipped.IsSuccess && certain.Length < requestedEquipment.Length)
                    equipped = ManualCandidateEquipment.AddOccasional(state, sheet, equipped.Value!, [.. requestedEquipment.Where(choice => choice.Percent is not null)], seed, (ulong)row.Slot);
                if (!equipped.IsSuccess) return Fail<Prepared>(equipped.Error!);
                loadout = equipped.Value!;
            }
            ManualVoxPlan? vox = null;
            // Quem não foi sorteado também passa pela conferência: Vox que ele não poderia ter é recusado do mesmo jeito, e não escondido pela sorte.
            if (input.InitialVox is { } requestedVox)
            {
                var learned = input.AssistedVoxLimit is { } maximumNew
                    ? ManualCandidateVox.PrepareAssisted(state, sheet, requestedVox, maximumNew, seed, (ulong)row.Slot,
                        // Receita com papel e escolha inteligente escolhe pela função quando o mestre não disse como.
                        input.AssistedVoxPolicy ?? (old.Optimization is { Quality: > 0 } && old.Limits?.Role is not null ? ManualCandidateVox.FitPolicy : "uniform"),
                        new(old.Limits?.Role ?? SpecializationRole.Generalist, GenerationQuickPreview.SkillWeights(old.SkillPriorities, old.Limits)))
                    : ManualCandidateVox.Prepare(state, sheet, requestedVox);
                if (!learned.IsSuccess) return Fail<Prepared>(learned.Error!);
                var knows = input.VoxPercent is not { } percent || ManualCandidateVox.Occurs(percent, seed, (ulong)row.Slot);
                vox = knows ? learned.Value! : null;
                if (knows)
                    sheet = sheet with { VoxKnowledge = learned.Value!.Knowledge };
                var validated = SheetRules.Validate(sheet, SheetCatalog.AllMasteries(state));
                if (!validated.IsSuccess) return Fail<Prepared>(validated.Error!);
            }
            var talents = sheet.Talents.Select(t => (state.TalentCatalog ?? []).Single(d => d.Id == t.DefinitionId && d.Version == t.Version))
                .Select(d => new GenerationStarterTalent(d.Id, d.Name, d.Description, d.Version)).ToArray();
            var naturals = old.InitialNaturals?.Where(grant => grant.Slot == row.Slot).ToArray();
            rows.Add(new(row.Slot, names?[row.Slot] ?? row.Name!, row.Description ?? "", talents, SheetRules.Spent(sheet), sheet.CurrentHp, sheet.CurrentEnergy,
                ReviewedStarterTalents.Bonuses(state, sheet), old.Candidates.Single(c => c.Slot == row.Slot).Genetics, loadout, vox, input.InitialAcceptanceCapacities?.ToArray(), innate, initialRelic, prospectiveProfane, sheet.AvatarAcquisition, prospectiveEcho, sheet.Immortality, row.InitialState,
                naturals is { Length: > 0 } ? naturals : null, old.Candidates.Single(c => c.Slot == row.Slot).Level, talentPlan, deficits, prior,
                input.PriorInjury is null ? null : PriorInjury.Unavailable(mastery.Skills.Attributes),
                input.PriorInjury is null ? null : PriorInjury.Effective(mastery.Skills.Attributes, input.PriorInjury, known, GenerationQuickInitialState.MaximumInjuries), body,
                input.Cybernetics is { } cyber ? CandidateCybernetics.Draw(state, sheet, cyber, seed, (ulong)row.Slot, innate is not null) : null,
                // Sai da semente da ficha: rever a prévia não sorteia outra vez.
                Aptitudes: input.AptitudeWeights is null ? null : MasteryAptitudeDraw.Draw(MasteryAptitudeDraw.Pertinent(state, sheet).Select(m => m.Id), input.AptitudeWeights, $"{old.Seed}:aptitudes:{row.Slot}")));
            sheets.Add(sheet);
            profaneAttributes.Add(prospectiveProfane is null ? null : mastery.Skills.Attributes);
            seals.Add(seal.Value!);
            sources.Add(new(mastery, authority.Value!, seed));
        }
        if (input.Purchase is { } shopping)
        {
            // Uma cópia só para o lote: o segundo candidato encontra a prateleira como o primeiro a deixou.
            var market = state;
            for (var i = 0; i < rows.Count; i++)
            {
                var trial = Guid.NewGuid();
                var bought = StarterPurchases.Buy(market with { Characters = [.. market.Characters, new(trial, "Prévia", "", "", "", false, null, Sheet: sheets[i])] }, trial, shopping, rows[i].Equipment?.Items ?? [], rows[i].Cybernetics?.Plan);
                market = bought.State; rows[i] = rows[i] with { Purchase = bought.Plan };
            }
        }
        var fingerprint = Digest(new
        {
            campaign,
            draft,
            DraftRevision = doc.Revision,
            doc.SnapshotHash,
            CampaignRevision = state.Revision,
            Rows = rows,
            Seals = seals,
            input.AssistedEquipment,
            // Sem pesos, o selo continua igual ao de antes deles.
            AssistedPool = !input.AssistedEquipment ? null : input.AssistedRarityWeights is null ? (object?)input.Equipment
                : new { input.Equipment, RarityWeights = input.AssistedRarityWeights.OrderBy(weight => weight.Rarity) },
            input.AssistedVoxLimit,
            input.AssistedVoxPolicy,
            AssistedVoxPool = input.AssistedVoxLimit is not null ? input.InitialVox : null
        });
        return Result<Prepared>.Success(new(new(draft, doc.Revision, state.Revision, fingerprint, rows.ToArray()), sheets.ToArray(), profaneAttributes.ToArray(), sources.ToArray()));
    }

    // O que a escolha de talentos sabe além da ficha: o papel, as perícias preferidas, as armas indicadas e se o mestre deu Vox.
    private static TalentChoiceContext TalentContext(CampaignState state, GenerationQuickResult old, GenerationStarterRequest input)
    {
        var models = (input.Equipment ?? []).Where(choice => choice is not null && choice.Percent is null)
            .Select(choice => (choice.Placement, Model: state.Assets?.Catalog?.Items?.FirstOrDefault(item => item.Id == choice.ModelId && item.Version == choice.Version))).Where(item => item.Model is not null).ToArray();
        var weapons = models.Where(item => item.Model!.Weapon is not null).ToArray();
        return new(old.Limits?.Role ?? SpecializationRole.Generalist, GenerationQuickPreview.SkillWeights(old.SkillPriorities, old.Limits),
            weapons.GroupBy(item => item.Model!.Weapon!.Family, StringComparer.Ordinal).ToDictionary(group => group.Key, _ => 1m, StringComparer.Ordinal),
            weapons.Any(item => item.Placement == EquipmentPlacement.PrimaryHand) && weapons.Any(item => item.Placement == EquipmentPlacement.SecondaryHand),
            models.Any(item => item.Model!.Kind == ItemKind.Shield), input.InitialVox is { Length: > 0 });
    }

    // As digitadas pelo mestre primeiro, na ordem dele. A sorteada só entra quando pôde ser registrada.
    private static GenerationQuickInitialInjury[]? Injuries(GenerationQuickInitialState? initial, PriorInjuryOutcome? prior) =>
        prior is not { Problem: null } ? initial?.Injuries
            : [.. initial?.Injuries ?? [], new(prior.Region, prior.Condition, PriorInjury.Source)];

    public async Task<Result<GenerationStarterPreview>> Prepare(Guid campaign, UserIdentity actor, Guid draft, GenerationStarterRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            var prepared = await PrepareLocked(tx, campaign, actor, draft, input, ct);
            return prepared.IsSuccess ? Result<GenerationStarterPreview>.Success(prepared.Value!.Preview) : Fail<GenerationStarterPreview>(prepared.Error!);
        }
        catch (KeyNotFoundException) { return Fail<GenerationStarterPreview>("not_found"); }
    }

    // D09-153: a confirmação continua sendo de todos ou de nenhum. Isto só diz quem impede o lote, para o mestre seguir com os outros.
    // Nada é gravado, nada é trocado, e o rascunho guarda também quem não coube.
    public async Task<Result<GenerationStarterCheck>> Check(Guid campaign, UserIdentity actor, Guid draft, GenerationStarterRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Fail<GenerationStarterCheck>("not_found");
            var rows = new List<GenerationStarterCheckRow>();
            foreach (var row in (input?.Review ?? []).Where(row => row is { Selected: true, Discarded: false }).OrderBy(row => row.Slot))
            {
                var prepared = await PrepareLocked(tx, campaign, actor, draft, input!, ct, new HashSet<int> { row.Slot });
                // Rascunho ou campanha que mudou não é problema de um candidato.
                if (prepared.Error is "not_found" or "stale_revision" or "stale_generation_draft_revision" or "generation_quick_readiness_unsaved_review"
                    or "generation_confirmation_unsafe_boundary" or "generation_draft_integrity_invalid" or "generation_quick_draft_format_invalid")
                    return Fail<GenerationStarterCheck>(prepared.Error);
                rows.Add(new(row.Slot, prepared.Error));
            }
            if (rows.Count == 0)
                return Fail<GenerationStarterCheck>("selection_empty");
            var closing = rows.Where(row => row.Error is null).Select(row => row.Slot).ToHashSet();
            var together = closing.Count < 2 ? null : (await PrepareLocked(tx, campaign, actor, draft, input!, ct, closing)).Error;
            return Result<GenerationStarterCheck>.Success(new(input!.ExpectedDraftRevision, [.. rows], together));
        }
        catch (KeyNotFoundException) { return Fail<GenerationStarterCheck>("not_found"); }
    }

    // Refaz a mesma preparação e só lê: o selo garante que as contas são da ficha que está na tela. Nada é gravado.
    public async Task<Result<GenerationStarterScenario>> Evaluate(Guid campaign, UserIdentity actor, Guid draft, GenerationStarterScenarioRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Fail<GenerationStarterScenario>("not_found");
            if (!ScenarioReading.Valid(input.Scenario)) return Fail<GenerationStarterScenario>("invalid_generation_scenario");
            var prepared = await PrepareLocked(tx, campaign, actor, draft, input.Selection, ct);
            if (!prepared.IsSuccess) return Fail<GenerationStarterScenario>(prepared.Error!);
            var (preview, sheets, _, _) = prepared.Value!;
            if (preview.Seal != input.Seal) return Fail<GenerationStarterScenario>("starter_confirmation_preview_changed");
            var models = tx.State.Assets?.Catalog?.Items ?? [];
            return Result<GenerationStarterScenario>.Success(new(preview.Seal, ScenarioReading.Version, input.Scenario, preview.Candidates.Select((row, index) =>
                new GenerationStarterScenarioRow(row.Slot, row.Name, ScenarioReading.Read(sheets[index],
                    (row.Equipment?.Items ?? []).Select(item => (item.Placement, models.Single(model => model.Id == item.ModelId && model.Version == item.Version))).ToArray(),
                    row.Bonuses, input.Scenario, Typed(input.Selection, row, EquipmentPlacement.WornArmor), Typed(input.Selection, row, EquipmentPlacement.ShieldHand), tx.State))).ToArray()));
        }
        catch (KeyNotFoundException) { return Fail<GenerationStarterScenario>("not_found"); }
    }

    // O perfil digitado na peça que esta ficha recebeu.
    private static EquipmentDefenseProfile? Typed(GenerationStarterRequest selection, GenerationStarterRow row, EquipmentPlacement placement) =>
        row.Equipment?.Items.SingleOrDefault(item => item.Placement == placement) is { } item
            ? selection.Equipment?.SingleOrDefault(choice => choice.Placement == placement && choice.ModelId == item.ModelId && choice.Version == item.Version)?.Profile : null;

    // D09-169, 170 e 195. Como Evaluate: refaz, confere o selo e só lê.
    public async Task<Result<GenerationStarterPower>> Power(Guid campaign, UserIdentity actor, Guid draft, GenerationStarterPowerRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Fail<GenerationStarterPower>("not_found");
            if (!CandidateOptimization.Valid(input.Reference)) return Fail<GenerationStarterPower>("invalid_power_reference");
            var prepared = await PrepareLocked(tx, campaign, actor, draft, input.Selection, ct);
            if (!prepared.IsSuccess) return Fail<GenerationStarterPower>(prepared.Error!);
            var (preview, sheets, _, _) = prepared.Value!;
            if (preview.Seal != input.Seal) return Fail<GenerationStarterPower>("starter_confirmation_preview_changed");
            var rows = new List<GenerationStarterPowerRow>();
            foreach (var (row, index) in preview.Candidates.Select((row, index) => (row, index)))
            {
                bool Has(EquipmentPlacement placement) => row.Equipment?.Items.Any(item => item.Placement == placement) == true;
                var (armor, shield) = (Typed(input.Selection, row, EquipmentPlacement.WornArmor), Typed(input.Selection, row, EquipmentPlacement.ShieldHand));
                var modified = row.Cybernetics?.Plan is { } cyber ? CandidateCybernetics.Preview(tx.State, sheets[index], cyber, input.Selection.Cybernetics!.ApproveOrigin).Value : null;
                var read = SheetPowerReading.Read(modified?.State ?? tx.State, sheets[index], input.Reference, new(armor, shield, Has(EquipmentPlacement.WornArmor) && armor is null,
                    Has(EquipmentPlacement.ShieldHand) && shield is null), Has(EquipmentPlacement.PrimaryHand) || Has(EquipmentPlacement.SecondaryHand),
                    modified?.Body);
                if (!read.IsSuccess) return Fail<GenerationStarterPower>(read.Error!);
                rows.Add(new(row.Slot, row.Name, read.Value!));
            }
            return Result<GenerationStarterPower>.Success(new(preview.Seal, SheetPowerReading.Version, input.Reference, [.. rows]));
        }
        catch (KeyNotFoundException) { return Fail<GenerationStarterPower>("not_found"); }
    }

    // D09-137. Como Evaluate: refaz, confere o selo e só lê.
    public async Task<Result<GenerationSheetExplanationResult>> Explain(Guid campaign, UserIdentity actor, Guid draft, GenerationSheetExplanationRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            var prepared = await PrepareLocked(tx, campaign, actor, draft, input.Selection, ct);
            if (!prepared.IsSuccess) return Fail<GenerationSheetExplanationResult>(prepared.Error!);
            var value = prepared.Value!;
            if (value.Preview.Seal != input.Seal) return Fail<GenerationSheetExplanationResult>("starter_confirmation_preview_changed");
            var rows = new List<GenerationSheetExplanationRow>();
            for (var i = 0; i < value.Sheets.Length; i++)
            {
                var row = GenerationSheetExplanation.Explain(tx.State, input.Selection, value.Preview.Candidates[i], value.Sheets[i], value.Sources[i]);
                if (!row.IsSuccess) return Fail<GenerationSheetExplanationResult>(row.Error!);
                rows.Add(row.Value!);
            }
            return Result<GenerationSheetExplanationResult>.Success(new(value.Preview.Seal, [.. rows]));
        }
        catch (KeyNotFoundException) { return Fail<GenerationSheetExplanationResult>("not_found"); }
    }

    public async Task<Result<GenerationConfirmationAck>> Confirm(Guid campaign, UserIdentity actor, Guid draft, GenerationStarterCommit input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginConfirmation(campaign, ct);
            var state = tx.State;
            if (!AccessPolicy.IsGameMaster(state, actor.Id)) return Fail<GenerationConfirmationAck>("not_found");
            if (input is null || input.CommandId == Guid.Empty || input.Selection is null || !GenerationReplayCodec.Digest(input.Seal))
                return Fail<GenerationConfirmationAck>("invalid_generation_replay_selection");
            if (input.Selection.AvatarCommand is { } avatarCommand && avatarCommand != input.CommandId)
                return Fail<GenerationConfirmationAck>("generation_avatar_invalid_plan");
            if (input.Selection.ImmortalCommand is { } immortalCommand && immortalCommand != input.CommandId)
                return Fail<GenerationConfirmationAck>("generation_immortal_invalid_plan");
            var fingerprint = Digest(new { Kind = "starter-confirmation-v1", draft, input });
            var prior = await tx.FindConfirmation(actor.Id, input.CommandId, ct);
            if (prior is not null) return prior.Fingerprint == fingerprint ? Result<GenerationConfirmationAck>.Success(prior.Ack) : Fail<GenerationConfirmationAck>("idempotency_conflict");
            if (await tx.CommandAlreadyUsed(actor.Id, input.CommandId, ct)) return Fail<GenerationConfirmationAck>("idempotency_conflict");
            var prepared = await PrepareLocked(tx, campaign, actor, draft, input.Selection, ct);
            if (!prepared.IsSuccess) return Fail<GenerationConfirmationAck>(prepared.Error!);
            var value = prepared.Value!;
            if (value.Preview.Seal != input.Seal) return Fail<GenerationConfirmationAck>("starter_confirmation_preview_changed");
            var characters = new List<CharacterRecord>();
            var mapping = new List<GenerationConfirmedCharacter>();
            var items = new List<ItemInstance>();
            var itemHistory = new List<AssetHistory>();
            var assets = state.Assets;
            for (var i = 0; i < value.Sheets.Length; i++)
            {
                var row = value.Preview.Candidates[i];
                var id = Guid.NewGuid();
                characters.Add(new(id, row.Name, "", "", row.PrivateDescription, false, null, Sheet: value.Sheets[i]));
                if (row.InitialProfane is { } profane)
                {
                    if (assets is null || value.ProfaneAttributes[i] is not { } attributes)
                        return Fail<GenerationConfirmationAck>("generation_profane_invalid_plan");
                    var registered = InitialProfaneRules.Register(assets, attributes, value.Sheets[i], id, row.Name, profane,
                        input.CommandId, state.Timeline?.Seconds ?? 0);
                    if (!registered.IsSuccess) return Fail<GenerationConfirmationAck>(registered.Error!);
                    assets = registered.Value!;
                }
                if (row.InitialInnate is { } innate)
                {
                    var registered = InitialNarrativeInnateRules.Register(assets ?? new(), id, row.Name, innate,
                        input.CommandId, state.Timeline?.Seconds ?? 0);
                    if (!registered.IsSuccess) return Fail<GenerationConfirmationAck>(registered.Error!);
                    assets = registered.Value!;
                }
                if (row.InitialRelic is { } relic)
                {
                    if (assets is null) return Fail<GenerationConfirmationAck>("generation_relic_unavailable");
                    var registered = InitialCandidateRelicRules.Register(assets, id, relic, input.CommandId, state.Timeline?.Seconds ?? 0);
                    if (!registered.IsSuccess) return Fail<GenerationConfirmationAck>(registered.Error!);
                    assets = registered.Value!;
                }
                // Com compra, quem cria as peças é o estoque, mais adiante e na mesma gravação.
                foreach (var equipment in input.Selection.Purchase is null ? row.Equipment?.Items ?? [] : [])
                {
                    var itemId = Guid.NewGuid().ToString("N");
                    const string reason = "G09: equipamento convencional inicial aprovado explicitamente pelo mestre";
                    items.Add(ManualCandidateEquipment.Instance(equipment, id, itemId, reason));
                    itemHistory.Add(new(input.CommandId, AssetAction.CreateItem.ToString(), itemId, state.Timeline?.Seconds ?? 0, reason));
                }
                var candidateId = $"quick-{row.Slot}";
                mapping.Add(new(candidateId, candidateId, id));
            }
            if (items.Count > 0)
            {
                if (assets is null) return Fail<GenerationConfirmationAck>("generation_equipment_model_unavailable");
                var existing = (assets.Items ?? []).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
                if (items.Any(i => !existing.Add(i.Id))) return Fail<GenerationConfirmationAck>("generation_equipment_id_conflict");
                assets = assets with { Items = [.. assets.Items ?? [], .. items], History = [.. assets.History ?? [], .. itemHistory] };
            }
            var revision = checked(state.Revision + 1);
            var echoDetail = input.Selection.InitialFirstEchoes is null ? null : JsonSerializer.Serialize(value.Preview.Candidates.Select((row, i) => new
            {
                CharacterId = characters[i].Id,
                CandidateId = $"quick-{row.Slot}",
                HistoricalFirstEcho = row.InitialFirstEcho!.Choice
            }));
            var immortalDetail = input.Selection.InitialImmortals is null ? null : JsonSerializer.Serialize(value.Preview.Candidates.Select((row, i) => new
            {
                CharacterId = characters[i].Id,
                CandidateId = $"quick-{row.Slot}",
                HistoricalImmortality = row.Immortality!.Acquisition
            }));
            // A ficha não guarda a fonte digitada pelo mestre para déficit, lesão ou natural concedido; ela fica no registro privado da confirmação.
            object[]? Sourced(Func<GenerationStarterRow, bool> used, Func<GenerationStarterRow, Guid, object> entry)
            {
                var found = value.Preview.Candidates.Select((row, i) => (row, i)).Where(item => used(item.row)).Select(item => entry(item.row, characters[item.i].Id)).ToArray();
                return found.Length == 0 ? null : found;
            }
            static GenerationStarterDeficits Declared(GenerationStarterRow row) => row.InitialDeficits ?? new(row.InitialState?.Hp, row.InitialState?.Energy);
            var deficits = Sourced(row => (Declared(row).Hp ?? Declared(row).Energy) is not null, (row, characterId) => new
            { CharacterId = characterId, CandidateId = $"quick-{row.Slot}", Declared(row).Hp, Declared(row).Energy });
            var injuries = Sourced(row => Injuries(row.InitialState, row.PriorInjury) is not null, (row, characterId) => new
            { CharacterId = characterId, CandidateId = $"quick-{row.Slot}", Injuries = Injuries(row.InitialState, row.PriorInjury) });
            var naturals = Sourced(row => row.InitialNaturals is not null, (row, characterId) => new
            {
                CharacterId = characterId,
                CandidateId = $"quick-{row.Slot}",
                Attributes = row.InitialNaturals!.Select(grant => new { grant.Id, grant.Kind, grant.Value, grant.BudgetCost, grant.Source })
            });
            var historicalDetail = immortalDetail ?? echoDetail;
            var sourced = new Dictionary<string, object?> { ["Historical"] = historicalDetail is null ? null : JsonSerializer.Deserialize<JsonElement>(historicalDetail) };
            if (deficits is not null) sourced["InitialDeficits"] = deficits;
            if (injuries is not null) sourced["InitialInjuries"] = injuries;
            if (naturals is not null) sourced["InitialNaturals"] = naturals;
            var detail = sourced.Count > 1 ? JsonSerializer.Serialize(sourced) : historicalDetail;
            var next = state with
            {
                Revision = revision,
                Assets = assets,
                Characters = [.. state.Characters, .. characters],
                Audit = [.. state.Audit, new(Guid.NewGuid(), revision, actor.Id, "ConfirmGeneration", null, clock.GetUtcNow(),
                    Reason: input.Selection.InitialImmortals is not null ? "G09: confirmação de Imortalidade histórica"
                        : input.Selection.InitialFirstEchoes is not null ? "G09: confirmação de Primeiro Eco histórico"
                        : input.Selection.AvatarCommand is null ? "G09: confirmação explícita de NPCs privados no cap racial convencional"
                        : "G09: confirmação explícita de NPCs Avatares privados",
                    Detail: detail, CommandId: input.CommandId)]
            };
            // Entra depois de todos, na mesma gravação: ou o lote inteiro nasce com a cibernética conferida, ou ninguém nasce.
            foreach (var (row, i) in value.Preview.Candidates.Select((row, i) => (row, i)))
            {
                if (row.Aptitudes is { } aptitudes) next = MasteryAptitudeAuthority.Assign(next, characters[i].Id, aptitudes);
                IReadOnlyDictionary<Guid, string>? purchased = null;
                if (input.Selection.Purchase is { } shopping)
                {
                    var bought = StarterPurchases.Buy(next, characters[i].Id, shopping, row.Equipment?.Items ?? [], row.Cybernetics?.Plan);
                    if (bought.Plan.Problem is { } problem) return Fail<GenerationConfirmationAck>(problem);
                    next = bought.State; purchased = bought.Implants;
                }
                if (row.Cybernetics?.Plan is not { } cyber) continue;
                var installed = CandidateCybernetics.Install(next, characters[i].Id, cyber, input.Selection.Cybernetics!.ApproveOrigin, purchased);
                if (!installed.IsSuccess) return Fail<GenerationConfirmationAck>(installed.Error!);
                next = installed.Value!;
            }
            // Atributo de peça vestida e de implante já vale na ficha criada, sem esperar o próximo comando da mesa.
            next = AttributeBonusRules.Settle(next, next);
            var ack = new GenerationConfirmationAck(input.CommandId, draft, value.Preview.DraftRevision, revision, mapping.ToArray());
            await tx.CommitConfirmation(next, actor.Id, new(fingerprint, ack), ct);
            return Result<GenerationConfirmationAck>.Success(ack);
        }
        catch (KeyNotFoundException) { return Fail<GenerationConfirmationAck>("not_found"); }
    }
}
