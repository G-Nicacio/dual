using Dualidade.Domain;

namespace Dualidade.Rules;

// Categorias de tamanho no modelo de D&D, lidas da altura do corpo na arena (decisão do CEO de 27/12/2026).
public enum CreatureSize { Tiny, Small, Medium, Large, Huge, Gargantuan }
public static class CreatureSizes
{
    // Cada categoria dobra a altura da anterior.
    public static CreatureSize FromHeight(decimal metres) => metres switch
    {
        < .6m => CreatureSize.Tiny,
        < 1.2m => CreatureSize.Small,
        < 2.4m => CreatureSize.Medium,
        < 4.8m => CreatureSize.Large,
        < 9.6m => CreatureSize.Huge,
        _ => CreatureSize.Gargantuan
    };
    // Sem corpo registrado na arena deste encontro, a pessoa conta como Média.
    public static CreatureSize Of(CampaignState state, Encounter e, Guid character) => ArenaRules.Attached(state, e)
        && state.Arena?.Instance?.Profiles.FirstOrDefault(p => p.CharacterId == character) is { } body ? FromHeight(body.Body.Height) : CreatureSize.Medium;
    // Até uma categoria acima da própria.
    public static bool Manageable(CampaignState state, Encounter e, Guid actor, Guid target) => Of(state, e, target) <= Of(state, e, actor) + 1;
    public static bool Larger(CampaignState state, Encounter e, Guid target, Guid than) => Of(state, e, target) > Of(state, e, than);
}
