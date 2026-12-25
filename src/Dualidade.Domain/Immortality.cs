namespace Dualidade.Domain;

// A aquisição é histórica; os componentes vigentes podem divergir dela após intervenção autoral.
public sealed record ImmortalAcquisition(Guid CommandId, string Moment, string Source, decimal AgeAtAcquisition, bool MemoriesSacrificed);
public enum ImmortalHeartState { IntactInBody, IntactRemoved, Destroyed }
public enum ImmortalSurvival { None, HeartDependent, UnconditionalReturn }
public enum ImmortalRegeneration { None, HeartDependent, Unconditional }
public sealed record ImmortalityState(ImmortalAcquisition Acquisition, ImmortalHeartState Heart,
    ImmortalSurvival Survival, ImmortalRegeneration Regeneration, bool AgeFrozen);

// Propriedades narrativas, não transições de LifeState, recuperação de HP ou ações de combate.
public sealed record ImmortalityProperties(bool DeathPrevented, bool UnconditionalReturn, bool AbsoluteRegeneration,
    bool HeartRemovalTrance, decimal? FrozenAge);
