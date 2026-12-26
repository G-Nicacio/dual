using Dualidade.Domain;

namespace Dualidade.Rules;

// Parecer CCO/CEO de 26/12/2026, 4.1: quem não tem o sistema de sobrevivência morre ao chegar a 0 HP.
// A classificação é do mestre. Nível, VON ou nome nunca a concedem.
public static class SurvivalRules
{
    public static bool Valid(SurvivalPolicy? policy) => policy is null
        || policy.Category is { } category && Enum.IsDefined(category) || policy.Category is null && policy.Override is not null;

    public static bool ByDefault(SurvivalCategory category) => category is SurvivalCategory.Player or SurvivalCategory.Boss
        or SurvivalCategory.ImportantNpc or SurvivalCategory.ExceptionalWill;

    // Sem classificação registrada, só o controle por um jogador distingue personagem de jogador de NPC comum.
    public static SurvivalCategory Category(CampaignState state, Guid character) =>
        Policy(state, character)?.Category ?? (state.Access.Any(a => a.CharacterId == character && a.Control
            && state.Members.Any(m => m.UserId == a.UserId && m.Role == CampaignRole.Player))
            ? SurvivalCategory.Player : SurvivalCategory.CommonNpc);

    // A escolha individual do mestre vence a categoria nos dois sentidos.
    public static bool Survives(CampaignState state, Guid character) =>
        Policy(state, character)?.Override ?? ByDefault(Category(state, character));

    // Encontro iniciado antes desta regra termina como começou.
    public static bool Applies(CampaignState state, Guid character) => (state.Encounters ?? [])
        .FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == character)) is not { ZeroHpPolicy: false };

    // Imortalidade que impede a morte segue o fluxo que já existe; retorno incondicional não impede morrer.
    private static bool DeathPrevented(SheetState sheet) => sheet.Immortality is { } state && ImmortalityRules.Properties(state).DeathPrevented;

    public static bool DiesAtZero(CampaignState state, Guid character, SheetState sheet) =>
        !DeathPrevented(sheet) && Applies(state, character) && !Survives(state, character);

    // Fecha o comando: só quem caiu agora morre, uma vez. A regeneração vital ainda tem a sua janela no fim do turno.
    public static CampaignState Settle(CampaignState before, CampaignState after)
    {
        after = CombatResurgenceRules.ReleaseTrwanie(after);
        List<CharacterRecord>? next = null;
        for (var i = 0; i < after.Characters.Count; i++)
        {
            var character = after.Characters[i];
            if (character.Sheet is not { CurrentHp: 0, Resources.Health: { Life: LifeState.Dying, Frozen: false } } sheet
                || before.Characters.FirstOrDefault(c => c.Id == character.Id)?.Sheet?.Resources?.Health?.Life != LifeState.Alive
                || !DiesAtZero(after, character.Id, sheet) || AwaitsVitalRegeneration(after, character.Id)) continue;
            next ??= [.. after.Characters];
            next[i] = character with { Sheet = Kill(sheet) };
        }
        return next is null ? after : after with { Characters = next };
    }

    public static SheetState Kill(SheetState sheet)
    {
        var health = sheet.Resources!.Health! with { Life = LifeState.Dead };
        // O fato que derrubou é o mesmo que matou: a autoria fica nele, sem segundo golpe no placar.
        if (health.Journal is { Length: > 0 } journal && journal[^1].Life == LifeState.Dying)
            return sheet with { Resources = sheet.Resources with { Health = health with { Journal = [.. journal[..^1], journal[^1] with { Life = LifeState.Dead }] } } };
        return VitalJournal.Add(sheet with { Resources = sheet.Resources with { Health = health } }, new("zero-hp", VitalCause.Adjustment, 0, LifeState.Dead));
    }

    private static bool AwaitsVitalRegeneration(CampaignState state, Guid character) => (state.Encounters ?? [])
        .FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == character)) is { } encounter
        && RegenerationRules.Bind(state, encounter, character).IsSuccess;

    private static SurvivalPolicy? Policy(CampaignState state, Guid character) =>
        state.Characters.FirstOrDefault(c => c.Id == character)?.Sheet?.Survival;
}
