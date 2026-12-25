using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Uma etapa que retirou dano de um impacto. Autor vazio significa o próprio alvo.
public enum PreventionKind { Barrier, Resistance, Block, Mitigation }
public sealed record PreventionStage(PreventionKind Kind, decimal Amount, Guid? AuthorId = null, string? Detail = null);

// Fato produzido onde o HP realmente muda. Vive só durante o comando: nunca é persistido nem projetado.
// Change é HP antes menos HP depois; cura e retorno são negativos.
public enum VitalCause { Damage, VitalCost, Healing, DeathSave, Adjustment, Maximum, Resurgence }
public sealed record VitalShare(Guid? AuthorId, decimal Effective, decimal Overkill = 0, Guid? OriginatorId = null);
public sealed record VitalFact(string Id, VitalCause Cause, decimal Change, LifeState Life, VitalShare[]? Shares = null,
    PreventionStage[]? Prevention = null, bool Self = false);

// Placar acumulado do encontro. Uma linha por categoria, autor e alvo, portanto não cresce com a duração da luta.
// Autor vazio é "sem autoria conhecida", nunca zero e nunca o alvo.
public enum ScoreCategory { Damage, VitalCost, Healing, Prevention, DeathSave, Adjustment, Maximum, Resurgence, Unexplained }
public sealed record ScoreLine(ScoreCategory Category, Guid TargetId, decimal Amount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AuthorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal Overkill = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? OriginatorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PreventionKind? Stage = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Detail = null);

// Queda e morte como aconteceram. As contribuições do impacto ficam registradas, sem declarar vencedor (P17).
public sealed record ScoreMilestone(bool Death, Guid TargetId, decimal At, VitalCause? Cause = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] VitalShare[]? Impact = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] VitalShare[]? DamageSoFar = null);

// Incomplete: a luta começou antes do placar existir ou houve mudança de HP sem origem reconhecida.
public sealed record CombatScore(ScoreLine[] Lines, ScoreMilestone[] Milestones, bool Incomplete = false);
