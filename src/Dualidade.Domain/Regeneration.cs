namespace Dualidade.Domain;

public enum RecoveryOrigin { Unknown, Conventional, Divine, Solar }
public enum ReconstructionKind { Superficial, Fracture, Muscle, HandFoot, Limb, VitalOrgan }
public enum RegenerationMode { Automatic, Deliberate, Vital, Expert }
public sealed record RegenerationInjury(ReconstructionKind Kind, RecoveryOrigin Origin, bool Reconstructed = false);
public sealed record RegenerationRequest(decimal Hp, string[] ParcelIds, string[] InjuryIds, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Cerebral = null);
public sealed record RegenerationAllocation(string ParcelId, decimal Hp, decimal ReferenceCost);
public sealed record RegenerationQuote(decimal RequestedHp, decimal MaximumHp, decimal HealedHp, decimal ReferenceCost,
    decimal EnergyCost, RegenerationAllocation[] Allocations, string[] InjuryIds, RegenerationMode Mode, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Cerebral = null);
public sealed record RegenerationReceipt(string Id, RegenerationMode Mode, decimal At, RegenerationQuote Quote);
public sealed record RegenerationState(RegenerationReceipt[]? Receipts = null);
public sealed record RegenerationWindow(string Id, Guid ActorId, RegenerationMode Mode, bool WasLiving = false,
    bool WasResurgenceAwakening = false, DamageResolution? Damage = null, string? ImpactId = null,
    bool Critical = false, DamageComponentSource?[]? Sources = null, Guid? ResolutionCommandId = null,
    // Ferimento do mesmo impacto, retido até o HP ser liquidado.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AnatomyProtectionWindow? Wound = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool WoundProtectable = false);
public sealed record RegenerationParcelOption(string Id, decimal Remaining);
public sealed record RegenerationInjuryOption(string Id, string Region, ReconstructionKind Kind);
public sealed record RegenerationView(int Rank, decimal AutomaticLimit, decimal DeliberateLimit, decimal Reference,
    RegenerationParcelOption[] Parcels, RegenerationInjuryOption[] Injuries, bool Automatic, bool Available,
    string MasterDescription, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? CerebralAvailable = null);
public sealed record RegenerationWindowView(string Id, Guid ActorId, RegenerationMode Mode, bool CanAccept);
