using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public enum CampaignAction
{
    CreateCharacter, EditCharacter, AssignCharacter, GrantVisibility, RevokeCharacter,
    RemoveMember, CreateEntry, GrantKnowledge, RevokeKnowledge, CreateInvite, AcceptInvite, RenameCampaign, RevokeInvite, EditEntry,
    ChangeSheet, ImportTalents, SetMasteryCosts, ImportMasteries, Resources, Assets, Combat, Arena, Table, AuthorizeTalentExecutor, RevokeTalentExecutor, SetPowerIndexDisclosure, InstallReviewedStarterTalents, SetMasteryAptitude, Economy, Cybernetics, Check, Ritual, PrepareRacialCapabilities
}
public sealed record CampaignCommand(Guid CommandId, long ExpectedRevision, CampaignAction Action,
    Guid? TargetId = null, Guid? UserId = null, string? Name = null, string? PublicNotes = null,
    string? PlayerNotes = null, string? GmNotes = null, bool? CampaignVisible = null,
    Guid? ShortcutId = null, EntrySurface Surface = EntrySurface.Help, string? Body = null,
    string? Email = null, string? InviteCode = null, bool ClearShortcut = false, SheetChange? SheetChange = null,
    TalentDefinition[]? TalentCatalog = null, int[]? MasteryRankCosts = null, string? Reason = null, MasteryDefinition[]? MasteryCatalog = null, ResourceChange? ResourceChange = null, AssetChange? AssetChange = null, CombatChange? CombatChange = null, ArenaChange? ArenaChange = null, TableChange? TableChange = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin? TalentPin = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PowerIndexDisclosureChange? PowerIndexDisclosure = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MasteryAptitudeChange? MasteryAptitude = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EconomyChange? EconomyChange = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CyberChange? CyberChange = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CheckChange? CheckChange = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RitualChange? RitualChange = null);
public sealed record CampaignAck(Guid CommandId, Guid? CreatedId = null, string? ProtectedInviteCode = null);
public sealed record CampaignReceipt(string Fingerprint, CampaignAck Ack);
public sealed record CombatPreview(CampaignView View, string Summary, CombatCost? ActionCost, decimal EnergyCost, decimal MovementCost, bool SpendsReaction,
    decimal VitalCost = 0, LifeState? LifeAfter = null, StrahlBenefits? Strahl = null, RegenerationQuote? Regeneration = null);
public interface IInviteCodec
{
    string Protect(string code);
    string Unprotect(string protectedCode);
}
public interface ICampaignTransaction : IAsyncDisposable
{
    CampaignState State { get; }
    Task<CampaignReceipt?> FindReceipt(Guid actor, Guid commandId, CancellationToken ct);
    Task SaveCheckpoint(CampaignState state, TableCheckpoint metadata, CancellationToken ct);
    Task<CampaignState?> ReadCheckpoint(long revision, CancellationToken ct);
    Task<TableCheckpoint[]> Checkpoints(CancellationToken ct);
    Task<Guid[]> CommandsAfter(long revision, CancellationToken ct);
    Task Commit(CampaignState state, Guid actor, CampaignCommand command, CampaignReceipt receipt, CancellationToken ct);
}
public interface ICampaignStore
{
    Task<Guid> Create(Guid actor, Guid commandId, string name, CancellationToken ct);
    Task<IReadOnlyList<(Guid Id, string Name)>> List(Guid actor, CancellationToken ct);
    Task<ICampaignTransaction> Begin(Guid campaign, CancellationToken ct);
    // A projeção e seu consumo acontecem sob o mesmo lock usado por revogações.
    Task<CampaignView?> Project(Guid campaign, Guid actor, CancellationToken ct);
}

