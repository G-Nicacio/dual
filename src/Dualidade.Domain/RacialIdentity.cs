using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Classificação de origem, não uma lista de raças selecionáveis. Profano é uma exceção de origem.
public enum RacialOrigin { Human, Hybrid, PureDemon, PureGoddess, Profane }
public enum RacialEnergyNature { Human, Demonic, Divine }
public enum HybridStage { Unawareness, Conflict, Coexistence, Acceptance, Assimilation }

// Dados reservados e confirmados. Natureza registrada não equivale a acesso vigente ou forma ativa.
// Campo ausente é desconhecido; não inferir valores a partir de rótulos antigos.
public sealed record RacialIdentity(RacialOrigin? Origin, RacialEnergyNature? Nature, HybridStage? Stage, string Source);

// Capacidades raciais que uma ficha pode conhecer. Saber é da ficha; usar continua dependendo de forma, custo e revisão da campanha.
public enum RacialAbility
{
    Strahl, Regeneration, Instinct, Blutspur, Hollenschrei,
    Zbrojownia, Flight, Doskonalosc, Hartowanie, Trwanie, Cisza, Przeskok, Kotwica, Bastion, Klatka, Odbicie, Rozbicie
}

// Aquisição real, independente de aspecto e conhecimento. Momento autoral explícito, não data do servidor.
public sealed record AvatarAcquisition(Guid CommandId, string Moment, string Source);

// Uso acumulado de Ascensão convencional em rodadas globais inteiras já arbitradas.
// Ausência não prova orçamento intacto; estágio e forma ativa são informações distintas.
public sealed record AscensionUsage(int SpentRounds);

// Marcador reservado da rodada global em que a forma convencional esteve ativa.
public sealed record AscensionRoundUse(string EncounterId, int Round, bool Debited = false);

// Evidência histórica da contabilidade finita, encerrada na Assimilação. Não é saldo utilizável.
public sealed record AssimilationHistory(AscensionUsage? PreviousUsage, AscensionRoundUse? LastDebitedRound);

// Escolha narrativa reservada, com evidência do mestre; não é aprendizado nem uma definição executável.
public sealed record AcceptanceCapacity(string Name, string Source, decimal? FixedReferenceCost = null, bool VariableReference = false);

// Registro único por ficha na campanha. Integridade zero não devolve a concessão.
public sealed record ResurgenceUse(Guid CommandId, string EncounterId, decimal InitialIntegrity,
    decimal RemainingIntegrity, bool AwaitingAwakening = false,
    // Só quando o mestre ajustou o desgaste desta concessão. Ausente, valem os padrões aprovados.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ResurgenceWear? Wear = null,
    // HP máximo da ficha de Ressurgimento no instante da ativação. Fica fixo enquanto a forma durar.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? HpReference = null);

// D09-185: BodyFraction é a parte da integridade perdida por barra de HP consumida; DirectedMultiplier, quanto o golpe direcionado pesa a mais.
public sealed record ResurgenceWear(decimal BodyFraction, decimal DirectedMultiplier);
