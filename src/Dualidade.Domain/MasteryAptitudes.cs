namespace Dualidade.Domain;

public enum MasteryLearningAptitude
{
    Low,
    Conventional,
    Talented,
    Prodigy,
    Genius
}

// Private campaign metadata, not a rank, acquisition, disclosure, or learning award.
public sealed record MasteryAptitudeAssignment(Guid CampaignId, Guid CharacterId, MasteryDefinition Definition, MasteryLearningAptitude Aptitude);
