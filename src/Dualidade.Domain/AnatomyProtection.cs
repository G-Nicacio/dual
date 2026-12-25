namespace Dualidade.Domain;

// Ferimento de um golpe já resolvido que aguarda a pessoa decidir se põe um membro na frente.
// HP, mitigação e custos já foram aplicados; só a região ferida ainda está em aberto.
// Difficulty é o acerto antes da penalidade de mira; Bonus e Severity são fixados no impacto.
public sealed record AnatomyProtectionWindow(string Id, Guid DefenderId, Guid AttackerId, string ImpactId, string RegionId,
    int Severity, bool Aimed, decimal MaximumAtImpact, decimal Difficulty, decimal Bonus, bool Penetrates);
public sealed record AnatomyProtectionOption(string Id, string Name, int Severity);
public sealed record AnatomyProtectionWindowView(string Id, Guid DefenderId, string RegionId, string RegionName, int Severity,
    decimal Bonus, bool Penetrates, AnatomyProtectionOption[] Options);
