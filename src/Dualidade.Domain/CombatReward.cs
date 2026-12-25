namespace Dualidade.Domain;

public enum MasteryLearningUnit
{
    PercentagePoints,
    RawExperience
}

// Base de aprendizado de maestria definida pelo mestre ao criar o encontro (ML-P10): XP bruto para boss,
// percentual para as demais lutas. É só configuração: nenhum comando a paga.
// Sem valor no encontro significa não configurada, nunca zero.
public sealed record CombatReward(MasteryLearningUnit Unit, decimal Amount);
