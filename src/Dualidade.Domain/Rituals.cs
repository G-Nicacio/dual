using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Ritual conduzido pela mesa. O sistema guarda o que cada um sabe, faz as contas de tempo e Energy e registra o resultado; o efeito é sempre do mestre.
// O catálogo é da campanha e entra por importação: nenhum ritual vem escrito no código.
public sealed record RitualDefinition(string Id, string Name, string Translation, string Description, decimal PreparationMinutes, decimal ExecutionMinutes, decimal Energy,
    string[] Essentials, string[] Auxiliaries, string[] Substitutes, string Source, string Limits = "",
    // Só no ritual que passa Energy de uma pessoa para outra: a parte que chega.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? TransferShare = null);
public sealed record RitualKnowledge(Guid CharacterId, string RitualId);
// Fora do Inferno é preciso cumprir um dos outros três. Quem confere é o mestre.
public enum InfernalFactor { InHell, Environment, Component, Energy }
public enum RitualStatus { Proposed, Ready, Succeeded, Failed, Cancelled }
public sealed record RitualSwap(string Component, string Replacement, bool Approved = false);
public sealed record RitualCasting(string Id, string RitualId, string Name, Guid CharacterId, decimal At, InfernalFactor Factor, RitualStatus Status,
    decimal PreparationMinutes, decimal ExecutionMinutes, decimal Cost,
    // A definição como estava na proposta. Conferir, pagar e concluir leem daqui: corrigir o grimório no meio não muda o combinado.
    RitualDefinition Terms, decimal Paid = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RitualSwap? Swap = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? DonorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ReceiverId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Transfer = null,
    // O erro que o mestre viu no preparo. Só chega a quem tem o talento que o percebe.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Flaw = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Outcome = null);
public sealed record RitualState(RitualDefinition[]? Definitions = null, RitualKnowledge[]? Known = null, RitualCasting[]? Castings = null);
public enum RitualAction { Import, Teach, Forget, Propose, Review, Invest, Finish, Cancel }
public sealed record RitualChange(RitualAction Action, Guid? CharacterId = null, string? RitualId = null, string? CastingId = null, string? Reason = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RitualDefinition[]? Definitions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InfernalFactor? Factor = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RitualSwap? Swap = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? DonorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ReceiverId = null,
    // Na proposta, a Energy que o doador entrega; no investimento, a que sai agora; na conferência, o que a escala do ritual pede a mais.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Amount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Flaw = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Approve = false);
