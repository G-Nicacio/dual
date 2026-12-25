using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Application.GenerationQuickLimitSide;

namespace Dualidade.Tests;

public sealed class GenerationQuickLimitCheckTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly AttributeKind[] Kinds = Enum.GetValues<AttributeKind>();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state, GenerationQuickLimits? limits) =>
        new(state.Revision, "42", 1, 4, 1, 10000, 0.25m, Limits: limits);
    private static GenerationQuickLimitRow Only(CampaignState state, GenerationQuickLimits limits)
    {
        var result = GenerationQuickLimitCheck.Build(state, Master, Request(state, limits));
        Assert.True(result.IsSuccess, result.Error);
        return Assert.Single(result.Value!.Potentials);
    }
    private static GenerationQuickLimitRef Of(GenerationQuickLimitSide side, AttributeKind kind) => new(side, kind);
    private static GenerationQuickLimitRef Of(GenerationQuickLimitSide side, string skill) => new(side, Skill: skill);
    private static bool Previews(CampaignState state, GenerationQuickLimits limits) => GenerationQuickPreview.Build(state, Master, Request(state, limits)).IsSuccess;

    [Fact]
    public void NamesOnlyTheLimitsWhoseRemovalReallyMakesThePreviewPass()
    {
        var state = State();
        var total = (int)GenerationQuickPreview.Build(state, Master, Request(state, null)).Value!.Candidates[0].Attributes.Sum(a => a.Base);

        // O pedido impossível é um só; o teto folgado e o piso baixo não são apontados.
        var limits = new GenerationQuickLimits([new(AttributeKind.Strength, total * 2), new(AttributeKind.Speed, 2, total), new(AttributeKind.Constitution, Maximum: total)]);
        var row = Only(state, limits);
        Assert.Equal(GenerationQuickOddsStatus.Excluded, row.Status);
        var conflict = Assert.Single(row.Conflicts);
        Assert.Equal(GenerationQuickLimitGroup.Attributes, conflict.Group);
        Assert.Equal([Of(Minimum, AttributeKind.Strength)], conflict.Singles);
        Assert.True(conflict.FitsWithoutMinimums);
        Assert.False(conflict.FitsWithoutCeilings);
        Assert.False(Previews(state, limits));
        Assert.True(Previews(state, limits with { Attributes = limits.Attributes![1..] }));

        // Dois pisos que só não cabem juntos: qualquer um dos dois resolve, e os dois aparecem.
        var pair = Assert.Single(Only(state, new([new(AttributeKind.Strength, total * 2 / 3), new(AttributeKind.Speed, total * 2 / 3)])).Conflicts);
        Assert.Equal([Of(Minimum, AttributeKind.Strength), Of(Minimum, AttributeKind.Speed)], pair.Singles);

        // Três desses: tirar um não basta, e nenhum é escolhido como culpado.
        var trio = Assert.Single(Only(state, new(Kinds[..3].Select(kind => new GenerationQuickAttributeLimit(kind, total * 2 / 3)).ToArray())).Conflicts);
        Assert.Empty(trio.Singles);
        Assert.True(trio.FitsWithoutMinimums);
        Assert.False(trio.FitsWithoutCeilings);

        // Tetos que não gastam o orçamento.
        var low = Assert.Single(Only(state, new(Kinds.Select(kind => new GenerationQuickAttributeLimit(kind, Maximum: 1)).ToArray())).Conflicts);
        Assert.Equal(Kinds.Select(kind => Of(Maximum, kind)), low.Singles);
        Assert.False(low.FitsWithoutMinimums);
        Assert.True(low.FitsWithoutCeilings);
    }

    [Fact]
    public void EachGroupIsCheckedWithoutTheOtherAndExclusionsAndWeightsAreHandled()
    {
        var state = State();
        var excluded = SheetCatalog.Skills.Select((id, index) => new GenerationQuickSkillLimit(id, Excluded: index > 1, Weight: index <= 1 ? 7 : null)).ToArray();
        var both = Only(state, new([new(AttributeKind.Strength, int.MaxValue)], excluded));
        Assert.Equal([GenerationQuickLimitGroup.Attributes, GenerationQuickLimitGroup.Skills], both.Conflicts.Select(conflict => conflict.Group));
        Assert.Equal([Of(Minimum, AttributeKind.Strength)], both.Conflicts[0].Singles);
        var budget = GenerationQuickPreview.Build(state, Master, Request(state, null)).Value!.Budget.Skills;
        Assert.InRange(budget, 21, 30); // Duas perícias livres guardam 20; com três, cabe.
        Assert.Equal(excluded[2..].Select(limit => Of(Excluded, limit.Id)), both.Conflicts[1].Singles);
        Assert.False(both.Conflicts[1].FitsWithoutMinimums);
        Assert.True(both.Conflicts[1].FitsWithoutCeilings);

        // Com uma livre só, devolver uma única perícia não basta.
        var tight = Assert.Single(Only(state, new(Skills: SheetCatalog.Skills[1..].Select(id => new GenerationQuickSkillLimit(id, Excluded: true)).ToArray())).Conflicts);
        Assert.Empty(tight.Singles);
        Assert.True(tight.FitsWithoutCeilings);

        // Só o grupo que não cabe aparece; peso sozinho nunca impede.
        Assert.Equal(GenerationQuickLimitGroup.Skills, Assert.Single(Only(state, new([new(AttributeKind.Strength, 2)], excluded)).Conflicts).Group);
        var weighted = Only(state, new(Skills: [new(SheetCatalog.Skills[0], Weight: 7)]));
        Assert.Equal(GenerationQuickOddsStatus.Feasible, weighted.Status);
        Assert.Empty(weighted.Conflicts);
        // Tirar o limite de um atributo com peso deixa só o peso, e não uma entrada vazia.
        Assert.Equal([Of(Minimum, AttributeKind.Strength)], Assert.Single(Only(state, new([new(AttributeKind.Strength, int.MaxValue, Weight: 7)])).Conflicts).Singles);
    }

    [Fact]
    public void EveryAnswerMatchesAnIndependentTrialOfThePreview()
    {
        var state = State();
        var scale = (int)GenerationQuickPreview.Build(state, Master, Request(state, null)).Value!.Candidates[0].Attributes.Sum(a => a.Base) / 3;
        var random = new Random(188);
        var statuses = new HashSet<GenerationQuickOddsStatus>();
        for (var round = 0; round < 60; round++)
        {
            var limits = new GenerationQuickLimits(Kinds.Where(_ => random.Next(3) > 0).Select(kind =>
            {
                var minimum = random.Next(1, scale);
                return random.Next(3) switch
                {
                    0 => new GenerationQuickAttributeLimit(kind, minimum),
                    1 => new GenerationQuickAttributeLimit(kind, Maximum: minimum),
                    _ => new GenerationQuickAttributeLimit(kind, minimum, minimum + random.Next(scale / 4))
                };
            }).DefaultIfEmpty(new(AttributeKind.Strength, 1)).ToArray());
            var row = Only(state, limits);
            statuses.Add(row.Status);
            Assert.Equal(Previews(state, limits), row.Status == GenerationQuickOddsStatus.Feasible);
            if (row.Status == GenerationQuickOddsStatus.Feasible)
                continue;
            var expected = new List<GenerationQuickLimitRef>();
            foreach (var limit in limits.Attributes!)
            {
                bool Relieves(GenerationQuickAttributeLimit loose) => Previews(state, new(limits.Attributes!.Select(item => item == limit ? loose : item)
                    .Where(item => item.Minimum is not null || item.Maximum is not null).ToArray()));
                if (limit.Minimum is not null && Relieves(limit with { Minimum = null })) expected.Add(Of(Minimum, limit.Kind));
                if (limit.Maximum is not null && Relieves(limit with { Maximum = null })) expected.Add(Of(Maximum, limit.Kind));
            }
            Assert.Equal(expected, Assert.Single(row.Conflicts).Singles);
        }
        Assert.Equal(2, statuses.Count);
    }

    [Fact]
    public void AnswersPerPotentialWithoutDependingOnSeedQuantityOrPins()
    {
        var state = State();
        decimal Sum(decimal potential) => GenerationQuickPreview.Build(state, Master, Request(state, null) with { Potential = potential }).Value!.Candidates[0].Attributes.Sum(a => a.Base);
        var request = Request(state, new([new(AttributeKind.Strength, (int)Sum(1) - 4)])) with { Genetics = new([new(2, 1), new(0.5m, 7), new(1, 2)]) };
        var built = GenerationQuickLimitCheck.Build(state, Master, request).Value!;
        var odds = GenerationQuickOdds.Build(state, Master, request).Value!;
        Assert.Equal(odds.Potentials.Select(row => (row.Potential, row.Status)), built.Potentials.Select(row => (row.Potential, row.Status)));
        Assert.Contains(built.Potentials, row => row.Status == GenerationQuickOddsStatus.Feasible);
        Assert.Contains(built.Potentials, row => row.Status == GenerationQuickOddsStatus.Excluded);
        Assert.Equal(JsonSerializer.Serialize(built), JsonSerializer.Serialize(GenerationQuickLimitCheck.Build(state, Master,
            request with { Seed = "7", Quantity = 20, SeedOverrides = [new(0, "9", AttributesSeed: "9")] }).Value));
    }

    private static Result<GenerationQuickLimitCheckResult> Pinned(CampaignState state, GenerationQuickLimits limits, params GenerationQuickStageSeed[] pins) =>
        GenerationQuickLimitCheck.Build(state, Master, Request(state, limits) with { Quantity = 3, SeedOverrides = pins });
    private static GenerationQuickRow Drawn(CampaignState state, int slot, GenerationQuickLimits? limits = null) =>
        GenerationQuickPreview.Build(state, Master, Request(state, limits) with { Quantity = 3 }).Value!.Candidates[slot];

    [Fact]
    public void PinnedValuesNameEveryLimitThatAloneAlreadyRefusesThem()
    {
        var state = State();
        var row = Drawn(state, 1);
        var random = new Random(188);
        var statuses = new HashSet<GenerationQuickOddsStatus>();
        for (var round = 0; round < 60; round++)
        {
            // Todos os valores fixados: a resposta certa é só comparar cada valor com a própria faixa.
            var skills = random.Next(2) == 0;
            var values = skills ? row.Skills.Select(skill => (Attribute: (AttributeKind?)null, Skill: (string?)skill.Id, Value: (decimal)skill.Points)).ToArray()
                : row.Attributes.Select(entry => (Attribute: (AttributeKind?)entry.Kind, Skill: (string?)null, Value: entry.Base)).ToArray();
            var chosen = values.OrderBy(_ => random.Next()).Take(3).OrderBy(entry => Array.IndexOf(values, entry)).Select(entry =>
            {
                var floor = Math.Max(0, (int)entry.Value + random.Next(-3, 2));
                return (entry, Minimum: floor, Maximum: Math.Min(10000, floor + random.Next(0, 4)));
            }).Where(limit => !skills || limit.Maximum <= 10).ToArray();
            if (chosen.Length == 0)
                continue;
            var limits = skills ? new GenerationQuickLimits(Skills: chosen.Select(limit => new GenerationQuickSkillLimit(limit.entry.Skill!, limit.Minimum, limit.Maximum)).ToArray())
                : new GenerationQuickLimits(chosen.Select(limit => new GenerationQuickAttributeLimit(limit.entry.Attribute!.Value, limit.Minimum, limit.Maximum)).ToArray());
            if (!GenerationQuickPreview.Build(state, Master, Request(state, limits) with { Quantity = 3 }).IsSuccess)
                continue;
            var pin = skills ? new GenerationQuickStageSeed(1, "9", SkillPins: row.Skills.Select(skill => new GenerationQuickSkillPin(skill.Id, skill.Points)).ToArray())
                : new GenerationQuickStageSeed(1, AttributesSeed: "9", AttributePins: row.Attributes.Select(entry => new GenerationQuickAttributePin(entry.Kind, entry.Invested)).ToArray());
            var result = Pinned(state, limits, pin);
            Assert.True(result.IsSuccess, result.Error);
            Assert.All(result.Value!.Potentials, item => Assert.Equal(GenerationQuickOddsStatus.Feasible, item.Status));
            var answer = Assert.Single(result.Value.Pinned!);
            Assert.Equal(1, answer.Slot);
            statuses.Add(answer.Status);
            var expected = chosen.SelectMany(limit => new[] { (Side: Minimum, Broken: limit.entry.Value < limit.Minimum, limit.entry), (Side: Maximum, Broken: limit.entry.Value > limit.Maximum, limit.entry) })
                .Where(limit => limit.Broken).Select(limit => new GenerationQuickLimitRef(limit.Side, limit.entry.Attribute, limit.entry.Skill)).ToArray();
            Assert.Equal(expected.Length == 0 ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Excluded, answer.Status);
            if (expected.Length == 0)
                Assert.Empty(answer.Conflicts);
            else
                Assert.Equal(expected, Assert.Single(answer.Conflicts).Limits);
        }
        Assert.Equal(2, statuses.Count);
    }

    [Fact]
    public void PinnedConflictsStaySeparateFromTheRecipeAndUnprovenCasesPointAtNothing()
    {
        var state = State();
        var row = Drawn(state, 0);
        var ids = SheetCatalog.Skills;
        var budget = row.Skills.Sum(skill => skill.Points);
        var zeros = ids[..^3].Select(id => new GenerationQuickSkillPin(id, 0)).ToArray();
        GenerationQuickStageSeed Skills(params GenerationQuickSkillPin[] pins) => new(0, "9", SkillPins: pins);
        GenerationQuickPinRow One(GenerationQuickLimits limits, GenerationQuickStageSeed pin) => Assert.Single(Pinned(state, limits, pin).Value!.Pinned!);

        // Treze zeros deixam três perícias livres. Cada teto sozinho cabe; os três juntos, não: nenhum é apontado.
        Assert.InRange(budget, 21, 30);
        var cap = (budget - 1) / 3;
        Assert.True(cap + 20 >= budget);
        var together = One(new(Skills: ids[^3..].Select(id => new GenerationQuickSkillLimit(id, Maximum: cap)).ToArray()), Skills(zeros));
        Assert.Equal(GenerationQuickOddsStatus.Excluded, together.Status);
        Assert.Empty(Assert.Single(together.Conflicts).Limits);

        // Um teto numa perícia livre também pode ser recusado pelos valores fixados nas outras.
        var free = One(new(Skills: [new(ids[^1], Maximum: budget - 21)]), Skills(zeros));
        Assert.Equal([Of(Maximum, ids[^1])], Assert.Single(free.Conflicts).Limits);

        // Os dois grupos aparecem; peso e limite folgado, não. Exclusão contra valor fixado conta, e zero fixado aceita exclusão.
        var strength = row.Attributes.Single(entry => entry.Kind == AttributeKind.Strength);
        var both = One(new([new(AttributeKind.Strength, (int)strength.Base + 1, Weight: 3), new(AttributeKind.Speed, 1)], [new(ids[0], Excluded: true), new(ids[1], Excluded: true), new(ids[2], Weight: 9)]),
            new(0, "9", AttributesSeed: "9", AttributePins: [new(AttributeKind.Strength, strength.Invested)], SkillPins: [new(ids[0], 2), new(ids[1], 0)]));
        Assert.Equal([GenerationQuickLimitGroup.Attributes, GenerationQuickLimitGroup.Skills], both.Conflicts.Select(conflict => conflict.Group));
        Assert.Equal([Of(Minimum, AttributeKind.Strength)], both.Conflicts[0].Limits);
        Assert.Equal([Of(Excluded, ids[0])], both.Conflicts[1].Limits);

        // Limites que já não cabem sem os valores, ou valores que não fecham sem os limites: não é um conflito entre os dois.
        foreach (var unproven in new[]
        {
            One(new(Skills: ids[1..].Select(id => new GenerationQuickSkillLimit(id, Excluded: true)).ToArray()), Skills(new GenerationQuickSkillPin(ids[0], 1))),
            One(new(Skills: [new(ids[0], Maximum: 5)]), Skills(ids.Select(id => new GenerationQuickSkillPin(id, 10)).ToArray()))
        })
        {
            Assert.Equal(GenerationQuickOddsStatus.Unknown, unproven.Status);
            Assert.Empty(unproven.Conflicts);
        }
        var planned = Request(state, new(Skills: [new(ids[0], Maximum: 1)])) with
        { SeedOverrides = [Skills(new GenerationQuickSkillPin(ids[0], 2))], InitialAvatars = [new(new(0, "Momento", "Fonte"))] };
        Assert.Equal(GenerationQuickOddsStatus.Unknown, Assert.Single(GenerationQuickLimitCheck.Build(state, Master, planned).Value!.Pinned!).Status);

        // Só candidato com valor fixado aparece, na ordem, e sem valor fixado a resposta é a mesma de antes.
        var limited = new GenerationQuickLimits(Skills: [new(ids[0], Maximum: 1)]);
        Assert.Equal([0, 2], Pinned(state, limited, new(2, "9", SkillPins: [new(ids[0], 1)]), new(1, "9"), Skills(new GenerationQuickSkillPin(ids[0], 2))).Value!.Pinned!.Select(item => item.Slot));
        Assert.DoesNotContain("Pinned", JsonSerializer.Serialize(Pinned(state, limited, new GenerationQuickStageSeed(1, "9")).Value));
        Assert.Equal("invalid_generation_stage_seed", Pinned(state, limited, new(0, "9"), new(0, "8")).Error);
        Assert.Equal("invalid_generation_stage_seed", Pinned(state, limited, new GenerationQuickStageSeed(3, "9", SkillPins: [new(ids[0], 1)])).Error);
        Assert.Equal("invalid_generation_stage_seed", Pinned(state, limited, new GenerationQuickStageSeed(0, "9", SkillPins: [new("inventada", 1)])).Error);
    }

    [Fact]
    public void OnlyTheMasterAsksAndNothingIsBlamedWhenItCannotBeKnown()
    {
        var state = State();
        var impossible = new GenerationQuickLimits([new(AttributeKind.Strength, int.MaxValue)]);
        var request = Request(state, impossible);
        Assert.Equal("not_found", GenerationQuickLimitCheck.Build(state, Player, request).Error);
        Assert.Equal("not_found", GenerationQuickLimitCheck.Build(state, Guid.NewGuid(), request with { Limits = null }).Error);
        Assert.Equal("stale_revision", GenerationQuickLimitCheck.Build(state, Master, request with { ExpectedRevision = state.Revision + 1 }).Error);
        Assert.Equal("generation_quick_limits_nothing_set", GenerationQuickLimitCheck.Build(state, Master, request with { Limits = null }).Error);
        Assert.Equal("generation_quick_limits_nothing_set", GenerationQuickLimitCheck.Build(state, Master, request with { Limits = new([], []) }).Error);
        Assert.Equal("invalid_generation_quick_limits", GenerationQuickLimitCheck.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength)]) }).Error);
        Assert.Equal("invalid_generation_quick_genetics", GenerationQuickLimitCheck.Build(state, Master, request with { Genetics = new([new(1, 1), new(1, 2)]) }).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickLimitCheck.Build(state, Master, request with { Quantity = 21 }).Error);

        var planned = request with { Quantity = 2, InitialAvatars = [new(new(0, "Momento", "Fonte")), new(new(1, "Momento", "Fonte"))] };
        var unknown = Assert.Single(GenerationQuickLimitCheck.Build(state, Master, planned).Value!.Potentials);
        Assert.Equal(GenerationQuickOddsStatus.Unknown, unknown.Status);
        Assert.Empty(unknown.Conflicts);
    }
}
