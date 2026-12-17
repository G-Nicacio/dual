using Dualidade.Domain;

namespace Dualidade.Rules;

// Política pura do Ressurgimento. Não concede nível, não cria ficha e não executa turno.
public static class RacialResurgencePeakPolicy
{
    public static Result<int> PeakLevel(SheetState sheet) => SheetRules.Class(sheet) switch
    {
        CharacterClass.Martial => Result<int>.Success(6),
        CharacterClass.Supernatural => Result<int>.Success(10),
        _ => Result<int>.Fail("resurgence_class_not_confirmed")
    };

    public static Result<decimal> UsableStock(SheetState sheet)
    {
        if (sheet.Secrets.EnergyStock is not { } stock || stock < 0)
            return Result<decimal>.Fail("energy_stock_not_recorded");
        // Mesma regra de arredondamento da reserva protegida ordinária.
        return Result<decimal>.Success(Math.Max(0, stock - Numbers.Ceil(.05m * stock)));
    }

    public static Result<Guid[]> Targets(CampaignState state, Encounter encounter, Guid actor)
    {
        if (!encounter.Started || encounter.Ended || encounter.Participants.FirstOrDefault(p => p.Profile.CharacterId == actor)?.Profile.Team is not { } team
            || string.IsNullOrWhiteSpace(team)) return Result<Guid[]>.Fail("resurgence_teams_not_confirmed");
        var enemies = new List<Guid>();
        var allies = new List<Guid>();
        foreach (var p in encounter.Participants.Where(p => p.Profile.CharacterId != actor))
        {
            var id = p.Profile.CharacterId;
            var health = state.Characters.FirstOrDefault(c => c.Id == id)?.Sheet?.Resources?.Health;
            if (health is null || health.Frozen || health.Life is not (LifeState.Alive or LifeState.Dying or LifeState.Dead))
                return Result<Guid[]>.Fail("resurgence_target_life_not_confirmed");
            if (health.Life == LifeState.Dead) continue;
            if (string.IsNullOrWhiteSpace(p.Profile.Team)) return Result<Guid[]>.Fail("resurgence_teams_not_confirmed");
            // Moribundos e inconscientes ainda são alvos. HP zero não prova morte.
            (p.Profile.Team == team ? allies : enemies).Add(id);
        }
        return Result<Guid[]>.Success((enemies.Count > 0 ? enemies : allies).ToArray());
    }
}
