using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Application.GenerationQuickFactOrigin;

namespace Dualidade.Tests;

// D09-137: a explicação é conferida contra o próprio motor. O que ela chama de definido não pode variar com a seed, e o que chama de sorteado precisa variar.
public sealed class GenerationQuickExplanationTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly AttributeKind[] Kinds = Enum.GetValues<AttributeKind>();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state) => new(state.Revision, "42", 1, 4, 1, 10000, 0);

    private static GenerationQuickFact[] Facts(CampaignState state, GenerationQuickRequest request, int slot = 0)
    {
        var built = GenerationQuickExplanation.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!.Candidates.Single(row => row.Slot == slot).Facts;
    }
    private static GenerationQuickFact Fact(GenerationQuickFact[] facts, string property) => facts.Single(fact => fact.Property == property);

    // Repete a receita com muitas seeds, também nas etapas regeneradas, e confere cada rótulo com os valores que o motor deu.
    private static Dictionary<string, GenerationQuickFactOrigin> AgreesWithTheEngine(CampaignState state, GenerationQuickRequest request)
    {
        var seen = new Dictionary<(string Property, decimal Level, decimal Potential), (GenerationQuickFactOrigin Origin, HashSet<decimal> Values, int Count)>();
        for (var seed = 1; seed <= 80; seed++)
        {
            var next = request with
            {
                Seed = $"{seed}",
                SeedOverrides = request.SeedOverrides?.Select(item => item with
                {
                    SkillsSeed = item.SkillsSeed is null ? null : $"{seed + 1000}",
                    MasteriesSeed = item.MasteriesSeed is null ? null : $"{seed + 2000}",
                    AttributesSeed = item.AttributesSeed is null ? null : $"{seed + 3000}"
                }).ToArray()
            };
            var facts = Facts(state, next);
            var (level, potential) = (Fact(facts, "level").Value, Fact(facts, "potential").Value);
            foreach (var fact in facts)
            {
                // Nível e Potencial são sorteados antes de tudo; o resto é comparado entre candidatos iguais nos dois.
                var key = fact.Property is "level" or "potential" or "stock" ? (fact.Property, 0m, 0m) : (fact.Property, level, potential);
                var (origin, values, count) = seen.TryGetValue(key, out var known) ? known : (fact.Origin, [], 0);
                Assert.Equal(origin, fact.Origin);
                values.Add(fact.Value);
                seen[key] = (origin, values, count + 1);
            }
        }
        foreach (var (key, (origin, values, count)) in seen)
        {
            Assert.NotEqual(Unknown, origin);
            if (origin is Drawn or WeightsDrawn)
                Assert.True(count < 20 || values.Count > 1, $"{key} é {origin} e nunca variou");
            else
                Assert.True(values.Count == 1, $"{key} é {origin} e variou: {string.Join(", ", values)}");
        }
        return seen.GroupBy(item => item.Key.Property).ToDictionary(group => group.Key, group => group.First().Value.Origin);
    }

    [Fact]
    public void WhatIsCalledDefinedNeverVariesAndWhatIsCalledDrawnReallyDoes()
    {
        var state = State();
        var request = Request(state);
        var skills = SheetCatalog.Skills.Order(StringComparer.Ordinal).ToArray();
        var budget = GenerationQuickPreview.Build(state, Master, request).Value!.Budget.Skills;

        // Sem variabilidade, atributos e maestrias da primeira geração não têm sorteio; perícias têm.
        var plain = AgreesWithTheEngine(state, request with { SkillPriorities = [skills[0]], MasteryPriorities = ["bows"] });
        Assert.All(plain.Where(item => item.Key.StartsWith("attribute:", StringComparison.Ordinal) || item.Key.StartsWith("natural:", StringComparison.Ordinal)
            || item.Key.StartsWith("mastery:", StringComparison.Ordinal)), item => Assert.Equal(Determined, item.Value));
        Assert.All(skills, id => Assert.Equal(Drawn, plain[$"skill:{id}"]));
        Assert.Equal([Recipe, Recipe, Recipe], [plain["level"], plain["potential"], plain["stock"]]);

        // Com variabilidade: piso igual ao teto continua definido.
        var varied = AgreesWithTheEngine(state, request with
        {
            Variability = 1,
            Limits = new([new(AttributeKind.Strength, 30, 30), new(AttributeKind.Will, Maximum: 25), new(AttributeKind.Precision, 12)],
                [new(skills[0], Excluded: true), new(skills[1], 3, 3), new(skills[2], Minimum: 1)])
        });
        Assert.Equal(Determined, varied["attribute:0"]);
        Assert.All(Kinds.Where(kind => kind != AttributeKind.Strength), kind => Assert.Equal(WeightsDrawn, varied[$"attribute:{(int)kind}"]));
        Assert.Equal([Determined, Determined, Drawn], [varied[$"skill:{skills[0]}"], varied[$"skill:{skills[1]}"], varied[$"skill:{skills[2]}"]]);

        // Mínimos que gastam tudo, tetos que só cabem cheios e um único aberto: não sobra sorteio.
        var spread = skills.Select((id, index) => new GenerationQuickSkillLimit(id, Minimum: budget / skills.Length + (index < budget % skills.Length ? 1 : 0))).ToArray();
        Assert.DoesNotContain(AgreesWithTheEngine(state, request with { Limits = new(null, spread) }), item => item.Value == Drawn);
        Assert.DoesNotContain(AgreesWithTheEngine(state, request with { Limits = new(null, [.. spread.Select(limit => limit with { Minimum = null, Maximum = limit.Minimum })]) }), item => item.Value == Drawn);
        var alone = spread.Skip(1).Select(limit => limit with { Maximum = limit.Minimum }).ToArray();
        Assert.DoesNotContain(AgreesWithTheEngine(state, request with { Limits = new(null, alone) }), item => item.Value == Drawn);
        var tight = Kinds.Skip(1).Select(kind => new GenerationQuickAttributeLimit(kind, 20, 20)).ToArray();
        Assert.DoesNotContain(AgreesWithTheEngine(state, request with { Variability = 1, Limits = new(tight) }), item => item.Value == WeightsDrawn);
        // Mínimos quase no orçamento inteiro ainda deixam pontos para dividir; o mínimo conta o natural.
        var almost = GenerationQuickPreview.Build(state, Master, request).Value!.Candidates[0].Attributes
            .Select(item => new GenerationQuickAttributeLimit(item.Kind, Minimum: (int)item.Natural + item.Invested - 2)).ToArray();
        var left = AgreesWithTheEngine(state, request with { Variability = 1, Limits = new(almost) });
        Assert.All(Kinds, kind => Assert.Equal(WeightsDrawn, left[$"attribute:{(int)kind}"]));
    }

    [Fact]
    public void DrawnGeneticsLevelPinsAndRerollsKeepTheirOwnOrigin()
    {
        var state = State();
        var skills = SheetCatalog.Skills.Order(StringComparer.Ordinal).ToArray();
        var drawn = AgreesWithTheEngine(state, Request(state) with
        {
            Variability = .5m,
            Genetics = new([new(1, 3), new(2, 1)], new(500, 1500)),
            LevelChoices = [new(1, 1), new(3, 1)]
        });
        Assert.Equal([Drawn, Drawn, Drawn], [drawn["level"], drawn["potential"], drawn["stock"]]);
        var single = AgreesWithTheEngine(state, Request(state) with { Genetics = new([new(2, 9)], new(700, 700)), LevelChoices = [new(3, 5)] });
        Assert.Equal([Determined, Determined, Determined], [single["level"], single["potential"], single["stock"]]);

        var request = Request(state) with { Variability = 1 };
        var row = GenerationQuickPreview.Build(state, Master, request).Value!.Candidates[0];
        var strength = row.Attributes[0].Invested;
        var pinned = AgreesWithTheEngine(state, request with
        {
            SeedOverrides = [new(0, "1", "1", "1", [new(AttributeKind.Strength, strength, GenerationPinOrigin.Manual)],
                [new(skills[0], 2, GenerationPinOrigin.Preserved), new(skills[1], 0)], [new("bows", 1, GenerationPinOrigin.Preserved)])]
        });
        Assert.Equal([Manual, WeightsDrawn], [pinned["attribute:0"], pinned["attribute:1"]]);
        Assert.Equal([Preserved, Pinned, Drawn], [pinned[$"skill:{skills[0]}"], pinned[$"skill:{skills[1]}"], pinned[$"skill:{skills[2]}"]]);
        // Regenerar maestrias sorteia pesos; a primeira geração não.
        Assert.Equal([Preserved, WeightsDrawn], [pinned["mastery:bows"], pinned["mastery:shields"]]);
        // Com todos fixados menos um, o último recebe a sobra: não há sorteio nele.
        var last = AgreesWithTheEngine(state, request with
        {
            SeedOverrides = [new(0, "1", null, "1", [.. row.Attributes.Skip(1).Select(item => new GenerationQuickAttributePin(item.Kind, item.Invested))],
                [.. row.Skills.Skip(1).Select(item => new GenerationQuickSkillPin(item.Id, item.Points))])]
        });
        Assert.Equal([Determined, Pinned], [last["attribute:0"], last["attribute:1"]]);
        Assert.Equal([Determined, Pinned], [last[$"skill:{row.Skills[0].Id}"], last[$"skill:{row.Skills[1].Id}"]]);
        var budget = GenerationQuickPreview.Build(state, Master, request).Value!.Budget.Masteries;
        var spent = AgreesWithTheEngine(state, request with { SeedOverrides = [new(0, null, "1", MasteryPins: [new("bows", budget)])] });
        Assert.Equal([Pinned, Determined], [spent["mastery:bows"], spent["mastery:shields"]]);

        var granted = AgreesWithTheEngine(state, request with { InitialNaturals = [new(Guid.NewGuid(), 0, AttributeKind.Will, 777, 0, "SEGREDO")] });
        Assert.Equal([Granted, Determined], [granted["natural:5"], granted["natural:0"]]);
    }

    [Fact]
    public void ParametersAreOnlyWhatTheRecipeAskedForThatValueAndValuesAreTheOnesOfThePreview()
    {
        var state = State();
        var skills = SheetCatalog.Skills.Order(StringComparer.Ordinal).ToArray();
        var request = Request(state) with
        {
            Quantity = 3,
            Variability = .25m,
            SkillPriorities = [skills[0]],
            MasteryPriorities = ["bows"],
            Genetics = new([new(1, 3), new(2, 4)], new(5, 9)),
            Limits = new([new(AttributeKind.Speed, Minimum: 15, Weight: 7), new(AttributeKind.Will, Maximum: 40)],
                [new(skills[0], Minimum: 1), new(skills[1], Maximum: 6, Weight: 3), new(skills[2], Excluded: true)]),
            InitialNaturals = [new(Guid.NewGuid(), 1, AttributeKind.Will, 30, 2, "SEGREDO")]
        };
        Assert.Null(GenerationQuickPreview.Build(state, Master, request).Error);
        var preview = GenerationQuickPreview.Build(state, Master, request).Value!;
        var result = GenerationQuickExplanation.Build(state, Master, request).Value!;
        Assert.Equal([0, 1, 2], result.Candidates.Select(row => row.Slot));
        foreach (var (row, facts) in preview.Candidates.Zip(result.Candidates.Select(item => item.Facts)))
        {
            Assert.Equal(facts.Length, facts.Select(fact => fact.Property).Distinct().Count());
            Assert.Equal(3 + 12 + row.Skills.Length + 10, facts.Length);
            Assert.Equal((4m, row.Genetics!.Potential, row.Genetics.EnergyStock), (Fact(facts, "level").Value, Fact(facts, "potential").Value, Fact(facts, "stock").Value));
            Assert.All(row.Attributes, item => Assert.Equal((item.Natural, (decimal)item.Invested),
                (Fact(facts, $"natural:{(int)item.Kind}").Value, Fact(facts, $"attribute:{(int)item.Kind}").Value)));
            Assert.All(row.Skills, item => Assert.Equal(item.Points, Fact(facts, $"skill:{item.Id}").Value));
            Assert.All(row.Masteries!, item => Assert.Equal(item.Rank, Fact(facts, $"mastery:{item.Id}").Value));
            Assert.Equal(row.Slot == 1 ? Granted : Determined, Fact(facts, "natural:5").Origin);
        }
        string Text(string property, int slot = 0) => string.Join(" ", Fact(result.Candidates[slot].Facts, property).Parameters.Select(item => $"{item.Kind}{item.Value}"));
        Assert.Equal(result.Candidates[0].Facts.Single(fact => fact.Property == "potential").Value == 1 ? "Weight3" : "Weight4", Text("potential"));
        Assert.Equal("Minimum5 Maximum9", Text("stock"));
        Assert.Equal("", Text("level"));
        Assert.Equal(["", "Weight7 Minimum15", "Maximum40"], [Text("attribute:0"), Text("attribute:1"), Text("attribute:5")]);
        Assert.Equal(["Conventional10", ""], [Text("natural:5"), Text("natural:5", 1)]);
        Assert.Equal(["Priority4 Minimum1", "Weight3 Maximum6", "Excluded", ""], skills.Take(4).Select(id => Text($"skill:{id}")));
        Assert.Equal(["Priority4", ""], [Text("mastery:bows"), Text("mastery:shields")]);
        Assert.DoesNotContain("SEGREDO", JsonSerializer.Serialize(result));

        result = GenerationQuickExplanation.Build(state, Master, Request(state) with
        {
            Specialization = 50,
            Primary = [AttributeKind.Strength, AttributeKind.Speed],
            Secondary = [AttributeKind.Constitution, AttributeKind.Precision],
            Limits = new([new(AttributeKind.Will, Maximum: 40)])
        }).Value!;
        Assert.Equal(["Primary55", "Primary55", "Secondary29", "Secondary29", "Unprioritized16", "Unprioritized16 Maximum40"], Kinds.Select(kind => Text($"attribute:{(int)kind}")));
    }

    [Fact]
    public void OnlyTheGameMasterAsksInvalidRecipesKeepTheirErrorAndPlansAreNotGuessed()
    {
        var state = State();
        var request = Request(state) with { Variability = .25m };
        var before = JsonSerializer.Serialize(state);
        foreach (var actor in new[] { Player, Guid.NewGuid() })
            Assert.Equal("not_found", GenerationQuickExplanation.Build(state, actor, request).Error);
        Assert.Equal("stale_revision", GenerationQuickExplanation.Build(state, Master, request with { ExpectedRevision = state.Revision + 1 }).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickExplanation.Build(state, Master, request with { Quantity = 0 }).Error);

        var immortal = Facts(state, request with { Level = 5, InitialImmortals = [new(0, "Momento", "SEGREDO", 30, true)] });
        Assert.All(immortal.Where(fact => fact.Property.StartsWith("natural:", StringComparison.Ordinal) || fact.Property.StartsWith("attribute:", StringComparison.Ordinal)),
            fact => Assert.Equal(Unknown, fact.Origin));
        Assert.All(immortal.Where(fact => fact.Property.StartsWith("skill:", StringComparison.Ordinal)), fact => Assert.Equal(Drawn, fact.Origin));

        // Política de maestria incompatível: a prévia não tem a lista, e nada é dito sobre ela.
        var conflict = state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] };
        Assert.Null(GenerationQuickPreview.Build(conflict, Master, request).Value!.Candidates[0].Masteries);
        Assert.DoesNotContain(Facts(conflict, request), fact => fact.Property.StartsWith("mastery:", StringComparison.Ordinal));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }
}
