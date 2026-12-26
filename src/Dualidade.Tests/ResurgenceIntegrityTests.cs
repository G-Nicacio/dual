using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

// D09-185: os vetores do parecer de 25/12/2026, com nível original 6 e HP máximo de ápice 100.000.
public sealed class ResurgenceIntegrityTests
{
    private const decimal Hp = 100_000;
    private const ResurgenceDamageTarget Body = ResurgenceDamageTarget.Body, Structure = ResurgenceDamageTarget.Structure;
    private static decimal Loss(ResurgenceDamageTarget target, decimal damage, decimal before = Hp, decimal hp = Hp, decimal integrity = 600, ResurgenceWear? wear = null) =>
        ResurgenceIntegrityRules.Loss(target, damage, before, hp, integrity, wear).Value;
    private static SheetState Active(decimal integrity = 600, ResurgenceWear? wear = null) =>
        RacialResurgenceRules.Grant(SheetRules.Create() with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Acceptance, "fixture"),
            Secrets = new(EnergyStock: 10000),
            CurrentHp = 0,
            CurrentEnergy = 17,
            ConventionalAscensionActive = false,
            Resources = new(Health: new(Life: LifeState.Dead, DeathFailures: 3, UnattributedDeficit: 10))
        }, Guid.NewGuid(), "encounter", false, integrity, wear: wear).Value!;
    private static decimal Left(SheetState sheet) => sheet.Resurgence!.RemainingIntegrity;
    private static SheetState Hit(SheetState sheet, ResurgenceDamageTarget target, decimal damage, decimal before = Hp, decimal hp = Hp)
    {
        // O HP de referência é o da ativação; aqui a fixture escolhe qual foi.
        sheet = sheet.Resurgence!.HpReference == hp ? sheet : sheet with { Resurgence = sheet.Resurgence with { HpReference = hp } };
        var hit = ResurgenceIntegrityRules.Damage(sheet, "encounter", target == Body ? damage : 0, target == Structure ? damage : 0, before);
        Assert.True(hit.IsSuccess, hit.Error);
        return hit.Value!;
    }

    [Fact]
    public void TheApprovedTableIsReproducedWithoutRoundingAnyHit()
    {
        foreach (var (damage, body, directed) in new[] { (0m, 0m, 0m), (1, .0015m, .015m), (1_000, 1.5m, 15), (5_000, 7.5m, 75), (10_000, 15, 150),
            (20_000, 30, 300), (40_000, 60, 600), (100_000, 150, 1_500) })
            Assert.Equal((body, directed), (Loss(Body, damage), Loss(Structure, damage)));
        // O nível é o original: 1 com ápice 6 dá 100, e 6 com ápice 10 dá 600.
        Assert.Equal((100m, 600m), (ResurgenceIntegrityRules.Maximum(1), ResurgenceIntegrityRules.Maximum(6)));
        // O mesmo dano relativo tira a mesma fração em fichas de HP diferente.
        Assert.Equal(Loss(Body, 1_000), Loss(Body, 5, 500, 500));
        // Só o HP que havia: com 2.000 de HP, um golpe de 50.000 desgasta 3, não 75.
        Assert.Equal((3m, 0m, 0m), (Loss(Body, 50_000, 2_000), Loss(Body, 50_000, 0), Loss(Body, 50_000, -5)));
        // O direcionado não depende do HP que resta.
        Assert.Equal(150, Loss(Structure, 10_000, 0));
    }

    [Fact]
    public void TheApprovedScenariosEndWhereTheAuthorSaid()
    {
        Assert.Equal(450, Left(Hit(Active(), Body, 100_000)));
        var mixed = Hit(Hit(Active(), Body, 50_000), Structure, 35_000, 50_000);
        Assert.Equal((0m, true), (Left(mixed), mixed.Resurgence!.AwaitingAwakening));
        Assert.Equal(0, Left(Hit(Active(), Structure, 40_000)));
        // Curar HP não é uma entrada da conta: depois da cura, a integridade continua 585.
        Assert.Equal(585, Left(Hit(Active(), Body, 10_000) with { CurrentHp = 1 }));
        Assert.Equal(435, Left(Hit(Hit(Active(), Body, 10_000), Structure, 10_000, 90_000)));
        var many = Active();
        for (var hit = 0; hit < 1_000; hit++)
            many = Hit(many, Body, 1, Hp - hit);
        Assert.Equal((598.5m, 598.5m), (Left(many), Left(Hit(Active(), Body, 1_000))));
        // Oito golpes de meia barra com cura entre eles: quebra no oitavo, uma vez só.
        var worn = Active();
        for (var hit = 1; hit <= 8; hit++)
        {
            Assert.False(worn.Resurgence!.AwaitingAwakening);
            worn = Hit(worn, Body, 50_000);
            Assert.Equal(600 - 75 * hit, Left(worn));
        }
        Assert.True(worn.Resurgence!.AwaitingAwakening);
        Assert.Equal("resurgence_not_active", ResurgenceIntegrityRules.Damage(worn, "encounter", 0, 1, Hp).Error);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(99_999)]
    public void InexactFractionsNeverLeaveTheStructureStandingOnARemainder(int hp)
    {
        var worn = Active();
        for (var hit = 1; hit < 12; hit++)
            worn = Hit(worn, Body, hp / 3m, hp, hp);
        Assert.InRange(Left(worn), 49.999999m, 50.000001m);
        Assert.Equal(0, Left(Hit(worn, Body, hp / 3m, hp, hp)));
        // Sétimos, nonos e onze avos deixam sobra na divisão. Quatro barras inteiras perdidas sempre quebram a estrutura.
        foreach (var parts in new[] { 7, 9, 11, 13 })
        {
            worn = Active();
            for (var hit = 0; hit < 4 * parts; hit++)
                worn = Hit(worn, Body, (decimal)hp / parts, hp, hp);
            Assert.Equal((0m, true), (Left(worn), worn.Resurgence!.AwaitingAwakening));
        }
        // Um golpe mínimo ainda conta, em vez de virar zero.
        Assert.InRange(Left(Hit(Active(), Body, .000001m, hp, hp)), 599.9999m, 599.9999999999m);
    }

    // Achado da auditoria: a tolerância não pode apagar integridade legítima, por menor que seja.
    [Fact]
    public void ASmallRemainderThatIsRealKeepsTheStructureActive()
    {
        var tiny = Hit(Active(.0000000000001m), Body, 1, 100, 100);
        Assert.Equal((.00000000000009975m, false), (Left(tiny), tiny.Resurgence!.AwaitingAwakening));
        // Nem no limite das casas do decimal a tolerância passa da própria integridade.
        Assert.False(Hit(Active(.0000000000000000000000001m), Body, 1, 100, 100).Resurgence!.AwaitingAwakening);
        // Quase tudo perdido: resta um décimo de trilionésimo de uma estrutura de tamanho comum.
        var almost = Hit(Active(), Structure, 40_000 - .00000000001m);
        Assert.Equal((.00000000000015m, false), (Left(almost), almost.Resurgence!.AwaitingAwakening));
        Assert.True(Hit(almost, Structure, .00000000001m).Resurgence!.AwaitingAwakening);
        // E a minúscula também quebra com quatro barras, mesmo com divisão não exata.
        foreach (var integrity in new[] { .0000000000001m, .00000001m, .3m, 100, 1_000_000 })
            foreach (var parts in new[] { 3, 7, 11, 13 })
            {
                var worn = Active(integrity);
                for (var hit = 1; hit <= 4 * parts; hit++)
                {
                    Assert.False(worn.Resurgence!.AwaitingAwakening);
                    worn = Hit(worn, Body, 100m / parts, 100, 100);
                }
                Assert.Equal((0m, true), (Left(worn), worn.Resurgence!.AwaitingAwakening));
            }
    }

    [Fact]
    public void ZeroDamageChangesNothingAndTheRestOfTheSheetIsUntouched()
    {
        var active = Active();
        active = active with { Resurgence = active.Resurgence! with { HpReference = Hp } };
        Assert.Same(active, Hit(active, Body, 0));
        Assert.Same(active, Hit(active, Body, 500, 0));
        var hit = Hit(active, Structure, 1_000);
        Assert.Equal(JsonSerializer.Serialize(active with { Resurgence = null }), JsonSerializer.Serialize(hit with { Resurgence = null }));
        // Dano zero também confere o encontro, e a conta sozinha recusa dano negativo.
        foreach (var damage in new[] { 0m, 1 })
            Assert.Equal("resurgence_not_active", ResurgenceIntegrityRules.Damage(active, "another", damage, 0, Hp).Error);
        Assert.False(ResurgenceIntegrityRules.Loss(Structure, -1, Hp, Hp, 600).IsSuccess);
        Assert.Equal("resurgence_not_active", ResurgenceIntegrityRules.Damage(SheetRules.Create(), "encounter", 1, 0, Hp).Error);
        foreach (var (body, structure) in new[] { (-1m, 0m), (0, -1) })
            Assert.Equal("invalid_resurgence_integrity_damage", ResurgenceIntegrityRules.Damage(active, "encounter", body, structure, Hp).Error);
        Assert.False(ResurgenceIntegrityRules.Loss((ResurgenceDamageTarget)9, 1, Hp, Hp, 600).IsSuccess);
        Assert.False(ResurgenceIntegrityRules.Loss(Body, 1, Hp, 0, 600).IsSuccess);
        Assert.Equal("resurgence_reference_missing", ResurgenceIntegrityRules.Damage(active with { Resurgence = active.Resurgence! with { HpReference = null } }, "encounter", 1, 0, Hp).Error);
        Assert.Equal("invalid_resurgence_record", SheetRules.Validate(active with { Resurgence = active.Resurgence! with { HpReference = 0 } }).Error);
        Assert.Equal("numeric_overflow", ResurgenceIntegrityRules.Damage(active, "encounter", 0, decimal.MaxValue, Hp).Error);
    }

    [Fact]
    public void TheMasterAdjustmentIsCheckedAndTravelsWithTheRecord()
    {
        var harsher = Active(wear: new(.5m, 4));
        Assert.Equal((300m, 0m), (Left(Hit(harsher, Body, 100_000)), Left(Hit(harsher, Structure, 50_000))));
        var saved = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(harsher))!;
        Assert.Equal(Left(Hit(harsher, Body, 777)), Left(Hit(saved, Body, 777)));
        // Sem ajuste, o registro sai igual ao de antes e valem os padrões.
        Assert.DoesNotContain("Wear", JsonSerializer.Serialize(Active()));
        Assert.Equal(new(.25m, 10), ResurgenceIntegrityRules.Default);
        foreach (var wrong in new ResurgenceWear[] { new(0, 10), new(-1, 10), new(.25m, 0), new(.25m, -1), new(101, 10), new(.25m, 1_001) })
            Assert.Equal("invalid_resurgence_record", SheetRules.Validate(harsher with { Resurgence = harsher.Resurgence! with { Wear = wrong } }).Error);
    }
}