public sealed partial class CampaignService(ICampaignStore store, IInviteCodec codes, TimeProvider clock)
{
    private static string? CombatPermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.Action != CampaignAction.Combat || command.CombatChange is not { } c) return "invalid_combat_command";
        if (state.Arena?.Instance is { } map && map.EncounterId == CombatEngine.Find(state, c.EncounterId)?.Id)
        {
            if (c.Action is CombatAction.Move or CombatAction.Attack) return "use_arena_planner";
            if (map.Trajectory is not null && c.Action is not (CombatAction.React or CombatAction.CancelPending or CombatAction.AddCondition or CombatAction.RemoveCondition or CombatAction.ExtraTurn or CombatAction.ResolveRecovery or CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption or CombatAction.ResolveAnatomyProtection or CombatAction.ResolveDamageReroll or CombatAction.InterceptAttack or CombatAction.InterruptShot or CombatAction.GuardAlly)) return "spatial_trajectory_pending";
        }
        if (AccessPolicy.IsGameMaster(state, actor)) return string.IsNullOrWhiteSpace(c.Reason) ? "reason_required" : null;
        if (c.Action is CombatAction.Create or CombatAction.Start or CombatAction.End or CombatAction.CancelPending or CombatAction.ExtraTurn
            or CombatAction.AddCondition or CombatAction.RemoveCondition or CombatAction.ResolveRecovery or CombatAction.Heal or CombatAction.ContinueRound
            or CombatAction.ActivateAscension or CombatAction.DeactivateAscension or CombatAction.GrantResurgence or CombatAction.DamageResurgenceIntegrity) return "forbidden";
        if (c.ActorId is not { } id || !state.Characters.Any(ch => ch.Id == id && AccessPolicy.CanView(state, actor, ch))) return "not_found";
        if (!AccessPolicy.CanControl(state, actor, id)) return "forbidden";
        if (command.TargetId != id || command.UserId is not null || command.Name is not null || command.GmNotes is not null || command.SheetChange is not null || command.AssetChange is not null || command.ResourceChange is not null
            || c.Profiles is not null || c.PhysicalRolls is not null || c.AuthorizeFirstEcho || c.Condition is not null || c.ConditionId is not null
            || c.LevelExperience != 0 || c.MasteryExperience != 0 || c.RelevantMasteries is not null || c.RecoveryId is not null || c.ParcelIds is not null || c.Name is not null || c.Reward is not null) return "forbidden";
        if (c.TargetId is { } target && !state.Characters.Any(ch => ch.Id == target && AccessPolicy.CanView(state, actor, ch))) return "not_found";
        var encounter = CombatEngine.Find(state, c.EncounterId); var profile = encounter?.Participants.FirstOrDefault(p => p.Profile.CharacterId == id)?.Profile;
        if (profile is null || encounter is null) return "not_found";
        if (c.Action is CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption)
        {
            if (c.Racial is null || !(c.Action == CombatAction.ResolveRacialInterruption && !c.Racial.Reroll)
                && !RacialArsenalProjection.Known(state, actor, profile).Contains(c.Racial.Definition)) return "racial_capability_unavailable";
            if (c.Racial.ModelId is { } model && !AssetProjection.Project(state, actor, false).Models.Any(m => m.Id == model && m.Version == c.Racial.ModelVersion)) return "racial_capability_unavailable";
            if (c.Racial.EntityId is { } entity && !(ArenaProjection.Project(state, actor)?.Entities ?? []).Any(e => e.Id == entity)) return "racial_capability_unavailable";
        }
        if (c.Action is (CombatAction.Regenerate or CombatAction.ResolveRegeneration) && RegenerationAccess.KnownPin(state, profile) is null) return "regeneration_unavailable";
        if (c.Action is (CombatAction.ActivateHartowanie or CombatAction.DeactivateHartowanie) && !HartowanieAccess.CanActivate(state, actor, profile)) return "hartowanie_unavailable";
        if (c.Action is CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie)
            if (TrwanieAccess.KnownPin(state, profile) is null) return "trwanie_unavailable";
        if (c.Action == CombatAction.ChooseDivineMaintenance && (HartowanieAccess.KnownPin(state, profile) is null || TrwanieAccess.KnownPin(state, profile) is null)) return "divine_maintenance_unavailable";
        if (c.Action == CombatAction.ActivateReactiveTrwanie && c.TrwanieWindowId != encounter.Pending?.Plan.Id) return "trwanie_unavailable";
        if (c.Action == CombatAction.DeclareStrahlSalvo)
        {
            if (c.Salvo is not { Definition: not null, Targets: { Length: > 0 } targets }) return "invalid_strahl_salvo";
            if (!StrahlSalvoAccess.CanDeclare(state, actor, profile, c.Salvo.Definition)) return "combat_attack_unavailable";
            var located = ArenaRules.Attached(state, encounter) ? ArenaProjection.Scene(state, actor).Tokens.Select(t => t.CharacterId).ToHashSet() : null;
            foreach (var targetId in targets.Distinct())
                if (!encounter.Participants.Any(p => p.Profile.CharacterId == targetId)
                    || !state.Characters.Any(ch => ch.Id == targetId && AccessPolicy.CanView(state, actor, ch))
                    || located is not null && !located.Contains(targetId)) return "not_found";
        }
        if (c.Action == CombatAction.DeclareStrahlVariant)
        {
            if (c.Variant is not { Definition: not null } variant) return "invalid_strahl_variant";
            if (!StrahlVariantAccess.CanDeclare(state, actor, profile, variant.Definition)) return "combat_attack_unavailable";
            if (variant.TargetId is { } targetId && (!encounter.Participants.Any(p => p.Profile.CharacterId == targetId)
                || !state.Characters.Any(ch => ch.Id == targetId && AccessPolicy.CanView(state, actor, ch))
                || ArenaRules.Attached(state, encounter) && !ArenaProjection.CanLocate(state, actor, targetId))) return "not_found";
        }
        if (c.Action == CombatAction.AssistAwakening && c.TargetId is { } recipient && state.Arena?.Instance?.EncounterId == encounter?.Id
            && state.Arena?.Instance is not null && !ArenaProjection.CanLocate(state, actor, recipient)) return "not_found";
        if (c.AttackId is { } attackId)
        {
            var attack = profile.Attacks.FirstOrDefault(a => a.Id == attackId && a.KnownToController);
            if (attack is null || (attack.EnergyPolicyIds ?? []).Any(policy => !(state.Characters.Single(ch => ch.Id == id).Sheet?.Resources?.Policies ?? []).Any(p => p.Id == policy && p.KnownToController))) return "combat_attack_unavailable";
            if (attack.Strahl is not null && c.Action == CombatAction.React && encounter?.Pending is { } opportunity
                && (!state.Characters.Any(ch => ch.Id == opportunity.Plan.ActorId && AccessPolicy.CanView(state, actor, ch))
                    || ArenaRules.Attached(state, encounter) && !ArenaProjection.CanLocate(state, actor, opportunity.Plan.ActorId))) return "not_found";
        }
        return null;
    }
    public async Task<Result<CombatPreview>> PreviewCombat(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var error = CombatPermission(tx.State, actor.Id, command);
        if (error is not null) return Result<CombatPreview>.Fail(error);
        var paused = PauseGuard(tx.State, actor.Id, command); if (paused is not null) return Result<CombatPreview>.Fail(paused);
        if (command.ExpectedRevision != CombatProjection.Revision(tx.State, actor.Id, command.CombatChange!.EncounterId)) return Result<CombatPreview>.Fail("stale_revision");
        var c = command.CombatChange!;
        var encounter = CombatEngine.Find(tx.State, c.EncounterId);
        var controllerSalvo = c.Action == CombatAction.DeclareStrahlSalvo && !AccessPolicy.IsGameMaster(tx.State, actor.Id);
        var controllerVariant = c.Action == CombatAction.DeclareStrahlVariant && !AccessPolicy.IsGameMaster(tx.State, actor.Id);
        if (controllerVariant)
        {
            var allocation = StrahlVariantAccess.ResolveAllocation(tx.State, c);
            if (!allocation.IsSuccess) return Result<CombatPreview>.Fail(allocation.Error!);
            c = allocation.Value!;
        }
        var controllerRacialPreview = !AccessPolicy.IsGameMaster(tx.State, actor.Id) && c.Action == CombatAction.UseRacialCapability;
        var perceived = (controllerSalvo || controllerVariant || controllerRacialPreview) && encounter is not null && ArenaRules.Attached(tx.State, encounter) ? ArenaProjection.Scene(tx.State, actor.Id) : null;
        var valid = CombatEngine.Validate(tx.State, c, controllerSalvo || controllerVariant, perceived);
        if (!valid.IsSuccess) return Result<CombatPreview>.Fail(c.Action is (CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption) && !AccessPolicy.IsGameMaster(tx.State, actor.Id) ? "racial_capability_unavailable" : c.Action is (CombatAction.ActivateHartowanie or CombatAction.DeactivateHartowanie) && !AccessPolicy.IsGameMaster(tx.State, actor.Id) ? "hartowanie_unavailable" : c.Action is (CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie) && !AccessPolicy.IsGameMaster(tx.State, actor.Id) ? "trwanie_unavailable" : valid.Error!);
        if (c.Action is CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption)
        {
            if (c.Action == CombatAction.ResolveRacialInterruption) return Result<CombatPreview>.Success(new(AccessPolicy.Project(tx.State, actor.Id)!, "Escolha de concentração: nenhuma rolagem antecipada.", null, 0, 0, false));
            var racial = RacialArsenalCommands.Prepare(tx.State, encounter!, c, command.CommandId, perceived);
            if (!racial.IsSuccess) return Result<CombatPreview>.Fail(AccessPolicy.IsGameMaster(tx.State, actor.Id) ? racial.Error! : "racial_capability_unavailable");
            return Result<CombatPreview>.Success(new(AccessPolicy.Project(tx.State, actor.Id)!, "Capacidade racial: ação, pagamento e modalidade validados; resultados aleatórios somente na confirmação.", racial.Value!.ActionCost, racial.Value.EnergyCost, racial.Value.MovementCost, racial.Value.Reaction));
        }
        CombatCost? cost = null; decimal energy = 0, movement = 0, vital = 0; LifeState? life = null;
        RegenerationQuote? regeneration = null;
        StrahlBenefits? benefits = null;
        var variantTargets = 0;
        var profile = encounter?.Participants.FirstOrDefault(p => p.Profile.CharacterId == c.ActorId);
        if (profile is not null)
        {
            var sheet = CombatValidation.Sheet(tx.State, c.ActorId!.Value);
            if (c.Action == CombatAction.Attack || c.Action == CombatAction.React && c.Defense == DefenseChoice.Opportunity)
            {
                var attack = profile.Profile.Attacks.Single(a => a.Id == c.AttackId); cost = c.Action != CombatAction.Attack || ConventionalMasteryRules.FollowUp(encounter!.Turn, profile, attack) ? null : PerkRules.Cost(tx.State, new("preview", c.ActorId!.Value, c.TargetId, c.AttackId, UsePerk: c.UsePerk), attack); if (c.Action == CombatAction.Attack) cost = FollowStrikes.Cost(c.Follow, cost);
                if (attack.Strahl is not null)
                {
                    var paid = StrahlRules.Prepare(sheet, attack, profile.CrimsonRounds > 0, tx.State.Timeline?.Seconds ?? 0, TalentExecutorRules.ExecutableRevisions(tx.State), c.StrahlAmplified, tx.State).Value!;
                    energy = paid.OwnCost; vital = paid.VitalCost; life = StrahlRules.LifeAfter(sheet, vital);
                    var plan = c.Action == CombatAction.Attack ? new ActionPlan("preview", c.ActorId!.Value, c.TargetId, c.AttackId, StrahlAmplified: c.StrahlAmplified)
                        : StrahlMasterRules.ResponsePlan(tx.State, encounter!, encounter!.Pending!, attack, c.StrahlAmplified);
                    benefits = StrahlTalentRules.Benefits(tx.State, encounter!, plan);
                }
                else energy = sheet.CurrentEnergy!.Value - CombatValidation.Payment(sheet, attack.EnergyPolicyIds, profile.CrimsonRounds > 0, tx.State).Value!.CurrentEnergy!.Value;
            }
            else if (c.Action is CombatAction.Regenerate or CombatAction.ResolveRegeneration)
            {
                if (c.Action == CombatAction.Regenerate || c.RegenerationAccepted == true)
                {
                    var quote = RegenerationCombatRules.Quote(tx.State, encounter!, c);
                    if (quote.IsSuccess) { regeneration = quote.Value!; energy = regeneration.EnergyCost; }
                }
                cost = c.Action == CombatAction.Regenerate ? CombatCost.Bonus : null;
            }
            else if (c.Action is CombatAction.ActivateTrwanie or CombatAction.ActivateReactiveTrwanie or CombatAction.DeactivateTrwanie)
            {
                var candidate = TrwanieCombatRules.Prepare(tx.State, encounter!, c).Value!;
                energy = sheet.CurrentEnergy!.Value - CombatValidation.Sheet(candidate, c.ActorId!.Value).CurrentEnergy!.Value;
                cost = c.Action == CombatAction.ActivateTrwanie ? CombatCost.Bonus : CombatCost.Free;
            }
            else if (c.Action == CombatAction.ChooseDivineMaintenance)
            {
                var offer = encounter!.DivineMaintenance!.Offer;
                energy = c.DivineMaintenancePriority == DivineMaintenancePriority.Hartowanie ? offer.HartowanieCost : offer.TrwanieCost;
            }
            else if (c.Action == CombatAction.ActivateHartowanie)
            {
                var candidate = HartowanieCombatRules.PrepareActivation(tx.State, encounter!, c).Value!;
                energy = sheet.CurrentEnergy!.Value - CombatValidation.Sheet(candidate, c.ActorId!.Value).CurrentEnergy!.Value;
                cost = CombatCost.Bonus;
            }
            else if (c.Action == CombatAction.DeactivateHartowanie) cost = CombatCost.Free;
            else if (c.Action == CombatAction.DeclareStrahlSalvo)
            {
                var prepared = StrahlSalvoWindowRules.Preview(tx.State, encounter!, c, controllerSalvo, perceived).Value!;
                energy = prepared.Salvo.Payment.OwnCost;
                cost = CombatCost.Main;
            }
            else if (c.Action == CombatAction.DeclareStrahlVariant)
            {
                var prepared = StrahlVariantWindowRules.Preview(tx.State, encounter!, c, controllerVariant, perceived).Value!;
                energy = prepared.Variant.Payment.OwnCost;
                variantTargets = prepared.Targets.Length;
                cost = CombatCost.Main;
            }
            else if (c.Action is CombatAction.StrikeObject or CombatAction.Blast) cost = CombatCost.Main;
            else if (c.Action == CombatAction.Analyze) cost = c.UseTalent ? CombatCost.Free : CombatCost.Main;
            else if (c.Action is CombatAction.Stance or CombatAction.Dash or CombatAction.Disengage or CombatAction.Watch or CombatAction.Hide or CombatAction.Help or CombatAction.AssistAwakening) cost = c.AsBonus ? CombatCost.Bonus : CombatCost.Main;
            else if (c.Action == CombatAction.Maneuver) cost = TalentManeuvers.Cost(c.Talent) ?? (c.UsePerk ? CombatCost.Bonus : ConventionalMasteryRules.ManeuverCost(encounter!.Turn, c.TargetId, c.Maneuver));
            else if (c.Action == CombatAction.Challenge) cost = c.TargetId is null ? CombatCost.Free : CombatCost.Bonus;
            else if (c.Action == CombatAction.ActivatePerk) cost = PerkRules.Options(tx.State, encounter!, c.ActorId!.Value).Single(o => o.ItemId == c.ItemId).Cost;
            else if (c.Action == CombatAction.ActivateCyber) (cost, energy) = CyberneticsCombat.Quote(tx.State, encounter!, c);
            else if (c.Action == CombatAction.Aim) cost = MarksmanRules.Validate(tx.State, encounter!, c.ActorId!.Value, c.AimPayment).Value;
            else if (c.Action == CombatAction.Reload) cost = ItemMechanicsRules.ReloadCost(tx.State.Assets, sheet, c.ItemId);
            else if (c.Action == CombatAction.Move && c.Destination is not null) movement = CombatMovement.Cost(encounter!, c.ActorId!.Value, c.Destination);
            else if (c.Action is CombatAction.ActivateAscension or CombatAction.DeactivateAscension)
            {
                var plan = CombatAscensionRules.Prepare(tx.State, encounter!, c.ActorId!.Value, c.Action == CombatAction.ActivateAscension).Value!;
                cost = plan.ActionCost; movement = plan.MovementCost;
            }
            else if (c.Action == CombatAction.StandUp) movement = CombatMovement.StandUpCost(tx.State, encounter!, c.ActorId!.Value);
            else if (c.Action == CombatAction.Interact) cost = CombatInventory.Cost(tx.State.Assets!.Items!.Single(i => i.Id == c.ItemId), c, encounter!.Turn!);
            else if (c.Action == CombatAction.Heal)
            {
                var heal = profile.Profile.Heals!.Single(h => h.Id == c.HealId); cost = heal.Cost;
                energy = sheet.CurrentEnergy!.Value - CombatValidation.Payment(sheet, heal.EnergyPolicyIds, profile.CrimsonRounds > 0, tx.State).Value!.CurrentEnergy!.Value;
            }
        }
        return Result<CombatPreview>.Success(new(AccessPolicy.Project(tx.State, actor.Id)!,
            c.Action == CombatAction.Create ? "O encontro será criado; nenhum dado foi rolado. " + (c.Reward is not { } reward ? "Recompensa de maestria: não configurada."
                    : $"Recompensa de maestria: {reward.Amount.ToString("0.############################", CultureInfo.GetCultureInfo("pt-BR"))}{(reward.Unit == MasteryLearningUnit.RawExperience ? " XP bruto (boss)" : "%")}, a base de cada maestria relevante.") + " Ela não muda depois da criação e é paga no fim do combate."
                : c.Action == CombatAction.ResolveDamageReroll ? c.RerollDamage ? "Rerrolar todos os dados de dano e ficar com o melhor total. Gasta um uso." : "Ficar com a primeira rolagem. Nenhum uso é gasto."
                : c.Action == CombatAction.ResolveAnatomyProtection ? c.RegionId is null ? "Deixar passar: o ferimento fica na região atingida. O HP não muda."
                : "Pôr o membro na frente: 1d20 + VEL + Reflexos contra o acerto. Se conseguir, o ferimento vai para o membro escolhido. Não gasta reação e o HP não muda."
                : c.Action is (CombatAction.Regenerate or CombatAction.ResolveRegeneration) ? "Regeneração: cura e custo calculados pelo servidor. Taxas fixas exigem pagamento integral; janela vital sem bônus, antes da sobrevivência. Recusa ou insuficiência vital prossegue para o teste normal."
                : c.Action == CombatAction.ActivateTrwanie ? "Trwanie: ação bônus, pagamento antes do congelamento; duração e manutenção globais conforme maestria."
                : c.Action == CombatAction.ActivateReactiveTrwanie ? "Trwanie Expert: compromete uma reação e Energy antes de conhecer o acerto. Não devolve recursos se o ataque errar; não permite outra defesa para este ataque."
                : c.Action == CombatAction.DeactivateTrwanie ? "Trwanie: encerramento gratuito no próprio turno; liquidação única do dano acumulado."
                : c.Action == CombatAction.ActivateHartowanie ? "Hartowanie: ação bônus e pagamento de ativação. Proteção após confirmação; primeira manutenção no fim da próxima rodada global."
                : c.Action == CombatAction.ChooseDivineMaintenance ? (c.DivineMaintenancePriority == DivineMaintenancePriority.Hartowanie
                    ? "Manter Hartowanie: Trwanie termina e liquida todo o dano acumulado."
                    : "Manter Trwanie: Hartowanie termina, sem reembolso. Nenhum dano diferido é mitigado novamente.")
                : c.Action == CombatAction.DeactivateHartowanie ? "Hartowanie: encerramento no próprio turno, gratuito. Sem reembolso; proteção e cobranças futuras cessam na confirmação."
                : c.Action == CombatAction.DeclareStrahlVariant && controllerVariant ? "Strahl: uma principal, custo único e nenhum sacrifício. A confirmação usa a cena real, incluindo aliados. Defesas antes do compromisso; a drenagem segue as parcelas aprovadas."
                : c.Action == CombatAction.DeclareStrahlVariant ? $"Strahl: uma principal, custo único e nenhum sacrifício. Alvos autoritativos: {variantTargets}. Defesas antes do compromisso. A drenagem segue as parcelas aprovadas."
                : c.Action == CombatAction.React && encounter?.Pending?.Kind == StrahlVariantWindowRules.Kind ? "Defesa individual, sem aparo. Nenhuma cobrança ou rolagem antes da resolução conjunta."
                : c.Action == CombatAction.DeclareStrahlSalvo ? "Salva: uma principal, custo total e uma sobrecarga. Nenhum HP financia a salva. As escolhas defensivas precedem a cobrança e todos os impactos."
                : c.Action == CombatAction.React && encounter?.Pending?.Kind == StrahlSalvoWindowRules.Kind ? "Escolha para um único feixe. Nenhuma rolagem foi antecipada; a reação só é debitada se disponível na resolução conjunta."
                : c.Action == CombatAction.InterceptAttack ? "Lâminas longas, Mestre: gasta a reação, leva você até o ponto escolhido e o golpe passa a ter você como alvo."
                : c.Action == CombatAction.GuardAlly ? "Guardião: gasta a sua reação e o golpe contra quem está ao lado passa pelo seu Bloqueio. O desgaste é do seu escudo."
                : c.Action == CombatAction.InterruptShot ? "Armas de fogo, Mestre: gasta a reação e um disparo antes do golpe. O ataque só é impedido se quem ataca ficar incapaz de agir."
                : c.Action == CombatAction.Aim ? "Mirar: o próximo ataque à distância deste turno recebe o benefício. Mover-se antes dele cancela." + (c.AimPayment == AimPayment.Movement ? " O movimento que resta neste turno será perdido." : c.AimPayment == AimPayment.AfterMove ? " Gasta o uso gratuito até o próximo descanso." : "")
                : c.Action == CombatAction.ActivatePerk ? "Perk do equipamento: " + PerkRules.Options(tx.State, encounter!, c.ActorId!.Value).Single(o => o.ItemId == c.ItemId).Effect
                : c.Action is CombatAction.ActivateCyber or CombatAction.EndCyber ? CyberneticsCombat.Preview(tx.State, encounter!, c)
                : "A confirmação revalida o estado. Nenhum dado foi rolado. Ataques aguardam a reação antes de cobrar e resolver; consequências de dados físicos só entram pelo mestre.", cost, energy, movement,
            c.Action == CombatAction.ResolveRegeneration && c.RegenerationAccepted == true && encounter?.RegenerationWindow?.Mode == RegenerationMode.Expert || c.Action is CombatAction.ActivateReactiveTrwanie or CombatAction.InterceptAttack or CombatAction.GuardAlly or CombatAction.InterruptShot || c.Action == CombatAction.Attack && profile is not null && ConventionalMasteryRules.FollowUp(encounter!.Turn, profile, profile.Profile.Attacks.Single(a => a.Id == c.AttackId)) || c.Action == CombatAction.React && encounter?.Pending?.Kind is ("attack" or StrahlSalvoWindowRules.Kind or StrahlVariantWindowRules.Kind) && c.Defense != DefenseChoice.None || c.Action == CombatAction.React && c.Defense == DefenseChoice.Opportunity, vital, life, benefits, regeneration));
    }
    private static bool InCombat(CampaignState state, Guid? id) => (state.Encounters ?? []).Any(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == id));
    private static bool ReleaseCommand(AssetChange? change) => change?.Action is AssetAction.ActivateRelicRelease or AssetAction.EndRelicRelease;
    private static string? ReleaseEncounterId(CampaignState state, Guid? bearer) => (state.Encounters ?? [])
        .FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == bearer))?.Id;
    private static long AssetRevision(CampaignState state, Guid actor, CampaignCommand command) =>
        AccessPolicy.IsGameMaster(state, actor) ? state.Revision
        : (ReleaseCommand(command.AssetChange) || ImpositionCommand(command.AssetChange)) && ReleaseEncounterId(state, command.TargetId) is { } encounterId
            ? CombatProjection.Revision(state, actor, encounterId)
            : state.Characters.Single(c => c.Id == command.TargetId).Revision;
    private static bool ImpositionCommand(AssetChange? change) => change?.Action == AssetAction.ActivateImposition;
    private static AssetChange ResolveControllerRelease(CampaignState state, AssetChange change, bool gm) =>
        !gm && change.Action is AssetAction.ActivateRelicRelease or AssetAction.ActivateImposition
            ? change with
            {
                ScopeId = (state.Encounters ?? []).FirstOrDefault(e => e.Started && !e.Ended)?.ScopeId,
                Targets = [change.CharacterId!.Value]
            }
            : change;
    private static string? ControllerReleasePermission(CampaignState state, Guid actor, CampaignCommand command, AssetChange change)
    {
        if (change.CharacterId is not { } bearer || command.TargetId != bearer || !AccessPolicy.CanControl(state, actor, bearer)
            || command.CommandId == Guid.Empty || command != new CampaignCommand(command.CommandId, command.ExpectedRevision,
                CampaignAction.Assets, TargetId: bearer, AssetChange: change)) return "forbidden";
        var view = AssetProjection.Project(state, actor, false);
        if (change.Action == AssetAction.EndRelicRelease)
        {
            if (change != new AssetChange(AssetAction.EndRelicRelease, Id: change.Id, CharacterId: bearer, Reason: change.Reason)) return "forbidden";
            // A instância histórica continua apta para replay; nunca testar existência de fonte oculta.
            return view.Instances.Any(i => i.Id == change.Id && i.CasterId == bearer
                && view.Definitions.Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion && d.Category == ManifestationCategory.Release)) ? null : "forbidden";
        }
        if (change != new AssetChange(AssetAction.ActivateRelicRelease, Id: change.Id, CharacterId: bearer, Reason: change.Reason,
            DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion, BondId: change.BondId)) return "forbidden";
        var definition = view.Definitions.SingleOrDefault(d => d.Id == change.DefinitionId && d.Version == change.DefinitionVersion);
        var sheet = state.Characters.SingleOrDefault(c => c.Id == bearer)?.Sheet;
        if (definition is null || definition.Category != ManifestationCategory.Release || definition.Targeting.Targets != "self"
            || definition.Effects.Length != 0 || (definition.MaintenancePolicyIds ?? []).Length != 0
            || !view.Relics.Any(r => r.Id == definition.Origin.RelicId && r.BearerId == bearer && r.BondId == change.BondId)
            || !(definition.EnergyPolicyIds ?? []).All(id => (sheet?.Resources?.Policies ?? []).Any(p => p.Id == id && p.KnownToController)))
            return "forbidden";
        return null;
    }
    private static string? AssetPermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.Action != CampaignAction.Assets || command.AssetChange is not { } change) return "invalid_asset_command";
        if (AccessPolicy.IsGameMaster(state, actor))
        {
            if (change.Action is (AssetAction.ResolveManifestationImmediate or AssetAction.RecordScheduledManifestation or AssetAction.CastKnownVox or AssetAction.BeginVoxRecitation or AssetAction.ResolveVoxRecitation or AssetAction.CancelVoxRecitation or AssetAction.StartVoxRecitationClock or AssetAction.PauseVoxRecitationClock or AssetAction.CastReactiveVox or AssetAction.CastOriginalVox or AssetAction.ActivateRelicRelease or AssetAction.EndRelicRelease or AssetAction.ActivateImposition)
                && (command.CommandId == Guid.Empty || change.CharacterId is null || command.TargetId != change.CharacterId))
                return "invalid_asset_command";
            return null;
        }
        if (change.Arbitration is not null) return "forbidden";
        if (ImpositionCommand(change)) return ControllerImpositionPermission(state, actor, command, change);
        if (ReleaseCommand(change)) return ControllerReleasePermission(state, actor, command, change);
        if (command.UserId is not null || command.Name is not null || command.GmNotes is not null || command.SheetChange is not null || command.ResourceChange is not null) return "forbidden";
        if (change.Action is not (AssetAction.MoveItem or AssetAction.ConsumeItem or AssetAction.ReloadItem)) return "forbidden";
        var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == change.Id);
        if (item is null || !AccessPolicy.CanControl(state, actor, item.OwnerCharacterId)) return "not_found";
        if (command.TargetId != item.OwnerCharacterId || change.CharacterId is not null || change.Catalog is not null || change.Property is not null
            || change.Value is not null || change.Soul is not null || change.Technique is not null || change.Relic is not null || change.Entity is not null
            || change.Amount != 0 || change.ModelId is not null && change.Action != AssetAction.ReloadItem || change.ModelVersion is not null || change.SoulId is not null || change.TechniqueId is not null
            || change.RelicId is not null || change.Consent || change.Release || change.DefinitionId is not null || change.ManifestationIds is not null
            || change.ExpiresAt is not null || change.Targets is not null || change.ScopeId is not null || change.EffectOrder is not null || change.HealingParcelIds is not null || change.ManualAcknowledgement || change.ResolutionOutcome is not null || change.ImmediateTargets is not null || change.ScheduleRequest is not null || change.VoxReaction is not null || change.VoxRolls is not null || change.VoxResolutionRoll is not null || change.VoxAreaSaves is not null || change.VoxAreaHealingTargets is not null) return "forbidden";
        return null;
    }
    private static string? CommandEnvelopeError(CampaignCommand command)
    {
        if (command.CommandId == Guid.Empty || !Enum.IsDefined(command.Action) || !Enum.IsDefined(command.Surface)) return "invalid_command";
        if (command.PowerIndexDisclosure is not null && command.Action != CampaignAction.SetPowerIndexDisclosure) return "invalid_command";
        if (command.MasteryAptitude is not null && command.Action != CampaignAction.SetMasteryAptitude) return "invalid_command";
        if ((command.EconomyChange is not null) != (command.Action == CampaignAction.Economy)) return "invalid_command";
        if ((command.CyberChange is not null) != (command.Action == CampaignAction.Cybernetics)) return "invalid_command";
        if ((command.CheckChange is not null) != (command.Action == CampaignAction.Check)) return "invalid_command";
        if ((command.RitualChange is not null) != (command.Action == CampaignAction.Ritual)) return "invalid_command";
        if (new[] { command.Name, command.PublicNotes, command.PlayerNotes, command.GmNotes, command.Body, command.Email, command.InviteCode }.Any(value => value?.Length > 10000)
            || command.Name?.Length > 100 || command.Email?.Length > 254) return "invalid_command";
        return null;
    }
    public async Task<Result<CatalogImportReport>> PreviewCatalogImport(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        if (!AccessPolicy.IsMember(tx.State, actor.Id)) return Result<CatalogImportReport>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Result<CatalogImportReport>.Fail("forbidden");
        if (command.Action == CampaignAction.Assets && AssetPermission(tx.State, actor.Id, command) is { } permission) return Result<CatalogImportReport>.Fail(permission);
        if (CommandEnvelopeError(command) is { } envelopeError) return Result<CatalogImportReport>.Fail(envelopeError);
        var boundary = PauseGuard(tx.State, actor.Id, command);
        if (boundary is not null) return Result<CatalogImportReport>.Fail(boundary);
        if (command.ExpectedRevision != tx.State.Revision) return Result<CatalogImportReport>.Fail("stale_revision");
        if (command.Action == CampaignAction.ImportTalents && string.IsNullOrWhiteSpace(command.Reason)) return Result<CatalogImportReport>.Fail("reason_required");
        if (command.Action == CampaignAction.Assets && !AssetCatalogRules.Text(command.AssetChange?.Reason)) return Result<CatalogImportReport>.Fail("reason_required");
        if (command.Action == CampaignAction.ImportTalents && command.TalentCatalog is { } talents)
            return Result<CatalogImportReport>.Success(CatalogImportReports.InspectTalents(tx.State, talents));
        if (command.Action != CampaignAction.Assets || command.AssetChange is not { Action: AssetAction.ImportCatalog, Catalog: { } catalog })
            return Result<CatalogImportReport>.Fail("invalid_asset_command");
        if (command.ExpectedRevision != tx.State.Revision) return Result<CatalogImportReport>.Fail("stale_revision");
        var report = CatalogImportReports.Inspect(tx.State, catalog);
        var exact = AssetEngine.Apply(tx.State, command.CommandId, command.AssetChange!, clock.GetUtcNow());
        return Result<CatalogImportReport>.Success(report.CanImport && !exact.IsSuccess ? report with { CanImport = false, Error = exact.Error } : report);
    }
    public async Task<Result<CampaignView>> PreviewAssets(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var error = AssetPermission(tx.State, actor.Id, command);
        if (error is not null) return Result<CampaignView>.Fail(error);
        var paused = PauseGuard(tx.State, actor.Id, command); if (paused is not null) return Result<CampaignView>.Fail(paused);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id);
        var revision = AssetRevision(tx.State, actor.Id, command);
        if (command.ExpectedRevision != revision) return Result<CampaignView>.Fail("stale_revision");
        var resolved = ResolveControllerRelease(tx.State, command.AssetChange!, gm);
        var result = ImpositionCommand(resolved) ? ImpositionRules.Preview(tx.State, command.CommandId, resolved)
            : AssetEngine.Apply(tx.State, command.CommandId, resolved, clock.GetUtcNow());
        return result.IsSuccess ? Result<CampaignView>.Success(AccessPolicy.Project(result.Value!, actor.Id)!)
            : Result<CampaignView>.Fail(!gm && ImpositionCommand(command.AssetChange) ? "imposition_unavailable" : !gm && ReleaseCommand(command.AssetChange) ? "relic_release_unavailable" : result.Error!);
    }
    // Jogador só mexe no dinheiro da própria ficha e só compra no mercado que o mestre abriu. Todo o resto é do mestre.
    private static string? EconomyPermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.EconomyChange is not { } change) return "invalid_economy_command";
        if (AccessPolicy.IsGameMaster(state, actor)) return null;
        if (command.TargetId is not { } id || change.CharacterId != id || state.Characters.All(c => c.Id != id) || !AccessPolicy.CanControl(state, actor, id)) return "forbidden";
        return change.Action switch
        {
            EconomyAction.Convert or EconomyAction.PayDebt => null,
            // Uma ficha que a pessoa não vê responde igual a uma que não existe.
            EconomyAction.Transfer => state.Characters.Any(c => c.Id == change.CounterpartId && AccessPolicy.CanView(state, actor, c)) ? null : "economy_character_unknown",
            EconomyAction.Buy => (state.Economy?.Markets ?? []).Any(m => m.Id == change.MarketId && m.OpenToPlayers && m.Legality == TradeLegality.Legal) ? InCombat(state, id) ? "use_combat_command" : null : "economy_market_unknown",
            _ => "forbidden"
        };
    }
    // Cirurgia, defeito e catálogo são do mestre. Quem controla a ficha só usa o que já está instalado nela.
    private static string? CyberPermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.CyberChange is not { } change) return "invalid_cyber_command";
        if (AccessPolicy.IsGameMaster(state, actor)) return null;
        if (command.TargetId is not { } id || change.CharacterId != id || state.Characters.All(c => c.Id != id) || !AccessPolicy.CanControl(state, actor, id)) return "forbidden";
        return change != new CyberChange(CyberAction.Use, change.Reason, id, UnitId: change.UnitId, PayWithEnergy: change.PayWithEnergy) ? "forbidden" : InCombat(state, id) ? "use_combat_command" : null;
    }
    private static string EconomyFingerprint(CampaignState state, Guid character) => JsonSerializer.Serialize(new
    {
        Wallet = (state.Economy?.Wallets ?? []).FirstOrDefault(w => w.CharacterId == character),
        Debts = (state.Economy?.Debts ?? []).Where(d => d.CharacterId == character),
        Transactions = (state.Economy?.Transactions ?? []).Count(t => t.CharacterId == character)
    });

    // Preço exato antes de confirmar, sem reservar unidade nem encostar em saldo.
    public async Task<Result<EconomyQuote>> QuoteEconomy(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        if (EconomyPermission(tx.State, actor.Id, command) is { } error) return Result<EconomyQuote>.Fail(error);
        if (CommandEnvelopeError(command) is { } envelope) return Result<EconomyQuote>.Fail(envelope);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id);
        if (command.ExpectedRevision != (gm ? tx.State.Revision : tx.State.Characters.Single(c => c.Id == command.TargetId).Revision)) return Result<EconomyQuote>.Fail("stale_revision");
        var quote = EconomyEngine.Price(tx.State, command.EconomyChange!);
        if (gm) return quote;
        // A composição do preço conta sobre estoque e marca; quem compra vê só quanto custa.
        return quote.IsSuccess ? Result<EconomyQuote>.Success(new(quote.Value!.MarketId, quote.Value.ModelId, quote.Value.ModelVersion, quote.Value.Day, quote.Value.UnitPrice, quote.Value.Total, quote.Value.Quantity, 0, 0, 0, 0, 0, 0, 0))
            : Result<EconomyQuote>.Fail("economy_price_unavailable");
    }

    // O que o avanço faria, para o mestre conferir antes. Nada é gravado.
    public async Task<Result<EconomyView>> PreviewEconomy(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        if (!AccessPolicy.IsMember(tx.State, actor.Id)) return Result<EconomyView>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Result<EconomyView>.Fail("forbidden");
        if (CommandEnvelopeError(command) is { } envelope || command.EconomyChange is null) return Result<EconomyView>.Fail("invalid_economy_command");
        if (command.ExpectedRevision != tx.State.Revision) return Result<EconomyView>.Fail("stale_revision");
        var result = EconomyEngine.Apply(tx.State, command.CommandId, command.EconomyChange);
        return result.IsSuccess ? Result<EconomyView>.Success(EconomyEngine.Project(result.Value!, true, _ => true)!) : Result<EconomyView>.Fail(result.Error!);
    }
    private static string? ResourcePermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.ResourceChange is not { } change) return "invalid_resource_command";
        var gm = AccessPolicy.IsGameMaster(state, actor);
        if (gm && change.Action == ResourceAction.Rest && (change.Rest?.Participants ?? []).Any(p => InCombat(state, p.CharacterId))) return "combat_rest_unavailable";
        if (gm && change.Action == ResourceAction.AdvanceTime && (state.Encounters ?? []).Any(e => e.Started && !e.Ended && !e.RoundDue)) return "use_combat_command";
        if (ResourceEngine.IsGlobal(change.Action)) return gm ? null : "forbidden";
        var permission = SheetPermission(state, actor, command.TargetId); if (permission is not null) return permission;
        if (!gm)
        {
            if (change.Action is not (ResourceAction.Pay or ResourceAction.AllocatePassive or ResourceAction.PrepareEnergy) || change.Configuration is not null || change.Health is not null
                || change.Effect is not null || change.Rest is not null || change.Approvals is not null || change.Seconds != 0 || change.Reason is not null || change.Balance is not null || change.Overloads is not null || change.Exposure is not null) return "forbidden";
            var policies = state.Characters.Single(c => c.Id == command.TargetId).Sheet?.Resources?.Policies ?? [];
            if (change.PolicyIds?.Any(id => !policies.Any(p => p.Id == id && p.KnownToController)) == true) return "energy_policy_unavailable";
        }
        return null;
    }
    private static Result<CampaignState> ApplyResourceCommand(CampaignState state, Guid actor, CampaignCommand command)
    {
        var change = command.ResourceChange!;
        return change.Action == ResourceAction.Pay
            ? ResourceEngine.Apply(state, command.CommandId, command.TargetId, change,
                new VitalPaymentProvenance(state.Id, actor, command.CommandId))
            : ResourceEngine.Apply(state, command.CommandId, command.TargetId, change);
    }

    public async Task<Result<CampaignView>> PreviewResources(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var permission = ResourcePermission(tx.State, actor.Id, command);
        if (permission is not null) return Result<CampaignView>.Fail(permission);
        var paused = PauseGuard(tx.State, actor.Id, command); if (paused is not null) return Result<CampaignView>.Fail(paused);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id);
        var expected = gm ? tx.State.Revision : tx.State.Characters.Single(c => c.Id == command.TargetId).Revision;
        if (command.ExpectedRevision != expected) return Result<CampaignView>.Fail("stale_revision");
        var result = ApplyResourceCommand(tx.State, actor.Id, command);
        return result.IsSuccess ? Result<CampaignView>.Success(AccessPolicy.Project(result.Value!, actor.Id)!) : Result<CampaignView>.Fail(result.Error!);
    }
    private static string? SheetPermission(CampaignState state, Guid actor, Guid? id)
    {
        var character = state.Characters.Find(c => c.Id == id);
        if (character is null || !AccessPolicy.CanView(state, actor, character)) return "not_found";
        return AccessPolicy.CanControl(state, actor, character.Id) ? null : "forbidden";
    }
    private static Result<SheetState> ApplySheet(CharacterRecord character, SheetChange change, bool gm, CampaignState state, Guid commandId)
    {
        if (change.Action == SheetAction.AdministrativeRebalance)
            return GenerationAdministrativeEdit.Prepare(state, character.Id, change, gm);
        if (change.Action == SheetAction.AcquireTalent && (state.TalentCatalog ?? []).FirstOrDefault(t => t.Id == change.TalentId) is { } candidate
            && SheetCatalog.IsPublishedTalent(candidate) && !TalentExecutorRules.Authorized(state, candidate)) return Result<SheetState>.Fail("talent_executor_authorization_required");
        if (change.LevelExperience != 0) return Result<SheetState>.Fail(gm ? "general_experience_retired" : "forbidden");
        if (VoxLearningRules.IsAction(change.Action)) return VoxLearningRules.Prepare(state, character.Id, change, gm);
        if (change.Action == SheetAction.AwardLearning)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (change.Lesson is not { PercentagePoints: > 0 and <= 1000 } lesson || character.Sheet is null || change.MasteryId is not { } learned || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.AwardLearning, MasteryId: learned, Reason: change.Reason, Lesson: lesson)) return Result<SheetState>.Fail("invalid_mastery_learning_basis");
            return MasteryLearningAwards.Learn(state, character.Id, character.Sheet, learned, lesson.PercentagePoints, MasteryLearningUnit.PercentagePoints, null, lesson.Formal);
        }
        if (change.MasteryInvestments is not null || change.TalentInvestments is not null) return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Lesson is not null) return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.VoxDefinition is not null) return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Survival is not null && change.Action != SheetAction.SetSurvival)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Disclosure is not null && change.Action != SheetAction.SetDisclosure)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.AvatarMoment is not null && change.Action != SheetAction.AcquireAvatar)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if ((change.TargetHybridStage is not null || change.AcceptanceCapacities is not null) && change.Action != SheetAction.AdvanceHybridStage)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.AdvanceHybridStage)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (InCombat(state, character.Id) || !TableRules.SafeBoundary(state))
                return Result<SheetState>.Fail("hybrid_stage_transition_unavailable");
        }
        if (change.Action == SheetAction.AcquireAvatar)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (InCombat(state, character.Id) || !TableRules.SafeBoundary(state))
                return Result<SheetState>.Fail("avatar_acquisition_unavailable");
            if (string.IsNullOrWhiteSpace(change.AvatarMoment) || string.IsNullOrWhiteSpace(change.Reason)
                || change != new SheetChange(SheetAction.AcquireAvatar, Reason: change.Reason, AvatarMoment: change.AvatarMoment))
                return Result<SheetState>.Fail("invalid_avatar_acquisition");
            return character.Sheet is null ? Result<SheetState>.Fail("sheet_not_initialized")
                : AvatarAcquisitionRules.Prepare(character.Sheet, new(commandId, change.AvatarMoment, change.Reason),
                    SheetCatalog.AllMasteries(state));
        }
        if (change.RacialIdentity is not null && change.Action != SheetAction.RecordRacialIdentity)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.AscensionUsage is not null && change.Action != SheetAction.RecordAscensionUsage)
            return Result<SheetState>.Fail(gm ? "invalid_command" : "forbidden");
        if (change.Action == SheetAction.RecordInactiveAscension)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (InCombat(state, character.Id) || !TableRules.SafeBoundary(state))
                return Result<SheetState>.Fail("ascension_form_record_unavailable");
        }
        if (change.Action == SheetAction.RecordAscensionUsage)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (InCombat(state, character.Id) || !TableRules.SafeBoundary(state))
                return Result<SheetState>.Fail("ascension_usage_record_unavailable");
        }
        if (change.Action == SheetAction.RecordRacialIdentity)
        {
            if (!gm) return Result<SheetState>.Fail("forbidden");
            if (InCombat(state, character.Id) || !TableRules.SafeBoundary(state))
                return Result<SheetState>.Fail("racial_identity_record_unavailable");
        }
        if (change.Action == SheetAction.Initialize)
            return !gm ? Result<SheetState>.Fail("forbidden") : character.Sheet is not null ? Result<SheetState>.Fail("sheet_already_initialized")
                : Result<SheetState>.Success(SheetRules.Create());
        return character.Sheet is null ? Result<SheetState>.Fail("sheet_not_initialized")
            : SheetRules.Change(character.Sheet, change, gm, state.TalentCatalog ?? [], state.MasteryRankCosts, SheetCatalog.AllMasteries(state));
    }
    public async Task<Result<SheetView>> PreviewSheet(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        var error = SheetPermission(tx.State, actor.Id, command.TargetId);
        if (error is not null) return Result<SheetView>.Fail(error);
        var paused = PauseGuard(tx.State, actor.Id, command); if (paused is not null) return Result<SheetView>.Fail(paused);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id); var character = tx.State.Characters.Find(c => c.Id == command.TargetId)!;
        if (command.ExpectedRevision != (gm ? tx.State.Revision : character.Revision)) return Result<SheetView>.Fail("stale_revision");
        if (command.SheetChange is null) return Result<SheetView>.Fail("invalid_command");
        var result = ApplySheet(character, command.SheetChange, gm, tx.State, command.CommandId);
        return result.IsSuccess ? Result<SheetView>.Success(SheetRules.Project(result.Value!, gm, campaign: tx.State)) : Result<SheetView>.Fail(result.Error!);
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    // L01.3b–L01.5 gravavam o novo vínculo nulo no JSON de comandos temporais.
    // Aceitar também esse fingerprint exato, sem alterar recibos nem ignorar parâmetros.
    private static readonly JsonSerializerOptions TransitionalTimedEffectJson = CreateTransitionalTimedEffectJson();
    private static JsonSerializerOptions CreateTransitionalTimedEffectJson()
    {
        var resolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(TimedResourceEffect))
                info.Properties.Single(p => p.Name == nameof(TimedResourceEffect.ManifestationInstanceId)).ShouldSerialize = (_, _) => true;
        });
        return new JsonSerializerOptions { TypeInfoResolver = resolver };
    }
    // A primeira F1 gravava o valor da recompensa como número JSON. Mesmo comando, mesmo valor, só outra grafia:
    // o fingerprint histórico é refeito por inteiro, então qualquer outra diferença continua sendo conflito.
    private static readonly JsonSerializerOptions NumericRewardJson = CreateNumericRewardJson();
    private static JsonSerializerOptions CreateNumericRewardJson()
    {
        var resolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(CombatReward))
                info.Properties.Single(p => p.Name == nameof(CombatReward.Amount)).CustomConverter = System.Text.Json.Serialization.Metadata.JsonMetadataServices.DecimalConverter;
        });
        return new JsonSerializerOptions { TypeInfoResolver = resolver };
    }
    private static bool ReceiptMatches(CampaignReceipt receipt, CampaignCommand command, string fingerprint) =>
        receipt.Fingerprint == fingerprint || (command.Action == CampaignAction.Resources
            && command.ResourceChange is { Action: ResourceAction.RegisterTimedEffect, Effect: { ManifestationInstanceId: null } }
            && receipt.Fingerprint == Hash(JsonSerializer.Serialize(command, TransitionalTimedEffectJson)))
        || (command.Action == CampaignAction.Combat && command.CombatChange is { Action: CombatAction.Create, Reward: not null }
            && receipt.Fingerprint == Hash(JsonSerializer.Serialize(command, NumericRewardJson)));

    public async Task<Result<CampaignAck>> Execute(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        var state = tx.State;
        var previous = state with
        {
            Characters = state.Characters.ToList(),
            Members = state.Members.ToList(),
            Access = state.Access.ToList(),
            Grants = state.Grants.ToList(),
            Entries = state.Entries.ToList(),
            Knowledge = state.Knowledge.ToList(),
            Notifications = state.Notifications.ToList(),
            Audit = state.Audit.ToList(),
            Invites = state.Invites.ToList()
        };
        var gm = AccessPolicy.IsGameMaster(state, actor.Id);
        var character = state.Characters.Find(c => c.Id == command.TargetId);
        var accepting = command.Action == CampaignAction.AcceptInvite;
        if (!accepting && !AccessPolicy.IsMember(state, actor.Id)) return Result<CampaignAck>.Fail("not_found");
        // Uma reação já aplicada fecha a própria janela; repetir o envio depois de uma queda deve devolver o recibo, não uma recusa.
        // Só enquanto a pessoa ainda controla quem agiu: revogação continua valendo.
        if ((command.CombatChange?.ActorId ?? command.ArenaChange?.ActorId) is { } acting && command.Action is CampaignAction.Combat or CampaignAction.Arena
            && AccessPolicy.CanControl(state, actor.Id, acting) && CommandEnvelopeError(command) is null
            && await tx.FindReceipt(actor.Id, command.CommandId, ct) is { } repeated && ReceiptMatches(repeated, command, Hash(JsonSerializer.Serialize(command))))
            return Result<CampaignAck>.Success(repeated.Ack);
        if (command.Action == CampaignAction.Table)
        {
            var permission = TablePermission(state, actor.Id, command); if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Arena)
        {
            var permission = ArenaPermission(state, actor.Id, command); if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Combat)
        {
            var permission = CombatPermission(state, actor.Id, command); if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Assets)
        {
            var permission = AssetPermission(state, actor.Id, command);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Economy)
        {
            var permission = EconomyPermission(state, actor.Id, command); if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Cybernetics)
        {
            var permission = CyberPermission(state, actor.Id, command); if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Check)
        {
            // A pessoa rola pelo próprio personagem; o alvo, quando existe, precisa ser alguém que ela vê.
            if (command.CheckChange is not { } check || command.TargetId != check.CharacterId || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.Check, TargetId: check.CharacterId, CheckChange: check)) return Result<CampaignAck>.Fail("invalid_command");
            var permission = SheetPermission(state, actor.Id, check.CharacterId); if (permission is not null) return Result<CampaignAck>.Fail(permission);
            if (check.OpponentId is { } other && (state.Characters.Find(c => c.Id == other) is not { } seen || !AccessPolicy.CanView(state, actor.Id, seen))) return Result<CampaignAck>.Fail("not_found");
        }
        else if (command.Action == CampaignAction.Ritual)
        {
            if (command.RitualChange is not { } ritual || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.Ritual, TargetId: ritual.CharacterId, RitualChange: ritual)) return Result<CampaignAck>.Fail("invalid_command");
            if (!gm && ritual.CharacterId is null) return Result<CampaignAck>.Fail("forbidden");
            if (ritual.CharacterId is not null && SheetPermission(state, actor.Id, ritual.CharacterId) is { } refused) return Result<CampaignAck>.Fail(refused);
            // Quem doa ou recebe precisa ser alguém que a pessoa vê; o acordo entre eles é da mesa, e quem conclui é o mestre.
            if (new[] { ritual.DonorId, ritual.ReceiverId }.Any(other => other is not null && (state.Characters.Find(c => c.Id == other) is not { } seen || !AccessPolicy.CanView(state, actor.Id, seen)))) return Result<CampaignAck>.Fail("not_found");
        }
        else if (command.Action == CampaignAction.Resources)
        {
            var permission = ResourcePermission(state, actor.Id, command);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.ChangeSheet)
        {
            var permission = SheetPermission(state, actor.Id, command.TargetId);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
            if (command.SheetChange is null) return Result<CampaignAck>.Fail("invalid_command");
            if (!gm && (command.SheetChange.Action is not (SheetAction.Allocate or SheetAction.BuyMastery or SheetAction.AcquireTalent or SheetAction.FinishAllocation)
                || command.SheetChange.Secrets is not null || command.SheetChange.CurrentHp is not null || command.SheetChange.CurrentEnergy is not null)) return Result<CampaignAck>.Fail("forbidden");
        }
        else if (command.Action == CampaignAction.EditCharacter)
        {
            if (character is null || !AccessPolicy.CanView(state, actor.Id, character)) return Result<CampaignAck>.Fail("not_found");
            if (!AccessPolicy.CanControl(state, actor.Id, character.Id)) return Result<CampaignAck>.Fail("forbidden");
            if (!gm && (command.Name is not null || command.PublicNotes is not null || command.GmNotes is not null || command.ShortcutId is not null || command.CampaignVisible is not null || command.ClearShortcut))
                return Result<CampaignAck>.Fail("forbidden");
        }
        else if (!accepting && !gm) return Result<CampaignAck>.Fail("forbidden");
        if (!gm && command.Action is CampaignAction.Resources or CampaignAction.Assets && InCombat(state, command.TargetId)
            && !(command.Action == CampaignAction.Assets && (ReleaseCommand(command.AssetChange) || ImpositionCommand(command.AssetChange)))) return Result<CampaignAck>.Fail("use_combat_command");
        if (CommandEnvelopeError(command) is { } envelopeError) return Result<CampaignAck>.Fail(envelopeError);
        var fingerprint = Hash(JsonSerializer.Serialize(command));
        var receipt = await tx.FindReceipt(actor.Id, command.CommandId, ct);
        if (receipt is not null)
            return ReceiptMatches(receipt, command, fingerprint) ? Result<CampaignAck>.Success(receipt.Ack) : Result<CampaignAck>.Fail("idempotency_conflict");
        var paused = PauseGuard(state, actor.Id, command); if (paused is not null) return Result<CampaignAck>.Fail(paused);
        var expected = command.Action == CampaignAction.Arena ? ArenaProjection.Revision(state, actor.Id) : command.Action == CampaignAction.Combat ? CombatProjection.Revision(state, actor.Id, command.CombatChange!.EncounterId)
            : command.Action == CampaignAction.Assets ? AssetRevision(state, actor.Id, command)
            : command.Action is (CampaignAction.EditCharacter or CampaignAction.ChangeSheet or CampaignAction.Resources or CampaignAction.Economy or CampaignAction.Cybernetics or CampaignAction.Check or CampaignAction.Ritual) && !gm ? character!.Revision : state.Revision;
        if (!accepting && command.ExpectedRevision != expected) return Result<CampaignAck>.Fail("stale_revision");
        // Private metadata has no combat, resource, sheet, or public projection reconciliation side effects.
        if (command.Action == CampaignAction.SetMasteryAptitude)
        {
            var aptitude = MasteryAptitudeAuthority.Apply(state, actor.Id, command, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
            if (!aptitude.IsSuccess) return Result<CampaignAck>.Fail(aptitude.Error!);
            var next = aptitude.Value! with { Revision = checked(state.Revision + 1), Audit = state.Audit.ToList() };
            next.Audit.Add(new(Guid.NewGuid(), next.Revision, actor.Id, command.Action.ToString(), command.TargetId, clock.GetUtcNow(),
                Reason: command.Reason, CommandId: command.CommandId));
            var privateAck = new CampaignAck(command.CommandId);
            await tx.Commit(next, actor.Id, command, new(fingerprint, privateAck), ct);
            return Result<CampaignAck>.Success(privateAck);
        }
        Guid? created = null; Guid? auditTarget = command.TargetId; string? protectedCode = null; string? auditDetail = null;
        var now = clock.GetUtcNow();
        switch (command.Action)
        {
            case CampaignAction.Table:
                var prepared = await PrepareTable(tx, state, command.CommandId, command.TableChange!, ct);
                if (!prepared.IsSuccess) return Result<CampaignAck>.Fail(prepared.Error!);
                if (command.TableChange!.Approval != prepared.Value!.Preview.Approval) return Result<CampaignAck>.Fail("table_preview_required");
                state = prepared.Value.State;
                auditTarget = command.TableChange.CharacterId ?? auditTarget;
                auditDetail = string.Join("\n", prepared.Value.Preview.Changes);
                foreach (var old in previous.Characters)
                {
                    var index = state.Characters.FindIndex(c => c.Id == old.Id); var next = state.Characters[index];
                    if (AssetProjection.CharacterFingerprint(previous, old.Id) != AssetProjection.CharacterFingerprint(state, old.Id)
                        || JsonSerializer.Serialize(old.Sheet is null ? null : SheetRules.Project(old.Sheet, false, previous.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(next.Sheet is null ? null : SheetRules.Project(next.Sheet, false, state.Timeline?.Seconds ?? 0)))
                        state.Characters[index] = next with { Revision = checked(old.Revision + 1) };
                }
                break;
            case CampaignAction.Arena:
                var arenaResult = ApplyArena(state, actor.Id, command); if (!arenaResult.IsSuccess) return Result<CampaignAck>.Fail(arenaResult.Error!); state = arenaResult.Value!;
                foreach (var old in previous.Characters)
                {
                    var index = state.Characters.FindIndex(c => c.Id == old.Id); var next = state.Characters[index];
                    if (old.Sheet is not null && next.Sheet is not null && JsonSerializer.Serialize(SheetRules.Project(old.Sheet, false, previous.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(next.Sheet, false, state.Timeline?.Seconds ?? 0)))
                        state.Characters[index] = next with { Revision = checked(old.Revision + 1) };
                }
                break;
            case CampaignAction.Combat:
                var controllerSalvoCommit = !gm && command.CombatChange!.Action == CombatAction.DeclareStrahlSalvo;
                var controllerVariantCommit = !gm && command.CombatChange!.Action == CombatAction.DeclareStrahlVariant;
                var combatChange = command.CombatChange!;
                if (controllerVariantCommit)
                {
                    var allocation = StrahlVariantAccess.ResolveAllocation(state, combatChange);
                    if (!allocation.IsSuccess) return Result<CampaignAck>.Fail("strahl_variant_confirmation_unavailable");
                    combatChange = allocation.Value!;
                }
                var controllerRacial = !gm && combatChange.Action is (CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption);
                var controllerTrwanie = !gm && combatChange.Action is (CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie);
                var controllerHartowanie = !gm && combatChange.Action is (CombatAction.ActivateHartowanie or CombatAction.DeactivateHartowanie);
                var combatValidation = CombatEngine.Validate(state, combatChange);
                if (!combatValidation.IsSuccess) return Result<CampaignAck>.Fail(controllerSalvoCommit ? "strahl_salvo_confirmation_unavailable" : controllerVariantCommit ? "strahl_variant_confirmation_unavailable" : controllerHartowanie ? "hartowanie_unavailable" : controllerTrwanie ? "trwanie_unavailable" : controllerRacial ? "racial_capability_unavailable" : combatValidation.Error!);
                var combat = CombatEngine.Apply(state, command.CommandId, combatChange, combatChange.Action == CombatAction.Create ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) : null);
                if (!combat.IsSuccess) return Result<CampaignAck>.Fail(controllerSalvoCommit ? "strahl_salvo_confirmation_unavailable" : controllerVariantCommit ? "strahl_variant_confirmation_unavailable" : controllerHartowanie ? "hartowanie_unavailable" : controllerTrwanie ? "trwanie_unavailable" : controllerRacial ? "racial_capability_unavailable" : combat.Error!);
                state = combat.Value!;
                foreach (var oldCharacter in previous.Characters)
                {
                    var i = state.Characters.FindIndex(c => c.Id == oldCharacter.Id); var next = state.Characters[i];
                    if (AssetProjection.CharacterFingerprint(previous, oldCharacter.Id) != AssetProjection.CharacterFingerprint(state, oldCharacter.Id)
                        || oldCharacter.Sheet is not null && next.Sheet is not null && JsonSerializer.Serialize(SheetRules.Project(oldCharacter.Sheet, false, previous.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(next.Sheet, false, state.Timeline?.Seconds ?? 0)))
                        state.Characters[i] = next with { Revision = checked(oldCharacter.Revision + 1) };
                }
                break;
            case CampaignAction.Assets:
                var assets = AssetEngine.Apply(state, command.CommandId, ResolveControllerRelease(state, command.AssetChange!, gm), now);
                if (!assets.IsSuccess) return Result<CampaignAck>.Fail(!gm && ImpositionCommand(command.AssetChange) ? "imposition_unavailable" : !gm && ReleaseCommand(command.AssetChange) ? "relic_release_unavailable" : assets.Error!);
                var nextAssets = MasteryLearningAwards.Observe(state, SurvivalRules.Settle(state, assets.Value!));
                foreach (var old in state.Characters)
                {
                    var index = nextAssets.Characters.FindIndex(c => c.Id == old.Id); var next = nextAssets.Characters[index];
                    var inventoryChanged = AssetProjection.CharacterFingerprint(state, old.Id) != AssetProjection.CharacterFingerprint(nextAssets, old.Id);
                    if (inventoryChanged || old.Sheet is not null && next.Sheet is not null && JsonSerializer.Serialize(SheetRules.Project(old.Sheet, false, state.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(next.Sheet, false, nextAssets.Timeline?.Seconds ?? 0)))
                        nextAssets.Characters[index] = next with { Revision = checked(old.Revision + 1) };
                }
                state = nextAssets; break;
            case CampaignAction.Cybernetics:
                var cybernetics = CyberneticsEngine.Apply(state, command.CommandId, command.CyberChange!);
                if (!cybernetics.IsSuccess) return Result<CampaignAck>.Fail(cybernetics.Error!);
                // Implante e HP fecham juntos: gravar só o modificador esconderia do acerto final que o máximo mudou.
                var operated = AttributeBonusRules.Settle(cybernetics.Value!, cybernetics.Value!);
                // O corpo faz parte da ficha: mudou, a leitura antiga de quem a controla envelhece.
                state = operated with { Characters = operated.Characters.Select(c => JsonSerializer.Serialize(CyberneticsRules.Body(state, c.Id)) != JsonSerializer.Serialize(CyberneticsRules.Body(operated, c.Id)) ? c with { Revision = checked(c.Revision + 1) } : c).ToList() };
                auditTarget = command.CyberChange!.CharacterId ?? auditTarget; break;
            case CampaignAction.Check:
                var check = CheckRules.Apply(state, command.CommandId, command.CheckChange!, gm, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
                if (!check.IsSuccess) return Result<CampaignAck>.Fail(check.Error!);
                state = check.Value! with { Characters = [.. check.Value!.Characters.Select(c => c.Id == command.TargetId ? c with { Revision = checked(c.Revision + 1) } : c)] }; break;
            case CampaignAction.Ritual:
                var ritualResult = RitualRules.Apply(state, command.CommandId, command.RitualChange!, gm);
                if (!ritualResult.IsSuccess) return Result<CampaignAck>.Fail(ritualResult.Error!);
                // Quem conduz e quem ganhou ou perdeu Energy: a leitura antiga da ficha envelhece.
                state = ritualResult.Value! with { Characters = [.. ritualResult.Value!.Characters.Select(c => c.Id == command.TargetId || !ReferenceEquals(c.Sheet, state.Characters.Single(o => o.Id == c.Id).Sheet) ? c with { Revision = checked(c.Revision + 1) } : c)] }; break;
            case CampaignAction.Economy:
                if (!gm && EconomyEngine.PlayerOrder(state, command.EconomyChange!) is { IsSuccess: false } order) return Result<CampaignAck>.Fail(order.Error!);
                var economy = EconomyEngine.Apply(state, command.CommandId, command.EconomyChange!);
                if (!economy.IsSuccess) return Result<CampaignAck>.Fail(gm || economy.Error is "economy_funds_short" or "economy_out_of_stock" or "economy_quote_changed" or "economy_payment_mismatch" or "economy_debt_invalid" or "economy_amount_invalid" or "economy_quantity_invalid" or "economy_overflow" or "reason_required" or "economy_character_unknown" ? economy.Error! : "economy_price_unavailable");
                // Dinheiro ou mochila que mudou envelhece a ficha: duas compras com a mesma leitura não passam as duas.
                var settled = economy.Value!;
                settled = settled with
                {
                    Characters = [.. settled.Characters.Select(c => AssetProjection.CharacterFingerprint(state, c.Id) != AssetProjection.CharacterFingerprint(settled, c.Id)
                        || EconomyFingerprint(state, c.Id) != EconomyFingerprint(settled, c.Id) ? c with { Revision = checked(c.Revision + 1) } : c)]
                };
                state = settled; auditTarget = command.EconomyChange!.CharacterId ?? auditTarget; break;
            case CampaignAction.Resources:
                var resources = ApplyResourceCommand(state, actor.Id, command);
                if (!resources.IsSuccess) return Result<CampaignAck>.Fail(resources.Error!);
                var nextResources = SurvivalRules.Settle(state, resources.Value!);
                foreach (var oldCharacter in state.Characters)
                {
                    var index = nextResources.Characters.FindIndex(c => c.Id == oldCharacter.Id); var nextCharacter = nextResources.Characters[index];
                    if (AssetProjection.CharacterFingerprint(state, oldCharacter.Id) != AssetProjection.CharacterFingerprint(nextResources, oldCharacter.Id)
                        || oldCharacter.Sheet is not null && nextCharacter.Sheet is not null
                        && JsonSerializer.Serialize(SheetRules.Project(oldCharacter.Sheet, false, state.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(nextCharacter.Sheet, false, nextResources.Timeline?.Seconds ?? 0)))
                        nextResources.Characters[index] = nextCharacter with { Revision = checked(oldCharacter.Revision + 1) };
                }
                state = nextResources; break;
            case CampaignAction.ImportMasteries:
                var definitions = command.MasteryCatalog;
                if (string.IsNullOrWhiteSpace(command.Reason) || definitions is null || definitions.Length > 200
                    || definitions.Any(d => d is null || string.IsNullOrWhiteSpace(d.Id) || d.Id.Length > 80 || string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 100 || string.IsNullOrWhiteSpace(d.Source) || !d.Public)
                    || definitions.Select(d => d.Id).Distinct().Count() != definitions.Length || definitions.Any(d => SheetCatalog.Masteries.Concat(RacialKnowledgeRules.Masteries).Any(existing => existing.Id == d.Id))) return Result<CampaignAck>.Fail("invalid_catalog");
                if (definitions.Any(d => (state.Assets?.Catalog?.Manifestations ?? []).Any(v => v.VoxOriginalCreatorId is not null && v.Access.MasteryId == d.Id)
                    || state.Characters.Any(c => c.Sheet?.VoxKnowledge?.Original?.MasteryId == d.Id)))
                    return Result<CampaignAck>.Fail("invalid_vox_original_catalog");
                if (state.Characters.Any(c => c.Sheet?.Masteries.Any(m => !SheetCatalog.Masteries.Concat(RacialKnowledgeRules.Masteries).Any(d => d.Id == m.GroupId) && !definitions.Any(d => d.Id == m.GroupId) && !VoxOriginalRules.OwnMastery(c.Sheet!, m.GroupId)) == true)) return Result<CampaignAck>.Fail("acquired_catalog_revision_pinned");
                if ((state.MasteryCatalog ?? []).Any(old => state.Characters.Any(c => c.Sheet?.Masteries.Any(m => m.GroupId == old.Id) == true)
                    && definitions.Any(next => next.Id == old.Id && JsonSerializer.Serialize(next) != JsonSerializer.Serialize(old)))) return Result<CampaignAck>.Fail("acquired_catalog_revision_pinned");
                state = state with { MasteryCatalog = definitions }; break;
            case CampaignAction.ChangeSheet:
                var changed = ApplySheet(character!, command.SheetChange!, gm, state, command.CommandId);
                if (!changed.IsSuccess) return Result<CampaignAck>.Fail(changed.Error!);
                var oldView = character!.Sheet is null ? "" : JsonSerializer.Serialize(SheetRules.Project(character.Sheet, false));
                var newSheet = changed.Value!;
                var sheetChanged = oldView != JsonSerializer.Serialize(SheetRules.Project(newSheet, false));
                if (sheetChanged && command.SheetChange!.Action != SheetAction.SetDisclosure)
                    newSheet = newSheet with
                    {
                        History = [.. newSheet.History ?? [], new(command.CommandId, command.SheetChange!.Action.ToString(),
                        character.Sheet?.Level ?? 1, newSheet.Level, command.SheetChange.LevelExperience, now)]
                    };
                state.Characters[state.Characters.IndexOf(character)] = character with { Sheet = newSheet, Revision = checked(character.Revision + (sheetChanged ? 1 : 0)) };
                state = SurvivalRules.Settle(previous, state); break;
            case CampaignAction.InstallReviewedStarterTalents:
                if (command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.InstallReviewedStarterTalents, Reason: command.Reason))
                    return Result<CampaignAck>.Fail("invalid_command");
                var starterCatalog = ReviewedStarterTalents.Install(state, actor.Id, command.Reason ?? "");
                if (!starterCatalog.IsSuccess) return Result<CampaignAck>.Fail(starterCatalog.Error!);
                state = starterCatalog.Value!; break;
            case CampaignAction.PrepareRacialCapabilities:
                if (command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.PrepareRacialCapabilities, TargetId: command.TargetId, Reason: command.Reason) || character is null)
                    return Result<CampaignAck>.Fail("invalid_command");
                var arsenalReady = RacialCapabilityPackage.Prepare(state, command.CommandId, character.Id, command.Reason ?? "", now);
                if (!arsenalReady.IsSuccess) return Result<CampaignAck>.Fail(arsenalReady.Error!);
                state = arsenalReady.Value!.State with { Characters = [.. arsenalReady.Value!.State.Characters.Select(c => c.Id == character.Id ? c with { Revision = checked(c.Revision + 1) } : c)] }; break;
            case CampaignAction.ImportTalents:
                if (command.TalentCatalog is null || string.IsNullOrWhiteSpace(command.Reason)) return Result<CampaignAck>.Fail("reason_required");
                var catalog = SheetCatalog.PrepareImport(state, command.TalentCatalog);
                if (!catalog.IsSuccess) return Result<CampaignAck>.Fail(catalog.Error!);
                state = state with { TalentRevisionHistoryIncomplete = SheetCatalog.HistoryIncomplete(state), TalentExecutorAuthorizations = TalentExecutorRules.PreserveLegacy(state), TalentRevisionHistory = SheetCatalog.HistoryAfterImport(state, command.TalentCatalog), TalentCatalog = command.TalentCatalog }; break;
            case CampaignAction.AuthorizeTalentExecutor:
            case CampaignAction.RevokeTalentExecutor:
                if (string.IsNullOrWhiteSpace(command.Reason) || command.TalentPin is null && command.Action == CampaignAction.RevokeTalentExecutor) return Result<CampaignAck>.Fail("reason_required");
                // Sem dizer qual, o mestre autoriza de uma vez todos os que o sistema sabe executar.
                if (command.TalentPin is null) { state = TalentExecutorRules.AuthorizeAll(state, actor.Id, command.Reason); break; }
                var authorization = TalentExecutorRules.SetAuthorization(state, command.TalentPin, actor.Id, command.Reason, command.Action == CampaignAction.AuthorizeTalentExecutor);
                if (!authorization.IsSuccess) return Result<CampaignAck>.Fail(authorization.Error!);
                state = authorization.Value!; break;
            case CampaignAction.SetMasteryCosts:
                if (string.IsNullOrWhiteSpace(command.Reason) || command.MasteryRankCosts is not { Length: 6 } || command.MasteryRankCosts[0] != 0 || command.MasteryRankCosts.Skip(1).Any(c => c < 1)) return Result<CampaignAck>.Fail("invalid_mastery_policy");
                state = state with { MasteryRankCosts = command.MasteryRankCosts }; break;
            case CampaignAction.CreateCharacter:
                if (string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                created = Guid.NewGuid();
                state.Characters.Add(new(created.Value, command.Name.Trim(), command.PublicNotes ?? "", "", command.GmNotes ?? "", command.CampaignVisible ?? false, null));
                break;
            case CampaignAction.EditCharacter:
                if (command.Name is not null && string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                if (gm && command.ShortcutId is { } link && !state.Characters.Any(c => c.Id == link && c.Id != character!.Id)) return Result<CampaignAck>.Fail("invalid_command");
                // Revisão do jogador só muda junto com os campos que ele pode observar.
                var publicChanged = command.Name is not null && command.Name != character!.Name || command.PublicNotes is not null && command.PublicNotes != character!.PublicNotes || command.PlayerNotes is not null && command.PlayerNotes != character!.PlayerNotes;
                state.Characters[state.Characters.IndexOf(character!)] = character! with
                {
                    Name = command.Name?.Trim() ?? character!.Name,
                    PublicNotes = command.PublicNotes ?? character!.PublicNotes,
                    PlayerNotes = command.PlayerNotes ?? character!.PlayerNotes,
                    GmNotes = command.GmNotes ?? character!.GmNotes,
                    ShortcutId = gm && command.ClearShortcut ? null : gm ? command.ShortcutId ?? character!.ShortcutId : character!.ShortcutId,
                    CampaignVisible = gm ? command.CampaignVisible ?? character!.CampaignVisible : character!.CampaignVisible,
                    Revision = checked(character!.Revision + (publicChanged ? 1 : 0))
                };
                break;
            case CampaignAction.SetPowerIndexDisclosure:
                var disclosure = GenerationPowerIndexDisclosures.Apply(state, actor.Id, command);
                if (!disclosure.IsSuccess) return Result<CampaignAck>.Fail(disclosure.Error!);
                state = disclosure.Value!;
                var disclosureChange = command.PowerIndexDisclosure!;
                auditDetail = (disclosureChange.Enabled ? "Enabled: " : "Revoked: ") + disclosureChange.ProfileFingerprint;
                break;
            case CampaignAction.AssignCharacter:
            case CampaignAction.GrantVisibility:
            case CampaignAction.RevokeCharacter:
                if (character is null || command.UserId is not { } user || !state.Members.Any(m => m.UserId == user && m.Role == CampaignRole.Player)) return Result<CampaignAck>.Fail("invalid_command");
                state.Access.RemoveAll(a => a.CharacterId == character.Id && a.UserId == user);
                state.Grants.RemoveAll(g => g.CharacterId == character.Id && g.UserId == user);
                state = GenerationPowerIndexDisclosures.Remove(state, user, character.Id);
                if (command.Action == CampaignAction.AssignCharacter) state.Access.Add(new(character.Id, user, true));
                if (command.Action == CampaignAction.GrantVisibility) state.Grants.Add(new(character.Id, user));
                state.Notifications.Add(new(Guid.NewGuid(), user, character.Id, "Acesso à ficha atualizado."));
                break;
            case CampaignAction.RemoveMember:
                if (command.UserId is not { } removed || !state.Members.Any(m => m.UserId == removed && m.Role == CampaignRole.Player)) return Result<CampaignAck>.Fail("invalid_command");
                state.Members.RemoveAll(m => m.UserId == removed);
                state.Access.RemoveAll(a => a.UserId == removed); state.Grants.RemoveAll(g => g.UserId == removed);
                state = GenerationPowerIndexDisclosures.Remove(state, removed);
                state.Knowledge.RemoveAll(k => k.UserId == removed); state.Notifications.RemoveAll(n => n.RecipientId == removed);
                break;
            case CampaignAction.CreateEntry:
                if (string.IsNullOrWhiteSpace(command.Name) || command.Body is null) return Result<CampaignAck>.Fail("invalid_command");
                created = Guid.NewGuid(); state.Entries.Add(new(created.Value, command.Surface, command.Name.Trim(), command.Body, command.CampaignVisible ?? false));
                break;
            case CampaignAction.GrantKnowledge:
            case CampaignAction.RevokeKnowledge:
                if (command.TargetId is not { } entry || !state.Entries.Any(e => e.Id == entry) || command.UserId is not { } learner || !state.Members.Any(m => m.UserId == learner)) return Result<CampaignAck>.Fail("invalid_command");
                state.Knowledge.RemoveAll(k => k.EntryId == entry && k.UserId == learner);
                if (command.Action == CampaignAction.GrantKnowledge) state.Knowledge.Add(new(entry, learner));
                break;
            case CampaignAction.EditEntry:
                var existingEntry = state.Entries.Find(e => e.Id == command.TargetId);
                if (existingEntry is null) return Result<CampaignAck>.Fail("not_found");
                if (command.Name is not null && string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                state.Entries[state.Entries.IndexOf(existingEntry)] = existingEntry with
                {
                    Title = command.Name?.Trim() ?? existingEntry.Title,
                    Body = command.Body ?? existingEntry.Body,
                    CampaignVisible = command.CampaignVisible ?? existingEntry.CampaignVisible
                };
                break;
            case CampaignAction.CreateInvite:
                if (string.IsNullOrWhiteSpace(command.Email) || !System.Net.Mail.MailAddress.TryCreate(command.Email, out var email)) return Result<CampaignAck>.Fail("invalid_command");
                var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                created = Guid.NewGuid(); protectedCode = codes.Protect(code);
                state.Invites.Add(new(created.Value, email.Address.ToLowerInvariant(), Hash(code), now.AddDays(2), false));
                break;
            case CampaignAction.AcceptInvite:
                var invite = state.Invites.Find(i => !i.Used && i.ExpiresAt > now && i.Email == actor.Email.ToLowerInvariant() && i.TokenHash == Hash(command.InviteCode ?? ""));
                if (invite is null) return Result<CampaignAck>.Fail("not_found");
                auditTarget = invite.Id;
                if (!AccessPolicy.IsMember(state, actor.Id)) state.Members.Add(new(actor.Id, CampaignRole.Player, actor.DisplayName));
                state.Invites[state.Invites.IndexOf(invite)] = invite with { Used = true };
                break;
            case CampaignAction.RevokeInvite:
                var revoked = state.Invites.Find(i => i.Id == command.TargetId);
                if (revoked is null) return Result<CampaignAck>.Fail("invalid_command");
                state.Invites[state.Invites.IndexOf(revoked)] = revoked with { Used = true }; break;
            case CampaignAction.RenameCampaign:
                if (string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                state = state with { Name = command.Name.Trim() }; break;
            default: return Result<CampaignAck>.Fail("invalid_command");
        }
        // Tirar ou quebrar uma peça pode baixar o HP. Vale antes das conferências abaixo, para que elas já vejam quem caiu; o tempo da mesa só conta no fim.
        state = AttributeBonusRules.Settle(state, state);
        state = VoxOriginalPassiveRules.Reconcile(state, command.CommandId);
        state = VoxRecitationRules.InterruptInvalid(state, command.CommandId);
        state = VoxRecitationRules.FreezeClocksOutsideWindow(state, now);
        state = HartowanieCombatRules.Reconcile(state);
        var trwanieReconciled = TrwanieCombatRules.Reconcile(state);
        if (!trwanieReconciled.IsSuccess) return Result<CampaignAck>.Fail(trwanieReconciled.Error!);
        state = RacialFallRules.AfterCause(RacialCapabilityRules.Reconcile(trwanieReconciled.Value!), command.CommandId);
        var priorityState = ReactionPriorityRules.Reconcile(state, command.CommandId);
        if (!priorityState.IsSuccess) return Result<CampaignAck>.Fail(priorityState.Error!);
        state = priorityState.Value!;
        // Correção devolve o placar salvo: a volta do HP não é dano nem cura.
        state = command.Action == CampaignAction.Table && command.TableChange!.Action == TableAction.Correct
            ? CombatScoreRules.Clear(state) : CombatScoreRules.Commit(previous, state);
        state = EconomyEngine.FollowClock(state);
        state = AttributeBonusRules.Settle(previous, state);
        state = CombatProjection.Refresh(previous, state);
        state = ArenaProjection.Refresh(previous, state);
        state = state with { Revision = checked(state.Revision + 1) };
        state.Audit.Add(new(Guid.NewGuid(), state.Revision, actor.Id, command.Action == CampaignAction.Table ? "Table." + command.TableChange!.Action : command.Action.ToString(), auditTarget ?? created, now, command.TableChange?.UserId ?? command.UserId, command.TableChange?.Reason ?? command.ArenaChange?.Reason ?? command.CombatChange?.Reason ?? command.AssetChange?.Reason ?? command.ResourceChange?.Reason ?? command.EconomyChange?.Reason ?? command.CyberChange?.Reason ?? command.SheetChange?.Reason ?? command.Reason,
            auditDetail ?? command.ArenaChange?.Action.ToString() ?? command.CombatChange?.Action.ToString() ?? command.AssetChange?.Action.ToString() ?? command.ResourceChange?.Action.ToString() ?? command.EconomyChange?.Action.ToString() ?? command.CyberChange?.Action.ToString() ?? command.SheetChange?.Action.ToString(),
            Arbitration: command.Action == CampaignAction.Assets ? command.AssetChange?.Arbitration : null, CommandId: command.CommandId));
        var ack = new CampaignAck(command.CommandId, created, protectedCode);
        if (TableRules.SafeBoundary(previous) && (Undone(command.Action.ToString()) || command.TableChange?.Action == TableAction.Correct))
            await tx.SaveCheckpoint(previous, new(previous.Revision, command.Action.ToString(), actor.Id, now), ct);
        await tx.Commit(state, actor.Id, command, new(fingerprint, ack), ct);
        return Result<CampaignAck>.Success(ack);
    }
}
public sealed class IdempotencyConflictException : Exception;
