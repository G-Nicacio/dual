namespace Dualidade.Domain;

// Contratos de candidato interno. Ainda não fazem parte do snapshot público da ficha.
// O grau zero convencional é um truque; a criação original não tem grau convencional.
public sealed record VoxOriginal(Guid CreatorId, DefinitionPin Definition, string MasteryId, string ResearchEvidence);
public sealed record VoxKnowledge(DefinitionPin[] Learned, VoxOriginal? Original = null);
