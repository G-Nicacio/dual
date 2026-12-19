namespace Dualidade.Domain;

public enum SolarIncidence { None, Direct, Clouded }
public sealed record SolarExposure(SolarIncidence Incidence, string Source);
public sealed record SolarTick(decimal At, SolarIncidence Incidence, decimal BeforeEnergy, decimal AfterEnergy, decimal Damage, LifeState LifeBefore);
public sealed record CorrosionComponent(decimal Base, DamageComponentSource? Source);
public sealed record CorrosionInstance(string Id, string ImpactId, decimal CreatedAt, decimal NextTickAt, decimal ExpiresAt,
    decimal Base, decimal TickDamage, CorrosionComponent[] Components, int Remaining = 3, bool Purged = false);
public sealed record PendingCorrosion(string ImpactId, decimal At, CorrosionComponent[] Components, string Reason);
public sealed record RacialEffectsState(SolarExposure? Exposure = null, SolarTick? LastSolarTick = null,
    CorrosionInstance[]? Corrosions = null, decimal CorrosionBlockedUntil = 0, PendingCorrosion[]? Pending = null);
