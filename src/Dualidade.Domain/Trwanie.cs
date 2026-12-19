namespace Dualidade.Domain;

public sealed record TrwanieBinding(DefinitionPin Definition, EnergyPolicy Activation, EnergyPolicy Maintenance, int Rank, int MaximumRounds, string EncounterTermination);
public sealed record TrwanieActive(string EncounterId, Guid ActorId, TrwanieBinding Binding, int StartRound, decimal StartedAt, int NextDueRound, int ExpiryRound, string ActivationId);
public sealed record TrwanieView(int Rank, int MaximumRounds, bool Active, int? RemainingRounds, decimal? NextMaintenanceAt,
    decimal? ActivationCost, bool CanActivate, bool CanEnd, bool TemporaryReconstruction, decimal? DeferredDamage = null);
