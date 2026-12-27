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
public sealed record MasteryAptitudeChoice(string MasteryId, MasteryLearningAptitude Aptitude);
// Manual, automático ou misto: o que o mestre escolheu, e se o resto sai no sorteio. Pesos em porcentagem, do pouco talentoso ao gênio.
public sealed record MasteryAptitudeBatch(MasteryAptitudeChoice[]? Chosen = null, bool DrawRemaining = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal[]? Weights = null);
