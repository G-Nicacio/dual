namespace Dualidade.Domain;

// Um teste fora do golpe: perícia, resistência mental, manter um encantamento ou ler as motivações de alguém.
public enum CheckKind { Skill, Mental, Incantation, Motivations }
public sealed record CheckChange(CheckKind Kind, Guid CharacterId, string? Skill = null, AttributeKind? Attribute = null, ReviewedCheckContext? Context = null,
    decimal? Difficulty = null, Guid? OpponentId = null, string? OpponentSkill = null, AttributeKind? OpponentAttribute = null, bool Secret = false, string? Reason = null,
    // A situação é a que o implante ou a interferência descreve, como um sensor visual: soma o que a cibernética escreve para esta perícia.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Implants = false);
// Again é a repetição que um talento deu: vale o melhor dos dois dados.
public sealed record CheckRecord(Guid Id, decimal At, Guid CharacterId, CheckKind Kind, string? Skill, int Natural, decimal Total,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? Again = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? Difficulty = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Passed = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Secret = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? OpponentId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Found = null);
