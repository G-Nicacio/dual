namespace Dualidade.Domain;

// Conhecimento persistido por ficha. O original não integra a projeção convencional.
// O grau zero convencional é um truque; a criação original não tem grau convencional.
public sealed record VoxOriginal(Guid CreatorId, DefinitionPin Definition, string MasteryId, string ResearchEvidence);
public sealed record VoxKnowledge(DefinitionPin[] Learned, VoxOriginal? Original = null);
public sealed record VoxLearningView(int Slots, DefinitionPin[] Learned);
