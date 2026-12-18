namespace Dualidade.Domain;

// Estado reservado do encontro, serializado junto com o participante e a ficha.
// Não faz parte do perfil de entrada nem de comandos recebidos pela API.
public sealed record HartowanieBinding(DefinitionPin Definition, EnergyPolicy Activation, EnergyPolicy Maintenance, int Rank, MitigationPolicy Protection);
public sealed record HartowanieActive(Guid CampaignId, string EncounterId, Guid ActorId, HartowanieBinding Binding, int NextDueRound);
