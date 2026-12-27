using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// Diretriz de 27/12/2026, §3: Expert, Mestre e a função do Vox entram na escolha. Textos sintéticos: o catálogo da mesa é privado.
public sealed class MasteryAndVoxFunctionTests
{
    [Fact]
    public void ExpertAndMasterAddValueToEveryFamilyAndTheRoleDecidesWhichMattersMore()
    {
        decimal Value(SpecializationRole role, string family, int rank) => MasteryBenefitUtility.Value(role, family, rank, .3m, .05m);
        foreach (var family in SheetCatalog.Masteries.Where(item => item.Conventional).Select(item => item.Id))
        {
            Assert.NotEmpty(MasteryBenefitUtility.Of(family));
            foreach (var role in Enum.GetValues<SpecializationRole>())
            {
                Assert.Equal(0, Value(role, family, 0));
                // O caminho cresce, chegar a Expert rende mais que o caminho, e Mestre mais que Expert.
                Assert.True(Enumerable.Range(0, 5).All(rank => Value(role, family, rank + 1) > Value(role, family, rank)), $"{role} {family}");
            }
        }
        Assert.True(Value(SpecializationRole.Artillery, "firearms", 5) > Value(SpecializationRole.Artillery, "blunt", 5));
        Assert.True(Value(SpecializationRole.Tank, "shields", 5) > Value(SpecializationRole.Artillery, "shields", 5));
        Assert.Equal(0, Value(SpecializationRole.Generalist, "vox", 5));
    }

    private static ManifestationDefinition Spell(string text)
    {
        var model = VoxLearningTests.Definition("fixture", grade: 1);
        return model with { Mechanics = text, PublicDescription = text, Effects = [new(1, EffectOperation.Manual, "always", text)] };
    }

    [Theory]
    [InlineData("12 m; raio 4 m. Causa 2d4 de dano sintético; teste corta o total.", new[] { VoxFunction.Damage, VoxFunction.Area })]
    [InlineData("Toque. Recupera 2d4 de HP do boneco de teste.", new[] { VoxFunction.Healing })]
    [InlineData("7 m. Quem falha sofre paralisia no teste.", new[] { VoxFunction.Control })]
    [InlineData("Toque; 3 rodadas. Concede redução de 10% contra dano físico.", new[] { VoxFunction.Protection })]
    [InlineData("Ação bônus; 3 m. Teletransporta quem testa até a marca.", new[] { VoxFunction.Mobility })]
    [InlineData("Próprio conjurador. Permite enxergar o que está oculto.", new[] { VoxFunction.Investigation })]
    [InlineData("Toque; 1 hora. Faz um objeto cantar baixinho.", new[] { VoxFunction.Utility })]
    public void TheTextGivesTheFunctionAndSaysItIsAnApproximation(string text, VoxFunction[] expected)
    {
        var read = VoxFunctionRules.Read(Spell(text));
        Assert.Equal(expected, read.Functions);
        Assert.False(read.Structured);
    }

    [Fact]
    public void EachRolePrefersItsOwnFunctionAndRepeatingItIsWorthLess()
    {
        var none = new Dictionary<string, decimal>();
        decimal Value(string text, SpecializationRole role, Dictionary<string, decimal>? weights = null) => VoxFunctionRules.Value(VoxFunctionRules.Read(Spell(text)), 1, role, weights ?? none);
        const string blast = "Causa 2d6 de dano de fogo.", cure = "Recupera 2d6 de HP.", sight = "Permite enxergar o que está oculto.";
        Assert.True(Value(blast, SpecializationRole.Artillery) > Value(cure, SpecializationRole.Artillery));
        Assert.True(Value(cure, SpecializationRole.Support) > Value(blast, SpecializationRole.Support));
        // Quem o mestre fez investigador puxa o que investiga.
        Assert.True(Value(sight, SpecializationRole.Generalist, new() { ["investigation"] = 8 }) > Value(blast, SpecializationRole.Generalist, new() { ["investigation"] = 8 }));
        Assert.True(VoxFunctionRules.Repeated(0) > VoxFunctionRules.Repeated(1) && VoxFunctionRules.Repeated(1) > VoxFunctionRules.Repeated(2));
    }
}
