using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class GenerationQuickPreviewTests
{
    private static readonly Guid Master = Guid.Parse("fa0c06c1-9e7d-444a-a70b-467ec98af039");
    private static readonly Guid Player = Guid.Parse("fa0c06c1-9e7d-444a-a70b-467ec98af040");
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state) => new(state.Revision, "18446744073709551615", 3, 4, 1, 10000, 0.25m);

    private static AssetState RelicAssets() => new(Souls: [new("soul-a", "Alma A"), new("soul-b", "Alma B")],
        Techniques: [new("tech-a", "Técnica A", "Fixture", "", ""), new("tech-b", "Técnica B", "Fixture", "", "")],
        Ownership: [new("tech-a", "soul-a"), new("tech-b", "soul-b")],
        Relics: [new("relic-a", "Relíquia A", "soul-a", "", "", "", "Original", 20, 100),
            new("relic-b", "Relíquia B", "soul-b", "", "", "", "Original", 20, 100)]);

    private static GenerationQuickRequest HighRelicRequest(CampaignState state) => Request(state) with
    {
        Quantity = 2,
        Level = 6,
        InitialRelics = [new(0, "relic-a", "Forma A", true, "Consentimento QA"), new(1, "relic-b", "Forma B", true, "Consentimento QA")]
    };

    private static GenerationQuickRequest ImmortalRequest(CampaignState state, int level, string? origin = null) => Request(state) with
    {
        Quantity = 2,
        Level = level,
        OriginPreset = origin,
        InitialImmortals = [new(0, "Aquisição A", "Fonte A", 5, true), new(1, "Aquisição B", "Fonte B", 20, true)]
    };

    [Theory]
    [InlineData(1, null)]
    [InlineData(6, null)]
    [InlineData(6, "hybrid-divine-unawareness")]
    [InlineData(6, "hybrid-demonic-assimilation-empty")]
    public void AuthoredImmortalPreviewReplaysWithoutAssetWrites(int level, string? origin)
    {
        var state = State() with { Assets = RelicAssets() };
        var before = JsonSerializer.Serialize(state);
        var request = ImmortalRequest(state, level, origin);
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(SheetRules.MasteryBudgetVersion, preview.MasteryBudgetVersion);
        Assert.Equal(request.Level + 1, preview.Budget.Masteries);
        Assert.Equal(request.InitialImmortals!, preview.ImmortalPlans!.Select(plan => plan.Choice).ToArray());
        Assert.All(preview.ImmortalPlans!, plan => Assert.True(InitialImmortalRules.ValidPlan(plan)));
        Assert.Null(preview.RelicPlans);
        Assert.Null(preview.ProfanePlans);
        Assert.Null(preview.AvatarPlans);
        Assert.Null(preview.FirstEchoPlans);
        Assert.Null(preview.RelicFailures);
        Assert.Contains("immortal_materialization", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
            Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
            Assert.Equal(.5m, row.ProvisionalResources.Control);
        });
        var replay = GenerationQuickPreview.Build(state, Master, request with { InitialImmortals = request.InitialImmortals!.Reverse().ToArray() });
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
    }

    [Fact]
    public void AuthoredImmortalPreviewRejectsMixedInvalidAndUnboundedPlans()
    {
        var state = State();
        var request = ImmortalRequest(state, 6);
        var choices = request.InitialImmortals!;
        foreach (var invalid in new[]
        {
            request with { InitialImmortals = [] }, request with { InitialImmortals = [choices[0]] },
            request with { InitialImmortals = [choices[0], choices[1] with { Slot = 0 }] },
            request with { InitialImmortals = [choices[0], choices[1] with { MemoriesSacrificed = false }] },
            request with { InitialImmortals = [choices[0], choices[1] with { AgeAtAcquisition = -1 }] },
            request with { OriginPreset = "pure-goddess" }, request with { OriginPreset = "profane-authored" },
            request with { InitialRelics = [] }, request with { InitialProfanes = [] },
            request with { InitialAvatars = [] }, request with { InitialFirstEchoes = [] }
        })
            Assert.Equal("generation_immortal_invalid_plan", GenerationQuickPreview.Build(state, Master, invalid).Error);
        foreach (var level in new[] { 0, 7, 8, 9, 10, 11 })
            Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { Level = level }).Error);
    }

    private static GenerationQuickRequest FirstEchoRequest(CampaignState state, int level, bool relic, string? origin = null) => Request(state) with
    {
        Quantity = 2,
        Level = level,
        OriginPreset = origin,
        InitialFirstEchoes = [new(new(0, "Eco histórico A", "Fonte A"), relic ? new(0, "relic-a", "Forma A", true, "Consentimento A") : null),
            new(new(1, "Eco histórico B", "Fonte B"), relic ? new(1, "relic-b", "Forma B", true, "Consentimento B") : null)]
    };

    [Theory]
    [InlineData(1, false, null)]
    [InlineData(6, false, null)]
    [InlineData(6, false, "hybrid-demonic-assimilation-empty")]
    [InlineData(1, true, null)]
    [InlineData(6, true, "hybrid-divine-unawareness")]
    [InlineData(6, true, "hybrid-divine-acceptance-empty")]
    [InlineData(1, false, "pure-demon")]
    [InlineData(6, false, "pure-goddess")]
    public void AuthoredFirstEchoPreviewReplaysHistoricalControlWithoutAssetWrites(int level, bool relic, string? origin)
    {
        var state = State() with { Assets = RelicAssets() };
        var before = JsonSerializer.Serialize(state);
        var request = FirstEchoRequest(state, level, relic, origin);
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(request.InitialFirstEchoes!, preview.FirstEchoPlans!.Select(plan => plan.Choice).ToArray());
        Assert.All(preview.FirstEchoPlans!, plan => Assert.Equal(relic, plan.RelicPlan is not null));
        Assert.Null(preview.RelicPlans);
        Assert.Null(preview.ProfanePlans);
        Assert.Null(preview.AvatarPlans);
        Assert.Null(preview.RelicFailures);
        Assert.Contains("first_echo_materialization", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
            Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
            Assert.Equal(.8m, row.ProvisionalResources.Control);
        });
        var replay = GenerationQuickPreview.Build(state, Master, request with { InitialFirstEchoes = request.InitialFirstEchoes!.Reverse().ToArray() });
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
    }

    [Fact]
    public void AuthoredFirstEchoPreviewRejectsMixedAndInvalidPlans()
    {
        var state = State() with { Assets = RelicAssets() };
        var request = FirstEchoRequest(state, 6, true);
        var choices = request.InitialFirstEchoes!;
        foreach (var invalid in new[]
        {
            request with { InitialFirstEchoes = [] }, request with { InitialFirstEchoes = [choices[0]] },
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Relic = null }] },
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Acquisition = choices[1].Acquisition with { Source = "" } }] },
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Acquisition = choices[1].Acquisition with { Moment = "" } }] },
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Relic = choices[1].Relic! with { Slot = 0 } }] },
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Relic = choices[1].Relic! with { RelicId = "relic-a" } }] },
            request with { OriginPreset = "pure-goddess" }, request with { OriginPreset = "profane-authored" },
            request with { InitialRelics = [choices[0].Relic!, choices[1].Relic!] },
            request with { InitialAvatars = [new(new(0, "Momento", "Fonte"))] },
            request with { InitialProfanes = [] }
        })
            Assert.Equal("generation_first_echo_invalid_plan", GenerationQuickPreview.Build(state, Master, invalid).Error);
        // Com Relíquia, a origem histórica já é Sobrenatural, e o teto natural dela é 10.
        foreach (var level in new[] { 0, 11 })
            Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { Level = level }).Error);
        foreach (var level in new[] { 7, 8, 9, 10 })
            Assert.True(GenerationQuickPreview.Build(state, Master, request with { Level = level }).IsSuccess);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, Master,
            request with { InitialFirstEchoes = [choices[0], choices[1] with { Relic = choices[1].Relic! with { RelicId = "missing" } }] }).Error);
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    private static GenerationQuickRequest AvatarRequest(CampaignState state, int level, bool supernatural, string? origin = null) => Request(state) with
    {
        Quantity = 2,
        Level = level,
        OriginPreset = origin,
        InitialAvatars = [new(new(0, "Nascimento A", "Fonte A"), supernatural ? new(0, "relic-a", "Forma A", true, "Consentimento A") : null),
            new(new(1, "Nascimento B", "Fonte B"), supernatural ? new(1, "relic-b", "Forma B", true, "Consentimento B") : null)]
    };

    [Theory]
    [InlineData(1, false, null)]
    [InlineData(6, false, null)]
    [InlineData(6, false, "hybrid-demonic-assimilation-empty")]
    [InlineData(1, true, null)]
    [InlineData(7, true, "hybrid-divine-unawareness")]
    [InlineData(10, true, "hybrid-divine-acceptance-empty")]
    public void AuthoredAvatarPreviewReplaysThreeBudgetsWithoutAssetWrites(int level, bool supernatural, string? origin)
    {
        var state = State() with { Assets = RelicAssets() };
        var before = JsonSerializer.Serialize(state);
        var request = AvatarRequest(state, level, supernatural, origin);
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(request.InitialAvatars!, preview.AvatarPlans!.Select(plan => plan.Choice).ToArray());
        Assert.All(preview.AvatarPlans!, plan => Assert.Equal(supernatural, plan.RelicPlan is not null));
        Assert.Null(preview.RelicPlans);
        Assert.Null(preview.ProfanePlans);
        Assert.Contains("avatar_materialization", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
            Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
        });
        var replay = GenerationQuickPreview.Build(state, Master, request with { InitialAvatars = request.InitialAvatars!.Reverse().ToArray() });
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
    }

    [Fact]
    public void AuthoredAvatarPreviewRejectsMixedClassAndInvalidAcquisitionPlans()
    {
        var state = State() with { Assets = RelicAssets() };
        var request = AvatarRequest(state, 10, true);
        var choices = request.InitialAvatars!;
        foreach (var invalid in new[]
        {
            request with { InitialAvatars = [] }, request with { InitialAvatars = [choices[0]] },
            request with { InitialAvatars = [choices[0], choices[1] with { Relic = null }] },
            request with { InitialAvatars = [choices[0], choices[1] with { Acquisition = choices[1].Acquisition with { Source = "" } }] },
            request with { InitialAvatars = [choices[0], choices[1] with { Relic = choices[1].Relic! with { Slot = 0 } }] },
            request with { InitialAvatars = [choices[0], choices[1] with { Relic = choices[1].Relic! with { RelicId = "relic-a" } }] },
            request with { OriginPreset = "pure-goddess" }, request with { OriginPreset = "profane-authored" },
            request with { InitialRelics = [choices[0].Relic!, choices[1].Relic!] }
        })
            Assert.Equal("generation_avatar_invalid_plan", GenerationQuickPreview.Build(state, Master, invalid).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, AvatarRequest(state, 7, false)).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { Level = 11 }).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { InitialAvatars = null }).Error);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, Master,
            request with { InitialAvatars = [choices[0], choices[1] with { Relic = choices[1].Relic! with { RelicId = "missing" } }] }).Error);
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    private static GenerationQuickRequest ProfaneRequest(CampaignState state, int level) => Request(state) with
    {
        Quantity = 2,
        Level = level,
        OriginPreset = "profane-authored",
        InitialProfanes = [new(0, "Transformação A", new(0, "Inata A", "Conceito A"), new(0, "relic-a", "Forma A", true, "Consentimento A")),
            new(1, "Transformação B", new(1, "Inata B", "Conceito B"), new(1, "relic-b", "Forma B", true, "Consentimento B"))]
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void AuthoredProfanePreviewReplaysThreeBudgetsWithoutAssetWrites(int level)
    {
        var state = State() with { Assets = RelicAssets() };
        var before = JsonSerializer.Serialize(state);
        var request = ProfaneRequest(state, level);
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(request.InitialProfanes!, preview.ProfanePlans!.Select(plan => plan.Choice).ToArray());
        Assert.Null(preview.RelicPlans);
        Assert.Contains("profane_materialization", preview.Pending);
        Assert.Contains("racial_materialization", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
            Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
        });
        var replay = GenerationQuickPreview.Build(state, Master, request with { InitialProfanes = request.InitialProfanes!.Reverse().ToArray() });
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
    }

    [Fact]
    public void AuthoredProfanePreviewRequiresExplicitDistinctValidPlans()
    {
        var state = State() with { Assets = RelicAssets() };
        var request = ProfaneRequest(state, 6);
        var choices = request.InitialProfanes!;
        foreach (var invalid in new[]
        {
            request with { InitialProfanes = null }, request with { OriginPreset = null },
            request with { InitialProfanes = [] }, request with { InitialProfanes = [choices[0]] },
            request with { InitialProfanes = [choices[0], choices[1] with { TransformationSource = "" }] },
            request with { InitialProfanes = [choices[0], choices[1] with { Innate = choices[1].Innate with { Slot = 0 } }] },
            request with { InitialProfanes = [choices[0], choices[1] with { Relic = choices[1].Relic with { RelicId = "relic-a" } }] },
            request with { InitialRelics = [choices[0].Relic, choices[1].Relic] }
        })
            Assert.Equal("generation_profane_invalid_plan", GenerationQuickPreview.Build(state, Master, invalid).Error);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, Master,
            request with { InitialProfanes = [choices[0], choices[1] with { Relic = choices[1].Relic with { RelicId = "missing" } }] }).Error);
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [Theory]
    [InlineData(5, null)]
    [InlineData(6, "hybrid-demonic-unawareness")]
    [InlineData(6, "hybrid-divine-acceptance-empty")]
    [InlineData(5, "hybrid-demonic-assimilation-empty")]
    public void HighRelicQuickPreviewUsesAllThreeBudgetsWithoutReserving(int level, string? origin)
    {
        var state = State() with { Assets = RelicAssets() };
        var before = JsonSerializer.Serialize(state);
        var request = HighRelicRequest(state) with
        {
            Level = level,
            OriginPreset = origin,
            Genetics = new([new(.5m, 1), new(2, 1)], new(500, 1500))
        };
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(request.InitialRelics!, preview.RelicPlans!.Select(plan => plan.Choice).ToArray());
        Assert.All(preview.RelicPlans!, plan =>
        {
            Assert.Equal(CharacterClass.Supernatural, plan.Class);
            Assert.Equal(6, plan.Cap);
        });
        Assert.Contains("relic_materialization", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(row.Genetics!.AttributeBudget, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
            Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
        });
        var replay = GenerationQuickPreview.Build(state, Master, request with { InitialRelics = request.InitialRelics!.Reverse().ToArray() });
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(replay.Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
    }

    [Fact]
    public void HighRelicQuickPreviewRequiresUniqueValidPlansForEverySlot()
    {
        var state = State() with { Assets = RelicAssets() };
        var request = HighRelicRequest(state);
        var choices = request.InitialRelics!;
        Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { InitialRelics = null }).Error);
        foreach (var invalid in new[]
        {
            request with { Level = 4 }, request with { Level = 7 }, request with { OriginPreset = "pure-demon" },
            request with { InitialRelics = [] }, request with { InitialRelics = [choices[0]] },
            request with { InitialRelics = [choices[0], choices[0] with { Slot = 1 }] },
            request with { InitialRelics = [choices[0], choices[1] with { Slot = 0 }] },
            request with { InitialRelics = [choices[0], choices[1] with { Slot = 2 }] },
            request with { InitialRelics = [choices[0], choices[1] with { Consent = false }] }
        })
            Assert.Equal("generation_relic_invalid_plan", GenerationQuickPreview.Build(state, Master, invalid).Error);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, Master,
            request with { InitialRelics = [choices[0], choices[1] with { RelicId = "missing" }] }).Error);
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [Fact]
    public void HighRelicQuickPreviewTracksAssetFingerprintAndSelectiveReplay()
    {
        var state = State() with { Assets = RelicAssets() };
        var request = HighRelicRequest(state);
        var first = GenerationQuickPreview.Build(state, Master, request).Value!;
        var changed = state with
        {
            Assets = state.Assets! with
            {
                Relics = state.Assets!.Relics!.Select(relic => relic.Id == "relic-b" ? relic with { Integrity = 19 } : relic).ToArray()
            }
        };
        var replay = GenerationQuickPreview.Build(changed, Master, request).Value!;
        Assert.Equal(first.RelicPlans![0], replay.RelicPlans![0]);
        Assert.NotEqual(first.RelicPlans![1].Fingerprint, replay.RelicPlans![1].Fingerprint);
        Assert.Equal(JsonSerializer.Serialize(first.Candidates), JsonSerializer.Serialize(replay.Candidates));
        var reroll = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, SkillsSeed: "42")] });
        Assert.True(reroll.IsSuccess, reroll.Error);
        Assert.Equal(first.RelicPlans!, reroll.Value!.RelicPlans!);
        Assert.Equal(JsonSerializer.Serialize(first.Candidates[1]), JsonSerializer.Serialize(reroll.Value!.Candidates[1]));
        var occupied = InitialCandidateRelicRules.Register(state.Assets!, Guid.NewGuid(), first.RelicPlans![1], Guid.NewGuid(), 0);
        Assert.True(occupied.IsSuccess, occupied.Error);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state with { Assets = occupied.Value! }, Master, request).Error);
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [Fact]
    public void RacialPresetsReplayAndRespectConventionalCaps()
    {
        var state = State();
        foreach (var preset in new[] { "hybrid-demonic-unawareness", "hybrid-divine-unawareness", "hybrid-demonic-conflict",
            "hybrid-divine-conflict", "hybrid-demonic-coexistence", "hybrid-divine-coexistence", "pure-demon", "pure-goddess",
            "hybrid-demonic-acceptance-empty", "hybrid-divine-acceptance-empty", "hybrid-demonic-assimilation-empty", "hybrid-divine-assimilation-empty" })
        {
            var cap = preset.StartsWith("pure-", StringComparison.Ordinal) ? 6 : 4;
            var request = Request(state) with { Level = cap, OriginPreset = preset };
            var result = GenerationQuickPreview.Build(state, Master, request);
            Assert.True(result.IsSuccess, result.Error);
            var preview = result.Value!;
            Assert.Equal(preset, preview.OriginPreset);
            Assert.Equal(SheetRules.Budget(cap), preview.Budget);
            Assert.All(preview.Candidates, row => Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested)));
            Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, request).Value));
            Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, request with { Level = cap + 1 }).Error);
            Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
        }
        Assert.Equal("invalid_generation_origin_preset", GenerationQuickPreview.Build(state, Master, Request(state) with { OriginPreset = "avatar" }).Error);
        Assert.Null(GenerationQuickPreview.Build(state, Master, Request(state)).Value!.OriginPreset);
    }

    [Fact]
    public void RacialOriginAndGeneticsSurviveSelectiveRegeneration()
    {
        var state = State();
        var request = Request(state) with { OriginPreset = "hybrid-divine-coexistence", Genetics = new([new(1, 1), new(2, 1)], new(500, 1500)) };
        var first = GenerationQuickPreview.Build(state, Master, request).Value!;
        var changed = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, SkillsSeed: "42", MasteriesSeed: "43")] });
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.Equal(first.OriginPreset, changed.Value!.OriginPreset);
        Assert.Equal(first.Candidates[0].Genetics, changed.Value!.Candidates[0].Genetics);
        Assert.Equal(JsonSerializer.Serialize(first.Candidates.Skip(1)), JsonSerializer.Serialize(changed.Value!.Candidates.Skip(1)));
    }

    [Fact]
    public void GeneticChoicesAndIntegerStockUseIndividualBudgetsAndReplay()
    {
        var state = State();
        var request = Request(state) with
        {
            Quantity = 20,
            Genetics = new([new(2, 1), new(.5m, 1)], new(500, 1500))
        };
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        var preview = built.Value!;
        Assert.Equal(new[] { .5m, 2m }, preview.Genetics!.PotentialChoices!.Select(c => c.Potential));
        Assert.Equal(2, preview.Candidates.Select(c => c.Genetics!.Potential).Distinct().Count());
        Assert.True(preview.Candidates.Select(c => c.Genetics!.EnergyStock).Distinct().Count() > 1);
        Assert.All(preview.Candidates, row =>
        {
            var traits = row.Genetics!;
            Assert.InRange(traits.EnergyStock, 500m, 1500m);
            Assert.Equal(decimal.Truncate(traits.EnergyStock), traits.EnergyStock);
            Assert.Equal(SheetRules.Budget(request.Level, traits.Potential).Attributes, traits.AttributeBudget);
            Assert.Equal(traits.AttributeBudget, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(c => c.Points));
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(c => c.PurchasedPoints));
        });
        var again = GenerationQuickPreview.Build(state, Master, request with
        {
            Genetics = request.Genetics! with { PotentialChoices = request.Genetics!.PotentialChoices!.Reverse().ToArray() }
        });
        Assert.True(again.IsSuccess, again.Error);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(again.Value));
        var shortBatch = GenerationQuickPreview.Build(state, Master, request with { Quantity = 2 });
        Assert.True(shortBatch.IsSuccess, shortBatch.Error);
        Assert.Equal(JsonSerializer.Serialize(preview.Candidates.Take(2)), JsonSerializer.Serialize(shortBatch.Value!.Candidates));
    }

    [Fact]
    public void GeneticsAreIndependentOfStageSeedsAndEachOther()
    {
        var state = State();
        var request = Request(state) with { Genetics = new([new(.5m, 1), new(2, 1)], new(2000, 4000)) };
        var first = GenerationQuickPreview.Build(state, Master, request).Value!;
        var reroll = GenerationQuickPreview.Build(state, Master, request with
        {
            SeedOverrides = [new(0, SkillsSeed: "33", MasteriesSeed: "44", AttributesSeed: "55")]
        });
        Assert.True(reroll.IsSuccess, reroll.Error);
        Assert.Equal(first.Candidates[0].Genetics, reroll.Value!.Candidates[0].Genetics);
        Assert.Equal(JsonSerializer.Serialize(first.Candidates.Skip(1)), JsonSerializer.Serialize(reroll.Value!.Candidates.Skip(1)));
        var potentialOnly = GenerationQuickPreview.Build(state, Master, request with { Genetics = request.Genetics! with { StockRange = null } }).Value!;
        var stockOnly = GenerationQuickPreview.Build(state, Master, request with { Genetics = request.Genetics! with { PotentialChoices = null } }).Value!;
        Assert.Equal(first.Candidates.Select(c => c.Genetics!.Potential), potentialOnly.Candidates.Select(c => c.Genetics!.Potential));
        Assert.Equal(first.Candidates.Select(c => c.Genetics!.EnergyStock), stockOnly.Candidates.Select(c => c.Genetics!.EnergyStock));
        Assert.All(potentialOnly.Candidates, c => Assert.Equal(request.EnergyStock, c.Genetics!.EnergyStock));
        Assert.All(stockOnly.Candidates, c => Assert.Equal(request.Potential, c.Genetics!.Potential));
    }

    [Fact]
    public void DegenerateDistributionAndLegacyFixedRecipeHaveSameMechanics()
    {
        var state = State();
        var request = Request(state);
        var legacy = GenerationQuickPreview.Build(state, Master, request).Value!;
        var fixedDistribution = GenerationQuickPreview.Build(state, Master, request with
        {
            Genetics = new([new(request.Potential, 1)], new(10000, 10000))
        }).Value!;
        Assert.Null(legacy.Genetics);
        Assert.All(legacy.Candidates, row => Assert.Null(row.Genetics));
        Assert.Equal(JsonSerializer.Serialize(legacy.Candidates), JsonSerializer.Serialize(fixedDistribution.Candidates.Select(c => c with { Genetics = null })));
    }

    [Fact]
    public void InvalidGeneticInputsFailClosedAndDoNotLeakToPlayers()
    {
        var state = State();
        GenerationQuickGenetics[] invalid = [new(), new([]), new([new(1, 0)]), new([new(0, 1)]),
            new([new(1, 1), new(1, 2)]), new(StockRange: new(-1, 1)), new(StockRange: new(5, 4)), new(StockRange: new(0, 1000000001))];
        foreach (var value in invalid)
        {
            var request = Request(state) with { Genetics = value };
            Assert.Equal("invalid_generation_quick_genetics", GenerationQuickPreview.Build(state, Master, request).Error);
            Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
        }
    }

    [Fact]
    public void QuickPreviewSpendsThreeBudgetsAndDoesNotMutateCampaign()
    {
        var state = State();
        var before = JsonSerializer.Serialize(state);
        var request = Request(state);
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        Assert.Equal(request.Seed, preview.Seed);
        Assert.Equal(SheetRules.Budget(4), preview.Budget);
        Assert.Equal(3, preview.Candidates.Length);
        Assert.All(preview.Candidates, row =>
        {
            Assert.Equal(preview.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(preview.Budget.Skills, row.Skills.Sum(s => s.Points));
            Assert.Equal(6, row.Attributes.Length);
            Assert.Equal(preview.Budget.Masteries, row.Masteries!.Sum(m => m.PurchasedPoints));
            Assert.All(row.Masteries!, m => Assert.Equal(0L, m.Experience));
        });
        Assert.Contains("talents", preview.Pending);
        Assert.Contains("confirmation", preview.Pending);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void SameSeedAndRecipeReproduceExistingSlotsWhenQuantityChanges()
    {
        var state = State();
        var request = Request(state);
        var first = GenerationQuickPreview.Build(state, Master, request).Value!;
        var second = GenerationQuickPreview.Build(state, Master, request with { Quantity = 5 }).Value!;
        Assert.Equal(JsonSerializer.Serialize(first.Candidates), JsonSerializer.Serialize(second.Candidates.Take(3)));
    }

    [Fact]
    public void AuthorizationPrecedesRevisionAndRecipeDiagnostics()
    {
        var state = State();
        var request = Request(state) with { ExpectedRevision = -1, Seed = "bad" };
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request).Error);
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Guid.NewGuid(), request).Error);
        Assert.Equal("stale_revision", GenerationQuickPreview.Build(state, Master, request).Error);
    }

    [Fact]
    public void SpecializationUsesExplicitDisjointPairsAndPreservesBudgets()
    {
        var state = State();
        var request = Request(state) with
        {
            Variability = 0,
            Specialization = 75,
            Primary = [AttributeKind.Strength, AttributeKind.Speed],
            Secondary = [AttributeKind.Constitution, AttributeKind.Precision]
        };
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(75, result.Value!.Specialization);
        Assert.All(result.Value!.Candidates, row =>
        {
            var primary = row.Attributes.Where(a => request.Primary!.Contains(a.Kind)).Sum(a => a.Invested);
            var secondary = row.Attributes.Where(a => request.Secondary!.Contains(a.Kind)).Sum(a => a.Invested);
            Assert.True(primary > secondary);
            Assert.Equal(result.Value!.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested));
        });
        Assert.Equal("invalid_generation_specialization", GenerationQuickPreview.Build(state, Master,
            request with { Secondary = [AttributeKind.Strength, AttributeKind.Precision] }).Error);
        Assert.Equal("invalid_generation_specialization", GenerationQuickPreview.Build(state, Master,
            request with { Specialization = 77 }).Error);
        Assert.Equal("invalid_generation_specialization", GenerationQuickPreview.Build(state, Master,
            request with { Primary = [(AttributeKind)99, AttributeKind.Speed] }).Error);
    }

    [Fact]
    public void ConflictingCampaignMasteryPolicyDoesNotInventPurchases()
    {
        var state = State() with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] };
        var result = GenerationQuickPreview.Build(state, Master, Request(state));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("policy_conflict", result.Value!.MasteryStatus);
        Assert.Contains("masteries", result.Value!.Pending);
        Assert.All(result.Value!.Candidates, row => Assert.Null(row.Masteries));
    }

    [Fact]
    public void ConventionalMasteriesExcludeVoxAndCustomFamilies()
    {
        var state = State() with
        {
            MasteryRankCosts = [0, 1, 1, 1, 1, 1],
            MasteryCatalog = [new("custom", "Custom", true)]
        };
        var result = GenerationQuickPreview.Build(state, Master, Request(state));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("conventional_only", result.Value!.MasteryStatus);
        Assert.DoesNotContain("masteries", result.Value!.Pending);
        Assert.All(result.Value!.Candidates, row => Assert.All(row.Masteries!, m =>
        {
            Assert.Contains(SheetCatalog.Masteries, definition => definition.Conventional && definition.Id == m.Id);
            Assert.InRange(m.Rank, 1, 5);
            Assert.Equal(m.Rank, m.PurchasedPoints);
        }));
    }

    [Fact]
    public void ResourcesUseEngineAndRemainExplicitlyProvisional()
    {
        var state = State();
        var result = GenerationQuickPreview.Build(state, Master, Request(state));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Contains("final_resources", result.Value!.Pending);
        Assert.All(result.Value!.Candidates, row =>
        {
            var hp = row.ProvisionalResources;
            Assert.True(hp.HpMaximum > 0);
            Assert.Equal(hp.HpMaximum, hp.CurrentHp);
            Assert.Equal(hp.Reserve, hp.CurrentEnergy);
            Assert.Equal(500m, hp.Protected);
            Assert.Equal(0.5m, hp.Control);
            Assert.InRange(hp.Limit, 0m, hp.Reserve);
            Assert.InRange(hp.PassivePool, 0m, hp.Protected);
        });
        var zero = GenerationQuickPreview.Build(state, Master, Request(state) with { EnergyStock = 0 });
        Assert.True(zero.IsSuccess, zero.Error);
        Assert.All(zero.Value!.Candidates, row => Assert.Equal(0m, row.ProvisionalResources.CurrentEnergy));
    }

    [Fact]
    public void ScreenBoundsAndUnsignedSeedAreValidated()
    {
        var state = State();
        var request = Request(state);
        foreach (var invalid in new[]
        {
            request with { Quantity = 21 },
            request with { Level = 5 },
            request with { Potential = 0 },
            request with { EnergyStock = -1 },
            request with { Variability = 2 },
            request with { Seed = "18446744073709551616" },
            request with { Seed = "-1" }
        })
            Assert.Equal("invalid_generation_quick_request", GenerationQuickPreview.Build(state, Master, invalid).Error);
    }

    [Fact]
    public void StageSeedsPreserveOtherSlotsAndLockedAttributesAndReplay()
    {
        var state = State();
        var request = Request(state);
        var original = GenerationQuickPreview.Build(state, Master, request).Value!;
        var changed = request with { SeedOverrides = [new(1, MasteriesSeed: "0002")] };
        var result = GenerationQuickPreview.Build(state, Master, changed);
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        Assert.Equal("2", Assert.Single(preview.SeedOverrides!).MasteriesSeed);
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[0]), JsonSerializer.Serialize(preview.Candidates[0]));
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[2]), JsonSerializer.Serialize(preview.Candidates[2]));
        Assert.Equal(original.Candidates[1].Attributes, preview.Candidates[1].Attributes);
        Assert.Equal(original.Candidates[1].Skills, preview.Candidates[1].Skills);
        Assert.Equal(original.Candidates[1].ProvisionalResources, preview.Candidates[1].ProvisionalResources);
        Assert.Equal(preview.Budget.Masteries, preview.Candidates[1].Masteries!.Sum(m => m.PurchasedPoints));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, changed).Value));
        var both = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(1, "2", "3")] });
        Assert.True(both.IsSuccess, both.Error);
        Assert.Equal(original.Candidates[1].Attributes, both.Value!.Candidates[1].Attributes);
        Assert.Equal(preview.Budget.Skills, both.Value!.Candidates[1].Skills.Sum(skill => skill.Points));
        Assert.Equal(preview.Budget.Masteries, both.Value!.Candidates[1].Masteries!.Sum(m => m.PurchasedPoints));
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[0]), JsonSerializer.Serialize(both.Value!.Candidates[0]));
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[2]), JsonSerializer.Serialize(both.Value!.Candidates[2]));
        // At least one alternate stream must produce a distinct result in this nontrivial fixture.
        Assert.Contains(Enumerable.Range(1, 8), seed =>
            JsonSerializer.Serialize(original.Candidates[1].Masteries) != JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master,
                request with { SeedOverrides = [new(1, MasteriesSeed: seed.ToString(System.Globalization.CultureInfo.InvariantCulture))] }).Value!.Candidates[1].Masteries));
    }

    [Fact]
    public void InvalidStageSeedsFailBeforeGenerationAndLegacyShapeIsPreserved()
    {
        var state = State();
        var request = Request(state);
        foreach (var seeds in new GenerationQuickStageSeed[][]
        {
            [new(-1, "2")], [new(3, "2")], [new(0)], [new(0, "-1")],
            [new(0, MasteriesSeed: "18446744073709551616")], [new(0, "2"), new(0, "3")], [null!]
        })
            Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = seeds }).Error);
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, request with { SeedOverrides = [new(0)] }).Error);
        var conflict = state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] };
        Assert.Equal("generation_stage_masteries_unavailable", GenerationQuickPreview.Build(conflict, Master,
            request with { SeedOverrides = [new(0, MasteriesSeed: "2")] }).Error);
        var legacy = GenerationQuickPreview.Build(state, Master, request).Value!;
        Assert.DoesNotContain("SeedOverrides", JsonSerializer.Serialize(legacy));
        Assert.Equal(JsonSerializer.Serialize(legacy), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [] }).Value));
    }

    [Fact]
    public void AttributeStageSeedChangesOnlySelectedInvestmentsAndReplays()
    {
        var state = State();
        var request = Request(state);
        var original = GenerationQuickPreview.Build(state, Master, request).Value!;
        var changed = request with { SeedOverrides = [new(1, AttributesSeed: "00027")] };
        var result = GenerationQuickPreview.Build(state, Master, changed);
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        Assert.Equal("27", Assert.Single(preview.SeedOverrides!).AttributesSeed);
        Assert.Equal(original.Potential, preview.Potential);
        Assert.Equal(original.EnergyStock, preview.EnergyStock);
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[0]), JsonSerializer.Serialize(preview.Candidates[0]));
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[2]), JsonSerializer.Serialize(preview.Candidates[2]));
        Assert.Equal(original.Candidates[1].Skills, preview.Candidates[1].Skills);
        Assert.Equal(original.Candidates[1].Masteries, preview.Candidates[1].Masteries);
        Assert.Equal(original.Candidates[1].Attributes.Select(a => (a.Kind, a.Natural, a.Cost)),
            preview.Candidates[1].Attributes.Select(a => (a.Kind, a.Natural, a.Cost)));
        Assert.Equal(preview.Budget.Attributes, preview.Candidates[1].Attributes.Sum(a => a.Cost + a.Invested));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, changed).Value));
        Assert.Contains(Enumerable.Range(1, 8), value =>
            !original.Candidates[1].Attributes.SequenceEqual(GenerationQuickPreview.Build(state, Master, request with
            {
                SeedOverrides = [new(1, AttributesSeed: value.ToString(System.Globalization.CultureInfo.InvariantCulture))]
            }).Value!.Candidates[1].Attributes));
    }

    [Fact]
    public void AttributeStageSeedRejectsInvalidInputAndPreservesLegacyShape()
    {
        var state = State();
        var request = Request(state);
        Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [new(0, AttributesSeed: "-1")] }).Error);
        Assert.Equal("generation_stage_attributes_no_variability", GenerationQuickPreview.Build(state, Master,
            request with { Variability = 0, SeedOverrides = [new(0, AttributesSeed: "2")] }).Error);
        var legacy = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, MasteriesSeed: "2")] }).Value!;
        Assert.DoesNotContain("AttributesSeed", JsonSerializer.Serialize(legacy));
    }
    [Fact]
    public void AttributePinsPreserveInvestmentsGeneticsAndExactBudgetAcrossReplay()
    {
        var state = State();
        foreach (var potential in new[] { 0.1m, 1m })
        {
            var request = Request(state) with { Level = 1, Potential = potential };
            var original = GenerationQuickPreview.Build(state, Master, request).Value!;
            var row = original.Candidates[1];
            var pins = row.Attributes.Take(2).Reverse().Select(a => new GenerationQuickAttributePin(a.Kind, a.Invested)).ToArray();
            var changed = request with { SeedOverrides = [new(1, AttributesSeed: "27", AttributePins: pins)] };
            var result = GenerationQuickPreview.Build(state, Master, changed);
            Assert.True(result.IsSuccess, result.Error);
            var preview = result.Value!;
            var actual = preview.Candidates[1];
            Assert.Equal(pins.OrderBy(p => p.Kind), Assert.Single(preview.SeedOverrides!).AttributePins!);
            foreach (var pin in pins)
                Assert.Equal(row.Attributes.Single(a => a.Kind == pin.Kind), actual.Attributes.Single(a => a.Kind == pin.Kind));
            Assert.Equal(row.Attributes.Select(a => (a.Kind, a.Natural, a.Cost)), actual.Attributes.Select(a => (a.Kind, a.Natural, a.Cost)));
            Assert.Equal(preview.Budget.Attributes, actual.Attributes.Sum(a => a.Cost + a.Invested));
            Assert.Equal(row.Skills, actual.Skills);
            Assert.Equal(row.Masteries, actual.Masteries);
            Assert.Equal(JsonSerializer.Serialize(original.Candidates[0]), JsonSerializer.Serialize(preview.Candidates[0]));
            Assert.Equal(JsonSerializer.Serialize(original.Candidates[2]), JsonSerializer.Serialize(preview.Candidates[2]));
            Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, changed).Value));
        }
    }

    [Fact]
    public void AttributePinsRejectInvalidAndInfeasibleRequestsWithoutChangingLegacyShape()
    {
        var state = State();
        var request = Request(state);
        foreach (var pins in new GenerationQuickAttributePin[][]
        {
            [], [null!], [new((AttributeKind)99, 1)], [new(AttributeKind.Strength, -1)],
            [new(AttributeKind.Strength, 1), new(AttributeKind.Strength, 2)]
        })
            Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
                request with { SeedOverrides = [new(0, AttributesSeed: "2", AttributePins: pins)] }).Error);
        Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [new(0, MasteriesSeed: "2", AttributePins: [new(AttributeKind.Strength, 1)])] }).Error);
        var budget = SheetRules.Budget(request.Level, request.Potential).Attributes;
        Assert.False(GenerationQuickPreview.Build(state, Master, request with
        {
            SeedOverrides = [new(0, AttributesSeed: "2", AttributePins: [new(AttributeKind.Strength, budget), new(AttributeKind.Speed, budget)])]
        }).IsSuccess);
        var legacy = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, AttributesSeed: "2")] }).Value!;
        Assert.DoesNotContain("AttributePins", JsonSerializer.Serialize(legacy));
    }
    [Fact]
    public void SkillAndMasteryPinsPreservePurchasedPointsIncludingZeroAndReplay()
    {
        var state = State();
        var request = Request(state);
        var original = GenerationQuickPreview.Build(state, Master, request).Value!;
        var row = original.Candidates[1];
        var skillPins = row.Skills.Take(3).Reverse().Select(skill => new GenerationQuickSkillPin(skill.Id, skill.Points)).ToArray();
        var mastery = row.Masteries!.First();
        var absent = SheetCatalog.Masteries.First(group => group.Conventional && row.Masteries!.All(m => m.Id != group.Id));
        GenerationQuickMasteryPin[] masteryPins = [new(mastery.Id, mastery.Rank), new(absent.Id, 0)];
        var changed = request with { SeedOverrides = [new(1, "37", "38", SkillPins: skillPins, MasteryPins: masteryPins)] };
        var result = GenerationQuickPreview.Build(state, Master, changed);
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        var actual = preview.Candidates[1];
        var seed = Assert.Single(preview.SeedOverrides!);
        Assert.Equal(skillPins.OrderBy(pin => pin.Id, StringComparer.Ordinal), seed.SkillPins!);
        Assert.Equal(masteryPins.OrderBy(pin => pin.Id, StringComparer.Ordinal), seed.MasteryPins!);
        foreach (var pin in skillPins)
            Assert.Equal(pin.Points, actual.Skills.Single(skill => skill.Id == pin.Id).Points);
        Assert.Equal(mastery, actual.Masteries!.Single(m => m.Id == mastery.Id));
        Assert.DoesNotContain(actual.Masteries!, m => m.Id == absent.Id);
        Assert.Equal(preview.Budget.Skills, actual.Skills.Sum(skill => skill.Points));
        Assert.Equal(preview.Budget.Masteries, actual.Masteries!.Sum(m => m.PurchasedPoints));
        Assert.Equal(row.Attributes, actual.Attributes);
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[0]), JsonSerializer.Serialize(preview.Candidates[0]));
        Assert.Equal(JsonSerializer.Serialize(original.Candidates[2]), JsonSerializer.Serialize(preview.Candidates[2]));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, changed).Value));
    }

    [Fact]
    public void PinOriginIsKeptSortedAndNeverChangesTheDraw()
    {
        var state = State(); var request = Request(state); var row = GenerationQuickPreview.Build(state, Master, request).Value!.Candidates[0];
        GenerationQuickResult Build(GenerationPinOrigin? skill, GenerationPinOrigin? mastery, GenerationPinOrigin? attribute)
        {
            var result = GenerationQuickPreview.Build(state, Master, request with
            {
                SeedOverrides = [new(0, "5", "6", "7", [new(AttributeKind.Strength, row.Attributes.Single(a => a.Kind == AttributeKind.Strength).Invested, attribute)],
                    [new(row.Skills[1].Id, row.Skills[1].Points, skill), new(row.Skills[0].Id, row.Skills[0].Points)], [new(row.Masteries![0].Id, row.Masteries[0].Rank, mastery)])]
            });
            Assert.True(result.IsSuccess, result.Error); return JsonSerializer.Deserialize<GenerationQuickResult>(JsonSerializer.Serialize(result.Value))!;
        }
        var marked = Build(GenerationPinOrigin.Manual, GenerationPinOrigin.Preserved, GenerationPinOrigin.Manual); var plain = Build(null, null, null);
        var seed = Assert.Single(marked.SeedOverrides!);
        Assert.Equal(GenerationPinOrigin.Manual, seed.SkillPins!.Single(p => p.Id == row.Skills[1].Id).Origin); Assert.Null(seed.SkillPins!.Single(p => p.Id == row.Skills[0].Id).Origin);
        Assert.Equal((GenerationPinOrigin.Preserved, GenerationPinOrigin.Manual), (seed.MasteryPins![0].Origin!.Value, seed.AttributePins![0].Origin!.Value));
        // Só informação: mesmos candidatos, e quem não marca continua com o JSON de antes.
        Assert.Equal(JsonSerializer.Serialize(plain.Candidates), JsonSerializer.Serialize(marked.Candidates)); Assert.DoesNotContain("\"Origin\"", JsonSerializer.Serialize(plain.SeedOverrides));
        var unknown = (GenerationPinOrigin)9;
        foreach (var bad in new GenerationQuickStageSeed[] { new(0, "5", SkillPins: [new("athletics", 1, unknown)]), new(0, MasteriesSeed: "5", MasteryPins: [new("shields", 1, unknown)]), new(0, AttributesSeed: "5", AttributePins: [new(AttributeKind.Strength, 1, unknown)]) })
            Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [bad] }).Error);
    }

    [Fact]
    public void SkillAndMasteryPinsRejectInvalidAndInfeasibleCombinations()
    {
        var state = State();
        var request = Request(state) with { Level = 1 };
        foreach (var pins in new GenerationQuickSkillPin[][]
        {
            [], [null!], [new("unknown", 1)], [new("athletics", 11)], [new("athletics", -1)],
            [new("athletics", 1), new("athletics", 2)]
        })
            Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
                request with { SeedOverrides = [new(0, SkillsSeed: "2", SkillPins: pins)] }).Error);
        foreach (var pins in new GenerationQuickMasteryPin[][]
        {
            [], [null!], [new("vox", 1)], [new("shields", 6)], [new("shields", -1)],
            [new("shields", 1), new("shields", 2)]
        })
            Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
                request with { SeedOverrides = [new(0, MasteriesSeed: "2", MasteryPins: pins)] }).Error);
        Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [new(0, MasteriesSeed: "2", SkillPins: [new("athletics", 1)])] }).Error);
        Assert.Equal("invalid_generation_stage_seed", GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [new(0, SkillsSeed: "2", MasteryPins: [new("shields", 1)])] }).Error);
        Assert.False(GenerationQuickPreview.Build(state, Master, request with
        {
            SeedOverrides = [new(0, SkillsSeed: "2", SkillPins: [new("athletics", 10), new("stealth", 10)])]
        }).IsSuccess);
        Assert.False(GenerationQuickPreview.Build(state, Master, request with
        {
            SeedOverrides = [new(0, MasteriesSeed: "2", MasteryPins: [new("shields", 5)])]
        }).IsSuccess);
        var legacy = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, "2", "2")] }).Value!;
        Assert.DoesNotContain("SkillPins", JsonSerializer.Serialize(legacy));
        Assert.DoesNotContain("MasteryPins", JsonSerializer.Serialize(legacy));
    }

    [Fact]
    public void ZeroVarianceAllowsOnlyCompleteExactAttributePinsWithoutChangingOtherStages()
    {
        var state = State();
        var request = Request(state) with { Variability = 0 };
        var original = GenerationQuickPreview.Build(state, Master, request).Value!;
        var row = original.Candidates[0];
        var source = row.Attributes.First(a => a.Invested > 0);
        var target = row.Attributes.First(a => a.Kind != source.Kind);
        var pins = row.Attributes.Select(a => new GenerationQuickAttributePin(a.Kind,
            a.Invested + (a.Kind == source.Kind ? -1 : a.Kind == target.Kind ? 1 : 0))).ToArray();
        var changed = request with { SeedOverrides = [new(0, AttributesSeed: request.Seed, AttributePins: pins)] };
        var result = GenerationQuickPreview.Build(state, Master, changed);
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        var actual = preview.Candidates[0];
        Assert.Equal(pins.OrderBy(a => a.Kind).Select(a => (a.Kind, a.Invested)), actual.Attributes.Select(a => (a.Kind, a.Invested)));
        Assert.Equal(row.Attributes.Select(a => (a.Kind, a.Natural, a.Cost)), actual.Attributes.Select(a => (a.Kind, a.Natural, a.Cost)));
        Assert.Equal(preview.Budget.Attributes, actual.Attributes.Sum(a => a.Cost + a.Invested));
        Assert.Equal(row.Skills, actual.Skills);
        Assert.Equal(row.Masteries, actual.Masteries);
        Assert.Equal(JsonSerializer.Serialize(original.Candidates.Skip(1)), JsonSerializer.Serialize(preview.Candidates.Skip(1)));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, changed).Value));
        Assert.Equal("generation_stage_attributes_no_variability", GenerationQuickPreview.Build(state, Master,
            request with { SeedOverrides = [new(0, AttributesSeed: request.Seed, AttributePins: pins[..5])] }).Error);
        pins[0] = pins[0] with { Invested = pins[0].Invested + 1 };
        Assert.False(GenerationQuickPreview.Build(state, Master, changed).IsSuccess);
    }

    [Fact]
    public void OptionalSkillAndMasteryPrioritiesPreserveBudgetsReplayAndLegacyShape()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20 };
        var legacy = GenerationQuickPreview.Build(state, Master, request).Value!;
        var empty = GenerationQuickPreview.Build(state, Master, request with { SkillPriorities = [], MasteryPriorities = [] }).Value!;
        Assert.Equal(JsonSerializer.Serialize(legacy), JsonSerializer.Serialize(empty));
        var focusedRequest = request with { SkillPriorities = ["stealth", "athletics"], MasteryPriorities = ["martial-arts"] };
        var focusedResult = GenerationQuickPreview.Build(state, Master, focusedRequest);
        Assert.True(focusedResult.IsSuccess, focusedResult.Error);
        var focused = focusedResult.Value!;
        Assert.Equal(new[] { "athletics", "stealth" }, focused.SkillPriorities!);
        Assert.Equal(new[] { "martial-arts" }, focused.MasteryPriorities!);
        var reordered = GenerationQuickPreview.Build(state, Master, focusedRequest with { SkillPriorities = ["athletics", "stealth"] });
        Assert.Equal(JsonSerializer.Serialize(focused), JsonSerializer.Serialize(reordered.Value));
        Assert.Equal(JsonSerializer.Serialize(legacy.Candidates.Select(row => row.Attributes)),
            JsonSerializer.Serialize(focused.Candidates.Select(row => row.Attributes)));
        Assert.True(focused.Candidates.Sum(row => row.Skills.Where(skill => skill.Id is "athletics" or "stealth").Sum(skill => skill.Points))
            > legacy.Candidates.Sum(row => row.Skills.Where(skill => skill.Id is "athletics" or "stealth").Sum(skill => skill.Points)));
        Assert.True(focused.Candidates.Sum(row => row.Masteries!.Where(mastery => mastery.Id == "martial-arts").Sum(mastery => mastery.Rank))
            > legacy.Candidates.Sum(row => row.Masteries!.Where(mastery => mastery.Id == "martial-arts").Sum(mastery => mastery.Rank)));
        Assert.All(focused.Candidates, row =>
        {
            Assert.Equal(focused.Budget.Skills, row.Skills.Sum(skill => skill.Points));
            Assert.Equal(focused.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            Assert.All(row.Masteries!, mastery => Assert.Equal(0L, mastery.Experience));
        });
        Assert.Equal("invalid_generation_quick_priorities", GenerationQuickPreview.Build(state, Master,
            focusedRequest with { SkillPriorities = ["stealth", "stealth"] }).Error);
        Assert.Equal("invalid_generation_quick_priorities", GenerationQuickPreview.Build(state, Master,
            focusedRequest with { MasteryPriorities = ["not-a-family"] }).Error);
    }

    [Fact]
    public void LimitsBoundEveryCandidateSpendTheWholeBudgetAndKeepTheOldShape()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20 };
        var plain = GenerationQuickPreview.Build(state, Master, request).Value!;
        Assert.DoesNotContain("Limits", JsonSerializer.Serialize(plain));
        Assert.Equal(JsonSerializer.Serialize(plain), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master,
            request with { Limits = new([], []) }).Value));

        // Os dois limites ficam fora do que o sorteio livre produziu: sem eles, nenhum candidato passaria.
        var floor = (int)plain.Candidates.Max(row => row.Attributes.Single(a => a.Kind == AttributeKind.Strength).Base) + 2;
        var ceiling = (int)plain.Candidates.Min(row => row.Attributes.Single(a => a.Kind == AttributeKind.Speed).Base) - 1;
        Assert.True(ceiling >= 1);
        var limited = request with
        {
            SkillPriorities = ["athletics"],
            Limits = new([new(AttributeKind.Speed, Maximum: ceiling), new(AttributeKind.Strength, Minimum: floor)],
                [new("stealth", 2, 3), new("athletics", Maximum: 1), new("medicine", Excluded: true)])
        };
        var built = GenerationQuickPreview.Build(state, Master, limited);
        Assert.True(built.IsSuccess, built.Error);
        var result = built.Value!;
        Assert.Contains(plain.Candidates, row => row.Skills.Any(skill => skill.Id == "medicine" && skill.Points > 0));
        Assert.All(result.Candidates, row =>
        {
            Assert.All(row.Attributes, attribute => Assert.Equal(attribute.Natural + attribute.Invested, attribute.Base));
            Assert.True(row.Attributes.Single(a => a.Kind == AttributeKind.Strength).Base >= floor);
            Assert.True(row.Attributes.Single(a => a.Kind == AttributeKind.Speed).Base <= ceiling);
            Assert.InRange(row.Skills.Single(skill => skill.Id == "stealth").Points, 2, 3);
            Assert.InRange(row.Skills.Single(skill => skill.Id == "athletics").Points, 0, 1);
            Assert.Equal(0, row.Skills.Single(skill => skill.Id == "medicine").Points);
            Assert.Equal(result.Budget.Attributes, row.Attributes.Sum(attribute => attribute.Cost + attribute.Invested));
            Assert.Equal(result.Budget.Skills, row.Skills.Sum(skill => skill.Points));
        });
        Assert.Equal([AttributeKind.Strength, AttributeKind.Speed], result.Limits!.Attributes!.Select(limit => limit.Kind));
        Assert.Equal(["athletics", "medicine", "stealth"], result.Limits.Skills!.Select(limit => limit.Id));
        var reordered = limited with { Limits = new(limited.Limits.Attributes!.Reverse().ToArray(), limited.Limits.Skills!.Reverse().ToArray()) };
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, reordered).Value));
    }

    [Fact]
    public void LimitsKeepSpecializationWeightsAndSurviveRegenerationAndPins()
    {
        var state = State();
        var request = Request(state) with
        {
            Specialization = 100,
            Primary = [AttributeKind.Strength, AttributeKind.Speed],
            Secondary = [AttributeKind.Constitution, AttributeKind.Precision],
            Limits = new([new(AttributeKind.Strength, Maximum: 5)], [new("stealth", Maximum: 1)])
        };
        var free = GenerationQuickPreview.Build(state, Master, request with { Limits = null }).Value!;
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        decimal Value(GenerationQuickResult preview, AttributeKind kind) => preview.Candidates[0].Attributes.Single(a => a.Kind == kind).Base;
        Assert.True(Value(free, AttributeKind.Strength) > 5);
        Assert.True(Value(result.Value!, AttributeKind.Strength) <= 5);
        // O que não coube em FOR segue os pesos da especialização: VEL continua acima de um atributo sem prioridade.
        Assert.True(Value(result.Value!, AttributeKind.Speed) > Value(result.Value!, AttributeKind.Intelligence));

        // Um limite folgado não mexe em nada: o peso do atributo limitado também é preservado.
        var loose = GenerationQuickPreview.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength, Maximum: int.MaxValue)]) }).Value!;
        Assert.Equal(JsonSerializer.Serialize(free.Candidates), JsonSerializer.Serialize(loose.Candidates));

        for (var seed = 2; seed < 12; seed++)
        {
            var again = GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, $"{seed}", AttributesSeed: $"{seed}")] });
            Assert.True(again.IsSuccess, again.Error);
            Assert.True(Value(again.Value!, AttributeKind.Strength) <= 5);
            Assert.InRange(again.Value!.Candidates[0].Skills.Single(skill => skill.Id == "stealth").Points, 0, 1);
        }

        // Um valor fixado não fura o limite, nem o limite é afrouxado para caber.
        Assert.Equal("generation_quick_limits_infeasible", GenerationQuickPreview.Build(state, Master, request with
        { SeedOverrides = [new(0, "2", SkillPins: [new("stealth", 2)])] }).Error);
        Assert.Equal("generation_quick_limits_infeasible", GenerationQuickPreview.Build(state, Master, request with
        { SeedOverrides = [new(0, AttributesSeed: "2", AttributePins: [new(AttributeKind.Strength, 9)])] }).Error);
    }

    [Fact]
    public void SkillWeightGuidesTheDrawWithoutGuaranteeingRanksOrBreakingLimits()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20 };
        GenerationQuickResult Build(string[]? priorities, params GenerationQuickSkillLimit[] skills) =>
            GenerationQuickPreview.Build(state, Master, request with { SkillPriorities = priorities, Limits = skills.Length == 0 ? null : new(Skills: skills) }).Value!;
        static string Rows(GenerationQuickResult result) => JsonSerializer.Serialize(result.Candidates);
        static int Points(GenerationQuickResult result, string id) => result.Candidates.Sum(row => row.Skills.Single(skill => skill.Id == id).Points);

        // Peso 1 é o padrão, e a prioridade é exatamente o peso 4.
        Assert.Equal(Rows(Build(null)), Rows(Build(null, new GenerationQuickSkillLimit("stealth", Weight: 1))));
        Assert.Equal(Rows(Build(["stealth"])), Rows(Build(null, new GenerationQuickSkillLimit("stealth", Weight: 4))));
        // Limitar uma perícia prioritária não apaga a prioridade dela.
        Assert.Equal(Rows(Build(["stealth"])), Rows(Build(["stealth"], new GenerationQuickSkillLimit("stealth", Maximum: 10))));

        var heavy = Build(null, new GenerationQuickSkillLimit("stealth", Weight: 1_000_000));
        Assert.True(Points(heavy, "stealth") > Points(Build(["stealth"]), "stealth"));
        var capped = Build(null, new GenerationQuickSkillLimit("stealth", Maximum: 2, Weight: 1_000_000));
        Assert.All(capped.Candidates, row => Assert.Equal(2, row.Skills.Single(skill => skill.Id == "stealth").Points));
        Assert.All(heavy.Candidates.Concat(capped.Candidates), row => Assert.Equal(heavy.Budget.Skills, row.Skills.Sum(skill => skill.Points)));
    }

    [Fact]
    public void AttributeWeightsAreFreePerAttributeAndNeverMixWithSpecialization()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20 };
        GenerationQuickResult Build(GenerationQuickRequest source, params GenerationQuickAttributeLimit[] attributes)
        {
            var built = GenerationQuickPreview.Build(state, Master, source with { Limits = attributes.Length == 0 ? null : new(attributes) });
            Assert.True(built.IsSuccess, built.Error);
            Assert.All(built.Value!.Candidates, row => Assert.Equal(built.Value.Budget.Attributes, row.Attributes.Sum(a => a.Cost + a.Invested)));
            return built.Value;
        }
        static string Rows(GenerationQuickResult result) => JsonSerializer.Serialize(result.Candidates);
        static decimal Total(GenerationQuickResult result, AttributeKind kind) => result.Candidates.Sum(row => row.Attributes.Single(a => a.Kind == kind).Base);
        var kinds = Enum.GetValues<AttributeKind>();

        // Peso 1 em todos é a receita sem pesos. Os pesos aprovados da especialização, escritos à mão, dão o mesmo resultado dela.
        var plain = Build(request);
        Assert.Equal(Rows(plain), Rows(Build(request, kinds.Select(kind => new GenerationQuickAttributeLimit(kind, Weight: 1)).ToArray())));
        var special = request with { Specialization = 75, Primary = [AttributeKind.Speed, AttributeKind.Precision], Secondary = [AttributeKind.Constitution, AttributeKind.Will] };
        Assert.Equal(Rows(Build(special)), Rows(Build(request, kinds.Select(kind => new GenerationQuickAttributeLimit(kind,
            Weight: special.Primary!.Contains(kind) ? 65 : special.Secondary!.Contains(kind) ? 25 : 10)).ToArray())));

        // Um só, ou três iguais no topo: não há dois por grupo.
        var single = Build(request, new GenerationQuickAttributeLimit(AttributeKind.Will, Weight: 50));
        Assert.All(kinds.Where(kind => kind != AttributeKind.Will), kind => Assert.True(Total(single, AttributeKind.Will) > 3 * Total(single, kind)));
        var three = Build(request, kinds[..3].Select(kind => new GenerationQuickAttributeLimit(kind, Weight: 9)).ToArray());
        Assert.True(kinds[..3].Min(kind => Total(three, kind)) > 2 * kinds[3..].Max(kind => Total(three, kind)));

        // O limite do mesmo atributo continua valendo sobre o peso.
        var capped = Build(request, new GenerationQuickAttributeLimit(AttributeKind.Will, Maximum: 5, Weight: 1_000_000));
        Assert.All(capped.Candidates, row => Assert.True(row.Attributes.Single(a => a.Kind == AttributeKind.Will).Base <= 5));

        Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(state, Master, special with
        { Limits = new([new(AttributeKind.Strength, Weight: 2)]) }).Error);
        Assert.True(GenerationQuickPreview.Build(state, Master, special with { Limits = new([new(AttributeKind.Strength, 2)]) }).IsSuccess);
        Assert.Equal("""{"Attributes":[{"Kind":0,"Minimum":2}]}""", JsonSerializer.Serialize(new GenerationQuickLimits([new(AttributeKind.Strength, 2)])));
    }

    [Fact]
    public void LimitsWithoutASingleReadingOrThatDoNotFitAreRefused()
    {
        var state = State();
        string? Error(GenerationQuickLimits limits, string[]? priorities = null) =>
            GenerationQuickPreview.Build(state, Master, Request(state) with { Limits = limits, SkillPriorities = priorities }).Error;

        GenerationQuickLimits[] ambiguous =
        [
            new([new(AttributeKind.Strength)]), new([new(AttributeKind.Strength, 0)]), new([new(AttributeKind.Strength, Maximum: 0)]),
            new([new(AttributeKind.Strength, 5, 4)]), new([new(AttributeKind.Strength, Weight: 0)]), new([new(AttributeKind.Strength, Weight: 1_000_001)]), new([new((AttributeKind)99, 1)]), new([null!]),
            new([new(AttributeKind.Strength, 2), new(AttributeKind.Strength, Maximum: 9)]),
            new(Skills: [new("stealth")]), new(Skills: [new("stealth", 1, Excluded: true)]), new(Skills: [new("stealth", Maximum: 0, Excluded: true)]),
            new(Skills: [new("stealth", -1)]), new(Skills: [new("stealth", Maximum: 11)]), new(Skills: [new("stealth", 3, 2)]),
            new(Skills: [new("unknown", 1)]), new(Skills: [new("stealth", Weight: 0)]), new(Skills: [new("stealth", Weight: 1_000_001)]), new(Skills: [new("stealth", Excluded: true, Weight: 2)]), new(Skills: [null!]), new(Skills: [new("stealth", 1), new("stealth", Maximum: 4)])
        ];
        Assert.All(ambiguous, limits => Assert.Equal("invalid_generation_quick_limits", Error(limits)));
        Assert.Equal("invalid_generation_quick_limits", Error(new(Skills: [new("stealth", Excluded: true)]), ["stealth"]));

        Assert.Equal("invalid_generation_quick_limits", Error(new(Skills: [new("stealth", Weight: 2)]), ["stealth"]));

        Assert.Equal("generation_quick_limits_infeasible", Error(new([new(AttributeKind.Strength, int.MaxValue)])));
        Assert.Equal("generation_quick_limits_infeasible", Error(new(Enum.GetValues<AttributeKind>().Select(kind => new GenerationQuickAttributeLimit(kind, Maximum: 1)).ToArray())));
        Assert.Equal("generation_quick_limits_infeasible", Error(new(Skills: SheetCatalog.Skills.Select(id => new GenerationQuickSkillLimit(id, 10)).ToArray())));
        Assert.Equal("generation_quick_limits_infeasible", Error(new(Skills: SheetCatalog.Skills.Select(id => new GenerationQuickSkillLimit(id, Excluded: true)).ToArray())));
    }

    [Fact]
    public void PrioritiesDoNotOverrideExplicitZeroPinsOrMasteryPolicy()
    {
        var state = State();
        var request = Request(state) with
        {
            SkillPriorities = ["stealth"],
            MasteryPriorities = ["martial-arts"],
            SeedOverrides = [new(0, "2", "3", SkillPins: [new("stealth", 0)], MasteryPins: [new("martial-arts", 0)])]
        };
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        var row = result.Value!.Candidates[0];
        Assert.Equal(0, row.Skills.Single(skill => skill.Id == "stealth").Points);
        Assert.DoesNotContain(row.Masteries!, mastery => mastery.Id == "martial-arts" && mastery.Rank != 0);
        Assert.Equal("generation_stage_masteries_unavailable", GenerationQuickPreview.Build(
            state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, Master, request).Error);
    }

}
