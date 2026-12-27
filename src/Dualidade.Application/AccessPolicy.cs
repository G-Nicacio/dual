using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class AccessPolicy
{
    public static bool IsMember(CampaignState state, Guid actor) => state.Members.Any(m => m.UserId == actor);
    public static bool IsGameMaster(CampaignState state, Guid actor) => state.Members.Any(m => m.UserId == actor && m.Role == CampaignRole.GameMaster);
    private static bool HasAssignedControl(CampaignState state, Guid actor, Guid character) => IsGameMaster(state, actor)
        || IsMember(state, actor) && state.Access.Any(a => a.UserId == actor && a.CharacterId == character && a.Control);
    public static bool CanControl(CampaignState state, Guid actor, Guid character) => IsGameMaster(state, actor)
        || HasAssignedControl(state, actor, character)
        && state.Characters.FirstOrDefault(c => c.Id == character)?.Sheet?.Resurgence is not { RemainingIntegrity: > 0 };
    public static bool CanView(CampaignState state, Guid actor, CharacterRecord character) => IsMember(state, actor)
        && (IsGameMaster(state, actor) || character.CampaignVisible || state.Grants.Any(g => g.UserId == actor && g.CharacterId == character.Id)
            || state.Access.Any(a => a.UserId == actor && a.CharacterId == character.Id));
    public static bool CanKnow(CampaignState state, Guid actor, ProtectedEntry entry) => IsMember(state, actor)
        && (IsGameMaster(state, actor) || entry.CampaignVisible || state.Knowledge.Any(k => k.UserId == actor && k.EntryId == entry.Id));

    // Só a ficha privada do mestre diz quem cai e quem morre a 0 HP.
    private static SheetView WithSurvival(SheetView view, CampaignState state, Guid character) => view.Private is { } hidden
        ? view with { Private = hidden with { SurvivesAtZero = SurvivalRules.Survives(state, character) } } : view;

    public static CampaignView? Project(CampaignState state, Guid actor)
    {
        if (!IsMember(state, actor)) return null;
        var gm = IsGameMaster(state, actor);
        var visible = state.Characters.Where(c => CanView(state, actor, c)).ToArray();
        var characters = visible.Select(c => new CharacterView(c.Id, c.Name, c.PublicNotes,
            HasAssignedControl(state, actor, c.Id) ? c.PlayerNotes : null, gm ? c.GmNotes : null,
            c.ShortcutId is { } shortcut && visible.Any(v => v.Id == shortcut) ? shortcut : null,
            HasAssignedControl(state, actor, c.Id) ? c.Revision : 0, CanControl(state, actor, c.Id), gm ? c.CampaignVisible : null,
            HasAssignedControl(state, actor, c.Id) && c.Sheet is not null ? WithSurvival(SheetRules.Project(c.Sheet, gm, state.Timeline?.Seconds ?? 0, state), state, c.Id) : null)).ToArray();
        var knownTalents = (state.TalentCatalog ?? []).Where(t => gm || SheetCatalog.IsPublishedTalent(t)).ToArray();
        var executablePins = knownTalents.Length == 0 ? null : knownTalents.Where(t => TalentExecutorRules.Authorized(state, t))
            .Select(t => new DefinitionPin(t.Id, t.Version)).ToArray();
        return new(state.Id, state.Name, gm, gm ? state.Revision : null, characters,
            state.Entries.Where(e => CanKnow(state, actor, e)).Select(e => new EntryView(e.Id, e.Surface, e.Title, e.Body, gm ? e.CampaignVisible : null)).ToArray(),
            state.Notifications.Where(n => n.RecipientId == actor && (n.CharacterId is null || visible.Any(c => c.Id == n.CharacterId))).ToArray(),
            gm ? state.Members.Select(m => new MemberView(m.UserId, m.Role, m.DisplayName)).ToArray() : [],
            gm ? state.Invites.Select(i => new InviteView(i.Id, i.Email, i.ExpiresAt, i.Used)).ToArray() : [],
            (state.TalentCatalog ?? []).Where(t => gm || SheetCatalog.IsPublishedTalent(t)).ToArray(), state.MasteryRankCosts,
            [.. gm ? SheetCatalog.AllMasteries(state).Where(m => m.Public || RacialKnowledgeRules.ByMastery(m.Id) is not null)
                : SheetCatalog.Masteries.Concat(RacialKnowledgeRules.Masteries.Where(m => visible.Any(c => HasAssignedControl(state, actor, c.Id) && c.Sheet?.Masteries.Any(own => own.GroupId == m.Id) == true)))
                    .Concat((state.MasteryCatalog ?? []).Where(m => m.Public)).DistinctBy(m => m.Id)], ResourceTime.Project(state, actor, gm), AssetProjection.Project(state, actor, gm), CombatProjection.Project(state, actor), ArenaProjection.Project(state, actor),
            new(state.Table?.Paused ?? false, gm ? TableRules.SafeBoundary(state) : null, gm ? state.Table?.Corrections ?? [] : null), gm ? state.TalentRevisionHistory : null, gm ? state.TalentExecutorAuthorizations : null,
            executablePins, gm ? state.MasteryAptitudes : null, EconomyEngine.Project(state, gm, id => HasAssignedControl(state, actor, id)),
            CyberneticsEngine.Project(state, gm, id => HasAssignedControl(state, actor, id)),
            // O teste secreto e a dificuldade ficam com o mestre; o resultado é de quem rolou.
            (state.Checks ?? []).Where(c => gm || !c.Secret && HasAssignedControl(state, actor, c.CharacterId)).Select(c => gm ? c : c with { Difficulty = null, OpponentId = c.OpponentId is { } other && visible.Any(v => v.Id == other) ? other : null }).ToArray() is { Length: > 0 } checks ? checks : null,
            RitualRules.Project(state, gm, id => HasAssignedControl(state, actor, id)));
    }
}
