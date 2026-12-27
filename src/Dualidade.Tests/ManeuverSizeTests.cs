using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    // Mesma mesa das âncoras, sem aprovação nenhuma do mestre e com a altura de cada corpo escolhida.
    private static CampaignState Sized(decimal actor, decimal target)
    {
        var s = Hf2Maneuver(); var e = Encounter(s); var arena = s.Arena!;
        return s with
        {
            Arena = arena with { Instance = arena.Instance! with { Profiles = [.. arena.Instance.Profiles.Select(p => p with { Body = p.Body with { Height = p.CharacterId == A ? actor : p.CharacterId == B ? target : 2 } })] } },
            Encounters = [e with { Pending = null, Participants = [.. e.Participants.Select(p => p with { Profile = p.Profile with { ManeuverApprovals = null } })] }]
        };
    }
    private static string? Asked(CampaignState s, ManeuverKind kind, Position3? to = null) => CombatEngine.Validate(s, new(CombatAction.Maneuver, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, Maneuver: kind, Destination: to)).Error;

    [Theory]
    [InlineData(.59, CreatureSize.Tiny)]
    [InlineData(.6, CreatureSize.Small)]
    [InlineData(1.2, CreatureSize.Medium)]
    [InlineData(2.4, CreatureSize.Large)]
    [InlineData(4.8, CreatureSize.Huge)]
    [InlineData(9.6, CreatureSize.Gargantuan)]
    public void Altura_do_corpo_define_a_categoria(double metres, CreatureSize size) => Assert.Equal(size, CreatureSizes.FromHeight((decimal)metres));

    [Fact]
    public void Manobra_corporal_vale_ate_uma_categoria_acima_sem_o_mestre()
    {
        foreach (var kind in new[] { ManeuverKind.Grapple, ManeuverKind.Trip, ManeuverKind.Push })
        {
            var to = kind == ManeuverKind.Push ? new Position3(3) : null;
            Assert.Null(Asked(Sized(1.8m, 1.8m), kind, to)); Assert.Null(Asked(Sized(1.8m, 4.7m), kind, to)); Assert.Null(Asked(Sized(5, 1.8m), kind, to));
            Assert.Equal("maneuver_target_too_large", Asked(Sized(1.8m, 4.8m), kind, to));
        }
        // Fintar não depende do tamanho, e a exceção do mestre ainda libera o que a regra recusaria.
        Assert.Null(Asked(Sized(1.8m, 12), ManeuverKind.Feint)); var giant = Sized(1.8m, 12); var e = Encounter(giant);
        Assert.Null(Asked(giant with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { ManeuverApprovals = [new(ManeuverKind.Trip, B, "Fixture")] } } : p)] }] }, ManeuverKind.Trip));
        // Sem arena, ninguém é grande demais.
        Assert.Null(Asked(giant with { Arena = null }, ManeuverKind.Trip));
    }
}
