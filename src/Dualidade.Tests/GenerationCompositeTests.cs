using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationCompositeTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Revision = 7, Members = [new(Master, CampaignRole.GameMaster)] };
    private static readonly GenerationTemplateRecipe Base = new(2, 1, 10000, .25m, 0, [], []);
    // Mínimo que nenhum orçamento desta faixa alcança: a parte falha sempre, seja qual for a seed.
    private static readonly GenerationTemplateRecipe Impossible = Base with { Limits = new([new(AttributeKind.Strength, Minimum: 5000)]) };
    private const string Infeasible = "generation_quick_limits_infeasible";
    private static GenerationCompositeRequest Request(params GenerationCompositeGroup[] groups) => new(7, "42", groups);
    private static GenerationCompositeResult Build(params GenerationCompositeGroup[] groups)
    {
        var built = GenerationComposites.Build(State(), Master, Request(groups));
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static string Text<T>(T value) => JsonSerializer.Serialize(value);
    private static GenerationQuickRequest Ordinary(GenerationQuickResult preview) => new(preview.CampaignRevision, preview.Seed, preview.Candidates.Length, preview.Level,
        preview.Potential, preview.EnergyStock, preview.Variability, preview.Specialization, preview.Primary, preview.Secondary, SkillPriorities: preview.SkillPriorities,
        MasteryPriorities: preview.MasteryPriorities, Genetics: preview.Genetics, OriginPreset: preview.OriginPreset, Limits: preview.Limits, LevelChoices: preview.LevelChoices);

    [Fact]
    public void ExactCountsAlwaysHoldWhileWeightsOnlyInfluenceTheDraw()
    {
        var weighted = Base with { LevelChoices = [new(1, 1), new(3, 1)] };
        var seen = new HashSet<int>();
        for (var seed = 0; seed < 30; seed++)
        {
            var built = GenerationComposites.Build(State(), Master, new(7, seed.ToString(), [new("Exato", 5, weighted, [new(3, 2), new(1, 3)]), new("Por peso", 5, weighted)])).Value!;
            var exact = built.Groups[0];
            Assert.Equal((5, 5), (exact.Requested, exact.Generated));
            Assert.Equal([(1, 3), (3, 2)], exact.Parts.Select(part => (part.Level!.Value, part.Preview!.Candidates.Length)));
            // Cota exata não sobra como sorteio: o nível é o da parte, sem escolha por peso.
            Assert.All(exact.Parts, part => Assert.Equal((part.Level, true), (part.Preview!.Level, part.Preview.LevelChoices is null)));
            seen.Add(Assert.Single(built.Groups[1].Parts).Preview!.Candidates.Count(row => row.Level == 1));
        }
        Assert.True(seen.Count > 2, "O sorteio por peso deveria variar entre seeds.");
        var potentials = Build(new GenerationCompositeGroup("Dons", 4, Base with { Genetics = new([new(.5m, 1)], new(500, 1500)) }, Potentials: [new(2.0m, 1), new(.5m, 3)]));
        Assert.Equal([(.5m, 3), (2m, 1)], potentials.Groups[0].Parts.Select(part => (part.Potential!.Value, part.Preview!.Candidates.Length)));
        // A faixa de estoque continua sorteada: a cota é só do Potencial.
        Assert.All(potentials.Groups[0].Parts, part => Assert.Equal((null, new GenerationQuickStockRange(500, 1500)), (part.Preview!.Genetics!.PotentialChoices, part.Preview.Genetics.StockRange)));
    }

    private static readonly GenerationCompositeOriginWeight[] ThreeOrigins = [new("pure-demon", 1), new("human", 3), new("hybrid-divine-conflict", 1)];

    [Fact]
    public void ExactOriginsHoldWhileWeightedOriginsFollowTheTypedWeights()
    {
        var exact = Build(new GenerationCompositeGroup("Vila", 5, Base with { OriginPreset = "pure-goddess" }, Origins: [new("pure-demon", 1), new("human", 4)])).Groups[0];
        Assert.Null(exact.OriginOdds);
        // A origem do template é trocada pela da parte, inclusive quando a parte é humana.
        Assert.Equal([("human", 4, null), ("pure-demon", 1, "pure-demon")], exact.Parts.Select(part => (part.Origin!, part.Preview!.Candidates.Length, part.Preview.OriginPreset)));
        Assert.All(exact.Parts, part => Assert.Equal(Text(part.Preview), Text(GenerationQuickPreview.Build(State(), Master, Ordinary(part.Preview!)).Value)));

        // Cada parte tem a própria sequência: nenhuma repete os candidatos da outra.
        Assert.Equal(2, exact.Parts.Select(part => part.Preview!.Seed).Distinct().Count());

        var (humans, uniform) = (0, 0);
        const int seeds = 300;
        for (var seed = 0; seed < seeds; seed++)
        {
            var group = GenerationComposites.Build(State(), Master, new(7, seed.ToString(), [new("Vila", 5, Base, OriginWeights: ThreeOrigins)])).Value!.Groups[0];
            Assert.Equal((5, 5), (group.Requested, group.Generated));
            Assert.Equal([("human", 3, .6, .6), ("hybrid-divine-conflict", 1, .2, .2), ("pure-demon", 1, .2, .2)], group.OriginOdds!.Select(row => (row.Origin, row.Weight, row.Requested, row.Effective!.Value)));
            Assert.Equal(group.OriginOdds!.Where(row => row.Drawn > 0).Select(row => (row.Origin, row.Drawn)), group.Parts.Select(part => (part.Origin!, part.Preview!.Candidates.Length)));
            humans += group.OriginOdds![0].Drawn;
            uniform += group.Parts.Length == 1 ? 1 : 0;
        }
        // 1500 sorteios a 60%: cinco desvios são cerca de 95.
        Assert.InRange(humans, 805, 995);
        // Cada candidato sorteia a sua: cinco iguais saem em 7,8% dos lotes, cerca de 24 em 300, e não em todos.
        Assert.InRange(uniform, 1, 48);
    }

    [Fact]
    public void AnImpossibleOriginLeavesTheDrawInTheOpenAndIsNeverSwappedInAnExactCount()
    {
        var high = Base with { Level = 5 };
        var group = Build(new GenerationCompositeGroup("Corte", 6, high, OriginWeights: [new("human", 70), new("pure-demon", 20), new("pure-goddess", 10)])).Groups[0];
        Assert.Equal((6, 6), (group.Requested, group.Generated));
        Assert.Equal([("human", .7, 0d), ("pure-demon", .2, 2d / 3), ("pure-goddess", .1, 1d / 3)], group.OriginOdds!.Select(row => (row.Origin, row.Requested, row.Effective!.Value)));
        Assert.Equal((0, 6), (group.OriginOdds![0].Drawn, group.OriginOdds.Sum(row => row.Drawn)));
        Assert.DoesNotContain(group.Parts, part => part.Origin == "human");

        // Na cota exata nada é redistribuído: a parte impossível fica vazia, com o motivo.
        var exact = Build(new GenerationCompositeGroup("Corte", 3, high, Origins: [new("human", 2), new("pure-demon", 1)])).Groups[0];
        Assert.Equal((3, 1), (exact.Requested, exact.Generated));
        Assert.Equal([("human", 2, GenerationComposites.OriginLevel), ("pure-demon", 1, null)], exact.Parts.Select(part => (part.Origin!, part.Requested, part.Error)));

        var none = Build(new GenerationCompositeGroup("Corte", 3, high, OriginWeights: [new("human", 1), new("hybrid-divine-conflict", 1)])).Groups[0];
        Assert.Equal((3, 0), (none.Requested, none.Generated));
        var empty = Assert.Single(none.Parts);
        Assert.Equal((null, 3, GenerationComposites.OriginLevel, true), (empty.Origin, empty.Requested, empty.Error, empty.Preview is null));
        Assert.All(none.OriginOdds!, row => Assert.Equal((.5, null, 0), (row.Requested, row.Effective, row.Drawn)));
    }

    [Theory]
    [InlineData(2)]
    // O nível fixo de um template de demônio puro pode ser 5. Com nível sorteado ninguém o usa, e ele não torna humano impossível.
    [InlineData(5)]
    public void DrawnLevelAndDrawnOriginKeepTheirOwnWeightsInTheSameGroup(int unusedLevel)
    {
        var recipe = Base with { Level = unusedLevel, OriginPreset = "pure-demon", LevelChoices = [new(4, 1), new(1, 3)] };
        var seen = new Dictionary<(string Origin, int Level), int>();
        const int seeds = 300, quantity = 5;
        for (var seed = 0; seed < seeds; seed++)
        {
            var group = GenerationComposites.Build(State(), Master, new(7, seed.ToString(), [new("Vila", quantity, recipe, OriginWeights: [new("human", 3), new("pure-demon", 1)])])).Value!.Groups[0];
            Assert.Equal((quantity, quantity, quantity), (group.Requested, group.Generated, group.OriginOdds!.Sum(row => row.Drawn)));
            Assert.Equal([.75, .25], group.OriginOdds!.Select(row => row.Effective!.Value));
            foreach (var part in group.Parts)
            {
                Assert.Equal(Text(recipe.LevelChoices.OrderBy(item => item.Level)), Text(part.Preview!.LevelChoices));
                foreach (var row in part.Preview.Candidates)
                    seen[(part.Origin!, row.Level!.Value)] = seen.GetValueOrDefault((part.Origin!, row.Level.Value)) + 1;
            }
        }
        // Chance conjunta é o produto das duas: nenhuma combinação foi tirada nem favorecida. Cinco desvios de folga.
        foreach (var (key, chance) in new Dictionary<(string, int), double> { [("human", 1)] = 9 / 16d, [("human", 4)] = 3 / 16d, [("pure-demon", 1)] = 3 / 16d, [("pure-demon", 4)] = 1 / 16d })
            Assert.InRange(seen[key], seeds * quantity * chance - 5 * Math.Sqrt(seeds * quantity * chance * (1 - chance)), seeds * quantity * chance + 5 * Math.Sqrt(seeds * quantity * chance * (1 - chance)));
        Assert.Equal(4, seen.Count);
        var exact = Build(new GenerationCompositeGroup("Vila", 3, recipe, Origins: [new("human", 2), new("pure-demon", 1)])).Groups[0];
        Assert.Equal((3, 3), (exact.Requested, exact.Generated));
    }

    // Condicionar origem depois de sortear nível daria marginais erradas se um par fosse inválido. Por isso o lote só sorteia os dois juntos quando
    // toda origem com peso alcança todo nível pedido: N5 e N6 valem entre puros, e são recusados se humano ou híbrido puder sair.
    [Fact]
    public void ADrawnLevelThatSomeOriginCannotReachIsRefusedInsteadOfConditionedOnlyByOrigin()
    {
        var recipe = Base with { LevelChoices = [new(1, 1), new(5, 1)] };
        var group = Build(new GenerationCompositeGroup("Corte", 12, recipe, OriginWeights: [new("human", 1), new("pure-demon", 1)])).Groups[0];
        // Nada foi sorteado: nem candidato, nem origem, nem chance que valeu. O outro grupo do mesmo lote sai inteiro.
        void Undrawn(GenerationCompositeGroupResult result)
        {
            Assert.Equal((12, 0), (result.Requested, result.Generated));
            var empty = Assert.Single(result.Parts);
            Assert.Equal((null, 12, "invalid_generation_quick_levels", true), (empty.Origin, empty.Requested, empty.Error, empty.Preview is null));
            Assert.All(result.OriginOdds!, row => Assert.Equal((.5, null, 0), (row.Requested, row.Effective, row.Drawn)));
        }
        Undrawn(group);
        foreach (var levels in new GenerationQuickLevelChoice[][] { [], [null!], [new(1, 0)], [new(1, 1), new(1, 1)], [new(0, 1)] })
            Undrawn(Build(new GenerationCompositeGroup("Corte", 12, Base with { LevelChoices = levels }, OriginWeights: [new("human", 1), new("pure-demon", 1)])).Groups[0]);
        GenerationCompositeGroup village = new("Vila", 3, Base, OriginWeights: ThreeOrigins);
        var both = Build(new GenerationCompositeGroup("Corte", 12, recipe, OriginWeights: [new("human", 1), new("pure-demon", 1)]), village);
        Undrawn(both.Groups[0]);
        Assert.Equal(Text(Build(village).Groups[0]), Text(both.Groups[1]));
        Assert.Equal((15, 3), (both.Requested, both.Generated));
        string[] origins = ["human", "pure-demon", "pure-goddess", "hybrid-demonic-unawareness", "hybrid-divine-unawareness", "hybrid-demonic-conflict", "hybrid-divine-conflict",
            "hybrid-demonic-coexistence", "hybrid-divine-coexistence", "hybrid-demonic-acceptance-empty", "hybrid-divine-acceptance-empty", "hybrid-demonic-assimilation-empty", "hybrid-divine-assimilation-empty"];
        // Humano com peso zero não pode sair, então não segura o nível dos puros. Na cota exata, só a parte do humano fica vazia.
        var pure = Build(new GenerationCompositeGroup("Corte", 12, recipe, OriginWeights: [new("human", 0), new("pure-demon", 1), new("pure-goddess", 1)])).Groups[0];
        Assert.Equal((12, 12, 12), (pure.Requested, pure.Generated, pure.OriginOdds!.Sum(row => row.Drawn)));
        Assert.Equal([1, 5], pure.Parts.SelectMany(part => part.Preview!.Candidates).Select(row => row.Level!.Value).Distinct().Order());
        var quota = Build(new GenerationCompositeGroup("Corte", 5, recipe, Origins: [new("human", 2), new("pure-demon", 3)])).Groups[0];
        Assert.Equal([("human", "invalid_generation_quick_levels"), ("pure-demon", null)], quota.Parts.Select(part => (part.Origin!, part.Error)));
        Assert.Equal(3, quota.Generated);
        foreach (var origin in origins)
            for (var level = 1; level <= (origin.StartsWith("pure", StringComparison.Ordinal) ? 6 : 4); level++)
                Assert.True(GenerationComposites.Build(State(), Master, Request(new GenerationCompositeGroup("Vila", 1, Base with { Level = level, LevelChoices = [new(level, 1)] },
                    Origins: [new(origin, 1)]))).Value!.Generated == 1, $"{origin} N{level}");
    }

    // Contrato, seção 2: peso é finito e não negativo, com soma positiva. Zero é exclusão escolhida, e não impossibilidade.
    [Fact]
    public void AZeroWeightIsAChoiceAndNotAnImpossibleOrigin()
    {
        var zero = Build(new GenerationCompositeGroup("Vila", 12, Base, OriginWeights: [.. ThreeOrigins, new("pure-goddess", 0)])).Groups[0];
        var without = Build(new GenerationCompositeGroup("Vila", 12, Base, OriginWeights: ThreeOrigins)).Groups[0];
        Assert.Equal(("pure-goddess", 0, 0d, 0d, 0), zero.OriginOdds!.Where(row => row.Weight == 0).Select(row => (row.Origin, row.Weight, row.Requested, row.Effective!.Value, row.Drawn)).Single());
        // Deixar de citar ou citar com zero dá os mesmos candidatos.
        Assert.Equal(Text(without.Parts), Text(zero.Parts));

        var high = Base with { Level = 5 };
        var mixed = Build(new GenerationCompositeGroup("Corte", 4, high, OriginWeights: [new("human", 3), new("hybrid-divine-conflict", 0), new("pure-demon", 1), new("pure-goddess", 0)])).Groups[0];
        Assert.Equal([("human", .75, 0d, 0), ("hybrid-divine-conflict", 0d, 0d, 0), ("pure-demon", .25, 1d, 4), ("pure-goddess", 0d, 0d, 0)],
            mixed.OriginOdds!.Select(row => (row.Origin, row.Requested, row.Effective!.Value, row.Drawn)));
        Assert.Equal((4, 4, "pure-demon"), (mixed.Requested, mixed.Generated, Assert.Single(mixed.Parts).Origin));

        // Só a impossível tem peso: há origem possível, mas ela foi excluída. O motivo não é o nível.
        var nothing = Build(new GenerationCompositeGroup("Corte", 4, high, OriginWeights: [new("human", 1), new("pure-demon", 0)])).Groups[0];
        var empty = Assert.Single(nothing.Parts);
        Assert.Equal((4, 0, GenerationComposites.OriginWeightless, null), (nothing.Requested, nothing.Generated, empty.Error, empty.Origin));
        Assert.All(nothing.OriginOdds!, row => Assert.Equal((null, 0), (row.Effective, row.Drawn)));
        // Com nível sorteado, o mesmo pedido tem o que sortear.
        Assert.Equal("human", Assert.Single(Build(new GenerationCompositeGroup("Corte", 4, high with { LevelChoices = [new(2, 1)] }, OriginWeights: [new("human", 1), new("pure-demon", 0)])).Groups[0].Parts).Origin);
    }

    [Fact]
    public void WeightedOriginsNeverDependOnOrderOtherGroupsOrLaterCandidates()
    {
        GenerationCompositeGroup Village(int quantity) => new("Vila", quantity, Base, OriginWeights: ThreeOrigins);
        string Of(GenerationCompositeResult result) => Text(result.Groups.Single(group => group.Name == "Vila"));
        var alone = Build(Village(6));
        Assert.Equal(Of(alone), Of(Build(new("Outro", 3, Base), Village(6) with { OriginWeights = [.. ThreeOrigins.Reverse()] })));
        // Pedir mais só acrescenta: cada origem mantém os candidatos que já tinha.
        var more = Build(Village(12)).Groups[0];
        Assert.All(alone.Groups[0].Parts, part => Assert.Equal(part.Preview!.Candidates.Select(Text),
            more.Parts.Single(item => item.Origin == part.Origin).Preview!.Candidates.Take(part.Requested).Select(Text)));
        // Sem origem no grupo, a resposta é a de antes, sem campo novo.
        Assert.DoesNotContain("rigin", Text(Build(new GenerationCompositeGroup("Vila", 3, Base, [new(1, 3)])).Groups[0] with { Parts = [] }));
    }

    [Fact]
    public void EveryPartIsAnOrdinaryBatchThatReplaysAlone()
    {
        var built = Build(new("Guardas", 3, Base, [new(1, 2), new(4, 1)]), new("Batedores", 2, Base with { SkillPriorities = ["stealth"], OriginPreset = "hybrid-demonic-unawareness" }));
        Assert.Equal((5, 5), (built.Requested, built.Generated));
        var previews = built.Groups.SelectMany(group => group.Parts).Select(part => part.Preview!).ToArray();
        Assert.Equal(3, previews.Select(preview => preview.Seed).Distinct().Count());
        Assert.All(previews, preview => Assert.Equal(Text(preview), Text(GenerationQuickPreview.Build(State(), Master, Ordinary(preview)).Value)));
        Assert.Equal(Text(built), Text(Build(new("Guardas", 3, Base, [new(1, 2), new(4, 1)]), new("Batedores", 2, Base with { SkillPriorities = ["stealth"], OriginPreset = "hybrid-demonic-unawareness" }))));
    }

    [Fact]
    public void OrderAdditionsRemovalsAndFailuresOfOtherGroupsNeverMoveAGroup()
    {
        var guards = new GenerationCompositeGroup("Guardas", 3, Base, [new(1, 2), new(3, 1)]);
        var scouts = new GenerationCompositeGroup("Batedores", 2, Base);
        string Of(GenerationCompositeResult result, string name) => Text(result.Groups.Single(group => group.Name == name));
        var alone = Build(guards);
        Assert.Equal(Of(alone, "Guardas"), Of(Build(guards, scouts), "Guardas"));
        Assert.Equal(Of(alone, "Guardas"), Of(Build(scouts, new("Gigantes", 4, Impossible), guards), "Guardas"));
        Assert.Equal(Of(alone, "Guardas"), Of(Build(guards with { Levels = [new(3, 1), new(1, 2)] }), "Guardas"));
        // Aumentar uma cota só acrescenta: o outro nível fica igual, e os dois que já existiam neste também.
        var larger = Build(guards with { Quantity = 5, Levels = [new(1, 4), new(3, 1)] }).Groups[0].Parts;
        Assert.Equal(Text(alone.Groups[0].Parts[1]), Text(larger[1]));
        Assert.Equal(Text(alone.Groups[0].Parts[0].Preview!.Candidates), Text(larger[0].Preview!.Candidates[..2]));
        // Receitas iguais com nomes diferentes são populações diferentes.
        var twins = Build(scouts, scouts with { Name = "Vigias" });
        Assert.NotEqual(Text(twins.Groups[0].Parts[0].Preview!.Candidates), Text(twins.Groups[1].Parts[0].Preview!.Candidates));
        Assert.NotEqual(Text(alone.Groups), Text(GenerationComposites.Build(State(), Master, Request(guards) with { Seed = "43" }).Value!.Groups));
    }

    [Fact]
    public void AnImpossiblePartStaysEmptyWithItsReasonAndIsNeverReplaced()
    {
        // 250 de FOR não cabe no orçamento do N1 e cabe no do N4: a mesma receita falha só num dos níveis.
        var split = Base with { Limits = new([new(AttributeKind.Strength, Minimum: 250)]) };
        var built = Build(new("Brutos", 5, split, [new(1, 3), new(4, 2)]), new("Gigantes", 4, Impossible), new("Guardas", 2, Base));
        Assert.Equal((11, 4), (built.Requested, built.Generated));
        Assert.Equal([(5, 2), (4, 0), (2, 2)], built.Groups.Select(group => (group.Requested, group.Generated)));
        Assert.Equal((Infeasible, true, 3), (built.Groups[0].Parts[0].Error, built.Groups[0].Parts[0].Preview is null, built.Groups[0].Parts[0].Requested));
        Assert.All(built.Groups[0].Parts[1].Preview!.Candidates, row => Assert.True(row.Attributes.Single(a => a.Kind == AttributeKind.Strength).Base >= 250));
        Assert.Equal(Infeasible, Assert.Single(built.Groups[1].Parts).Error);
        Assert.All(built.Groups.SelectMany(group => group.Parts), part => Assert.NotEqual(part.Preview is null, part.Error is null));
        // Receita fora da faixa também derruba só o próprio grupo, com o próprio motivo.
        var invalid = Build(new("Alto", 1, Base with { Level = 5 }), new("Guardas", 2, Base));
        Assert.Equal(("invalid_generation_quick_request", 2), (invalid.Groups[0].Parts[0].Error, invalid.Generated));
    }

    [Fact]
    public void AmbiguousOrMalformedRequestsAreRefusedWhole()
    {
        void Refused(string error, GenerationCompositeRequest request) => Assert.Equal(error, GenerationComposites.Build(State(), Master, request).Error);
        var ok = new GenerationCompositeGroup("Guardas", 3, Base);
        Assert.Equal("not_found", GenerationComposites.Build(State(), Guid.NewGuid(), Request(ok)).Error);
        Refused("stale_revision", Request(ok) with { ExpectedRevision = 6 });
        foreach (var seed in new[] { "", "-1", "x", "18446744073709551616" }) Refused("invalid_generation_composite", Request(ok) with { Seed = seed });
        Refused("invalid_generation_composite", Request());
        Refused("invalid_generation_composite", new(7, "42", null!));
        Refused("invalid_generation_composite", Request([null!]));
        Refused("invalid_generation_composite", Request(ok with { Recipe = null! }));
        Refused("invalid_generation_composite", Request(ok with { Quantity = 0 }));
        Refused("invalid_generation_composite", Request(ok, ok with { Name = "guardas" }));
        foreach (var name in new[] { null!, "", " Guardas", "Guar\ndas", new string('x', 61), "Sa\u0303o", "\ud800" }) Refused("invalid_generation_composite", Request(ok with { Name = name }));
        Refused("invalid_generation_composite", Request([.. Enumerable.Range(0, 9).Select(i => ok with { Name = $"G{i}", Quantity = 1 })]));
        Refused("generation_composite_candidate_limit", Request(ok with { Quantity = 20 }, ok with { Name = "Outro", Quantity = 1 }));
        Refused("generation_composite_candidate_limit", Request(ok with { Quantity = int.MaxValue }, ok with { Name = "Outro", Quantity = int.MaxValue }));
        // A soma das cotas nunca é ajustada para caber na quantidade.
        Refused("generation_composite_quota_mismatch", Request(ok with { Levels = [new(1, 1), new(2, 1)] }));
        Refused("generation_composite_quota_mismatch", Request(ok with { Potentials = [new(1, int.MaxValue), new(2, int.MaxValue)] }));
        Refused("generation_composite_quota_axes", Request(ok with { Levels = [new(1, 3)], Potentials = [new(1, 3)] }));
        foreach (var levels in new GenerationCompositeLevelCount[][] { [], [null!], [new(1, 0), new(2, 3)], [new(1, -1), new(2, 4)], [new(1, 1), new(1, 2)] })
            Refused("invalid_generation_composite_quota", Request(ok with { Levels = levels }));
        Refused("invalid_generation_composite_quota", Request(ok with { Potentials = [new(1, 1), new(1.0m, 2)] }));
        Refused("generation_composite_quota_mismatch", Request(ok with { Origins = [new("human", 2)] }));
        Refused("generation_composite_quota_axes", Request(ok with { Origins = [new("human", 3)], OriginWeights = [new("human", 1)] }));
        Refused("generation_composite_quota_axes", Request(ok with { Levels = [new(1, 3)], OriginWeights = [new("human", 1)] }));
        Refused("invalid_generation_composite_quota", Request(ok with { Origins = [new("human", 1), new("human", 2)] }));
        Refused("invalid_generation_composite_quota", Request(ok with { Origins = [] }));
        // Profano é escolha individual do mestre (D09-017) e nunca sai de um sorteio nem de uma cota.
        foreach (var origin in new[] { null!, "", "Human", "elfo", "profane-authored" })
        {
            Refused("invalid_generation_composite_origin", Request(ok with { Origins = [new(origin, 3)] }));
            Refused("invalid_generation_composite_origin", Request(ok with { OriginWeights = [new(origin, 1)] }));
        }
        foreach (var weights in new GenerationCompositeOriginWeight[][] { [], [null!], [new("human", 0)], [new("human", 0), new("pure-demon", 0)], [new("human", -1), new("pure-demon", 2)], [new("human", 1_000_001)], [new("human", 1), new("human", 1)] })
            Refused("invalid_generation_composite_origin", Request(ok with { OriginWeights = weights }));
        // Plano de um indivíduo não tem campo: Relíquia, Inata e aquisição nunca entram num lote composto.
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        foreach (var field in new[] { "initialRelics", "initialImmortals", "seedOverrides" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationCompositeGroup>(JsonSerializer.Serialize(ok, options)[..^1] + $",\"{field}\":[]}}", options));
    }

    [PostgresFact]
    public async Task PartsAreSavedReopenedAndConfirmedSeparatelyAndOnlyInTheirOwnCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var outsider = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Composite fixture", default);
        var other = await store.Create(outsider.Id, Guid.NewGuid(), "Outra mesa", default);
        async Task<CampaignState> Current(Guid id) { await using var tx = await store.Begin(id, default); return tx.State; }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await Current(campaign)).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await Current(campaign);
        GenerationCompositeGroup[] groups = [new("Guardas", 3, Base, [new(1, 2), new(3, 1)]), new("Gigantes", 2, Impossible)];
        Assert.Equal("not_found", GenerationComposites.Build(await Current(other), gm.Id, new(0, "42", groups)).Error);
        var built = GenerationComposites.Build(state, gm.Id, new(state.Revision, "42", groups)).Value!;
        // Pré-visualizar não grava nada.
        Assert.Equal(Text(state), Text(await Current(campaign)));
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = new List<(Guid Id, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review)>();
        foreach (var part in built.Groups.SelectMany(group => group.Parts).Where(part => part.Preview is not null))
        {
            var preview = part.Preview!;
            var review = preview.Candidates.Select(row => new GenerationQuickReviewRow(row.Slot, false, true, false, $"N{part.Level} {row.Slot + 1}")).ToArray();
            var draft = await drafts.Save(campaign, gm, new(Guid.NewGuid(), 0, preview.RecipeVersion, preview.AlgorithmVersion, Ordinary(preview), review, SheetRules.MasteryBudgetVersion));
            Assert.True(draft.IsSuccess, draft.Error);
            Assert.Equal(Text(preview), Text(draft.Value!.Preview));
            saved.Add((draft.Value.DraftId, preview, review));
        }
        Assert.Equal(2, saved.Count);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        async Task Confirm((Guid Id, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review) item, long draftRevision)
        {
            var request = new GenerationStarterRequest(draftRevision, (await Current(campaign)).Revision, item.Review);
            var prepared = await service.Prepare(campaign, gm, item.Id, request);
            Assert.True(prepared.IsSuccess, prepared.Error);
            var confirmed = await service.Confirm(campaign, gm, item.Id, new(Guid.NewGuid(), prepared.Value!.Seal, request));
            Assert.True(confirmed.IsSuccess, confirmed.Error);
        }
        await Confirm(saved[0], 1);
        Assert.Equal(2, (await Current(campaign)).Characters.Count);
        // Confirmar uma parte muda a campanha: a outra continua guardada e só segue depois de revalidada, com os mesmos candidatos.
        var stale = (await drafts.Read(campaign, gm, saved[1].Id)).Value!;
        Assert.True(stale.RequiresRevalidation);
        var moved = await drafts.Revalidate(campaign, gm, saved[1].Id, new(stale.DraftRevision, (await Current(campaign)).Revision));
        Assert.True(moved.IsSuccess, moved.Error);
        Assert.Equal(Text(saved[1].Preview.Candidates), Text(moved.Value!.Preview.Candidates));
        await Confirm(saved[1], moved.Value.DraftRevision);
        Assert.Equal(["N1 1", "N1 2", "N3 1"], (await Current(campaign)).Characters.Select(c => c.Name).Order());
        Assert.Empty((await Current(other)).Characters);
    }
}
