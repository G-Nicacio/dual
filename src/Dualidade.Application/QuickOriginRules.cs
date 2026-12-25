using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Explicit GM selection, not random author exceptions or a grant of an innate technique.
internal static class QuickOriginRules
{
    internal const string Source = "G09-MEGA2: origem e estágio explicitamente escolhidos pelo mestre na receita";
    internal sealed record Preset(RacialOrigin Origin, CharacterClass Class, string ApparentRace,
        RacialEnergyNature? Nature = null, HybridStage? Stage = null)
    {
        internal CandidateIdentityRequest Request(string id, int level) => new(id, Origin, Class, level, ApparentRace, Nature, Stage);
        internal VerifiedCandidateIdentity? Evidence(string id) => Origin == RacialOrigin.Hybrid
            ? new(id, Origin, Source, HybridStage: new(new(Origin, Nature, Stage, Source),
                Stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null)) : null;
    }

    internal static Preset? Resolve(string? preset) => preset switch
    {
        null => new(RacialOrigin.Human, CharacterClass.Martial, "Humano"),
        "hybrid-demonic-unawareness" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Demonic, HybridStage.Unawareness),
        "hybrid-divine-unawareness" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Divine, HybridStage.Unawareness),
        "hybrid-demonic-conflict" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Demonic, HybridStage.Conflict),
        "hybrid-divine-conflict" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Divine, HybridStage.Conflict),
        "hybrid-demonic-coexistence" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Demonic, HybridStage.Coexistence),
        "hybrid-divine-coexistence" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Divine, HybridStage.Coexistence),
        "hybrid-demonic-acceptance-empty" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Demonic, HybridStage.Acceptance),
        "hybrid-divine-acceptance-empty" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Divine, HybridStage.Acceptance),
        "hybrid-demonic-assimilation-empty" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Demonic, HybridStage.Assimilation),
        "hybrid-divine-assimilation-empty" => new(RacialOrigin.Hybrid, CharacterClass.Martial, "Humano", RacialEnergyNature.Divine, HybridStage.Assimilation),
        "profane-authored" => new(RacialOrigin.Profane, CharacterClass.Supernatural, ""),
        "pure-demon" => new(RacialOrigin.PureDemon, CharacterClass.Supernatural, "Demônio", RacialEnergyNature.Demonic),
        "pure-goddess" => new(RacialOrigin.PureGoddess, CharacterClass.Supernatural, "Deusa", RacialEnergyNature.Divine),
        _ => null
    };

    internal static bool SupportsInitialRelic(string? preset) => Resolve(preset) is { } identity
        && InitialCandidateRelicRules.SupportsOrigin(new(identity.Origin, identity.Nature, identity.Stage, Source));

    internal static bool NeedsNarrativeInnate(string? preset) => Resolve(preset)?.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess;

    // Keep the original quick-preview pending flags stable for saved recipe replay.
    internal static bool NarrativeUnawareness(string? preset) => Resolve(preset)?.Stage == HybridStage.Unawareness;

    internal static bool CanConfirm(string? preset) => Resolve(preset) is { } identity
        && (identity.Origin == RacialOrigin.Human || identity.Origin == RacialOrigin.Hybrid
            && identity.Stage is HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance or HybridStage.Assimilation);
}
