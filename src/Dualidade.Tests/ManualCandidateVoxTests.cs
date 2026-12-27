using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ManualCandidateVoxTests
{
    private static SheetState Human() => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "Fixture")
    };

    private static CampaignState Campaign(params ManifestationDefinition[] definitions) => new(Guid.NewGuid(), "Fixture", 1,
        [], [], [], [], [], [], [], [], [], Assets: new(new(Manifestations: definitions)));

    private static DefinitionPin Pin(ManifestationDefinition definition) => new(definition.Id, definition.Version);

    [Fact]
    public void ExplicitLearningUsesCanonicalSlotsWithoutMutatingSheetOrGrantingMastery()
    {
        var a = VoxLearningTests.Definition("a");
        var b = VoxLearningTests.Definition("b", grade: 1);
        var state = Campaign(a, b);
        var sheet = Human();
        var result = ManualCandidateVox.Prepare(state, sheet, [Pin(b), Pin(a)]);
        Assert.True(result.IsSuccess, result.Error);
        var plan = result.Value!;
        Assert.Equal(5, plan.LearningSlots);
        Assert.Equal(new[] { Pin(a), Pin(b) }, plan.Knowledge.Learned);
        Assert.Equal(10m, plan.Learned[1].LearningIntelligence);
        Assert.Null(sheet.VoxKnowledge);
        Assert.Empty(sheet.Masteries);
        Assert.All(plan.Learned, row => Assert.False(row.HasActionAdapter || row.HasReactionAdapter));
        var replay = ManualCandidateVox.Prepare(state, sheet, [Pin(a), Pin(b)]);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(plan.Learned, replay.Value!.Learned);
    }

    [Fact]
    public void LearningRejectsUnknownOrSecretRevisionsAndHonorsActiveScope()
    {
        var old = VoxLearningTests.Definition("a");
        var latest = old with { Version = "v2" };
        var hidden = VoxLearningTests.Definition("hidden") with { Visibility = AssetVisibility.MasterOnly };
        var state = Campaign(old, latest, hidden);
        Assert.Equal("vox_definition_unavailable", ManualCandidateVox.Prepare(state, Human(), [Pin(old)]).Error);
        Assert.Equal("vox_definition_unavailable", ManualCandidateVox.Prepare(state, Human(), [Pin(hidden)]).Error);
        Assert.True(ManualCandidateVox.Prepare(state, Human(), [Pin(latest)]).IsSuccess);
        var scoped = state with { Assets = state.Assets! with { Scopes = [new("s", 0, null, [Pin(old)])] } };
        Assert.True(ManualCandidateVox.Prepare(scoped, Human(), [Pin(old)]).IsSuccess);
        Assert.Equal("vox_definition_unavailable", ManualCandidateVox.Prepare(scoped, Human(), [Pin(latest)]).Error);
    }

    [Fact]
    public void InvalidAccessIntelligenceDuplicatesAndExcessSlotsAreRejected()
    {
        var low = VoxLearningTests.Definition("low");
        var high = VoxLearningTests.Definition("high", grade: 9);
        var many = Enumerable.Range(0, 6).Select(i => VoxLearningTests.Definition($"v-{i}")).ToArray();
        var state = Campaign([low, high, .. many]);
        Assert.Equal("generation_vox_invalid_plan", ManualCandidateVox.Prepare(state, Human(), [Pin(low), Pin(low)]).Error);
        Assert.Equal("vox_slots_full", ManualCandidateVox.Prepare(state, Human(), many.Select(Pin).ToArray()).Error);
        Assert.Equal("vox_learning_intelligence_insufficient", ManualCandidateVox.Prepare(state, Human(), [Pin(high)]).Error);
        var demon = Human() with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture") };
        Assert.Equal("generation_vox_access_unavailable", ManualCandidateVox.Prepare(state, demon, [Pin(low)]).Error);
        Assert.Equal("generation_vox_access_unavailable", ManualCandidateVox.Prepare(state, Human() with { VoxKnowledge = new([]) }, [Pin(low)]).Error);
    }

    [Fact]
    public void AssistedLearningSelectsOnlyEligiblePinsAndIsIndependentOfPoolOrder()
    {
        var definitions = Enumerable.Range(0, 8).Select(i => VoxLearningTests.Definition($"v-{i}")).ToArray();
        var high = VoxLearningTests.Definition("high", grade: 9);
        var state = Campaign([.. definitions, high]);
        var pool = definitions.Append(high).Select(Pin).ToArray();
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        var plan = ManualCandidateVox.PrepareAssisted(state, Human(), pool, 2, seed, 0);
        Assert.True(plan.IsSuccess, plan.Error);
        Assert.Equal(2, plan.Value!.Knowledge.Learned.Length);
        Assert.Equal(8, plan.Value!.Assisted!.Eligible);
        Assert.Equal(Pin(high), Assert.Single(plan.Value!.Assisted!.IntelligenceExcluded));
        var replay = ManualCandidateVox.PrepareAssisted(state, Human(), pool.Reverse().ToArray(), 2, seed, 0);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(plan.Value!.Knowledge.Learned, replay.Value!.Knowledge.Learned);
        var diverse = Enumerable.Range(0, 20).Select(i => string.Join(",", ManualCandidateVox.PrepareAssisted(state,
            Human(), pool, 2, seed, (ulong)i).Value!.Knowledge.Learned.Select(p => p.Id))).Distinct().Count();
        Assert.True(diverse > 1);
    }

    // Diretriz de 27/12/2026, §3: com o catálogo inteiro indicado, o papel escolhe pela função, sem sorteio.
    [Fact]
    public void TheFunctionPolicyPicksForTheRoleFromAPoolLargerThanTheOldLimit()
    {
        ManifestationDefinition Named(string id, string text) => VoxLearningTests.Definition(id) with { Mechanics = text };
        ManifestationDefinition[] definitions = [Named("cura", "Recupera 3d6 de HP."), Named("escudo", "Concede redução de 20% contra dano."), Named("fogo", "Causa 3d6 de dano de fogo."), Named("raio", "Causa 3d6 de dano elétrico."),
            .. Enumerable.Range(0, 40).Select(i => Named($"z-{i:00}", "Faz uma luz pequena."))];
        var state = Campaign(definitions);
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        string[] Learn(SpecializationRole role, ulong slot = 0)
        {
            var plan = ManualCandidateVox.PrepareAssisted(state, Human(), definitions.Select(Pin).ToArray(), 2, seed, slot, "fit", new(role, new Dictionary<string, decimal>()));
            Assert.True(plan.IsSuccess, plan.Error);
            Assert.Equal(plan.Value!.Knowledge.Learned.Select(p => p.Id).Order(), plan.Value.Assisted!.Fits!.Select(fit => fit.Pin.Id).Order());
            return [.. plan.Value.Knowledge.Learned.Select(p => p.Id).Order()];
        }
        Assert.Equal(["cura", "escudo"], Learn(SpecializationRole.Support));
        Assert.Equal(["fogo", "raio"], Learn(SpecializationRole.Artillery));
        Assert.Equal(Learn(SpecializationRole.Support), Learn(SpecializationRole.Support, 9));
        Assert.Equal("generation_vox_invalid_plan", ManualCandidateVox.PrepareAssisted(state, Human(), [Pin(definitions[0])], 2, seed, 0, "fit").Error);
    }

    [Fact]
    public void AssistedLearningCapsSlotsAndAllowsExplicitEmptyKnowledge()
    {
        var definitions = Enumerable.Range(0, 8).Select(i => VoxLearningTests.Definition($"v-{i}")).ToArray();
        var high = VoxLearningTests.Definition("high", grade: 9);
        var state = Campaign([.. definitions, high]);
        var seed = new GenerationSeed(1, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        var full = ManualCandidateVox.PrepareAssisted(state, Human(), definitions.Select(Pin).ToArray(), 28, seed, 0);
        Assert.True(full.IsSuccess, full.Error);
        Assert.Equal(5, full.Value!.Knowledge.Learned.Length);
        var empty = ManualCandidateVox.PrepareAssisted(state, Human(), [Pin(high)], 2, seed, 0);
        Assert.True(empty.IsSuccess, empty.Error);
        Assert.Empty(empty.Value!.Knowledge.Learned);
        Assert.Empty(empty.Value!.Learned);
        Assert.Equal(0, empty.Value!.Assisted!.Eligible);
    }

    [Fact]
    public void AssistedLearningNeverSilentlySkipsInvalidDefinitionsOrAccess()
    {
        var low = VoxLearningTests.Definition("low");
        var hidden = VoxLearningTests.Definition("hidden") with { Visibility = AssetVisibility.MasterOnly };
        var state = Campaign(low, hidden);
        var seed = new GenerationSeed(1, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        Assert.Equal("vox_definition_unavailable", ManualCandidateVox.PrepareAssisted(state, Human(), [Pin(low), Pin(hidden)], 1, seed, 0).Error);
        Assert.Equal("generation_vox_invalid_plan", ManualCandidateVox.PrepareAssisted(state, Human(), [Pin(low), Pin(low)], 1, seed, 0).Error);
        Assert.Equal("generation_vox_invalid_plan", ManualCandidateVox.PrepareAssisted(state, Human(), [Pin(low)], 0, seed, 0).Error);
        var demon = Human() with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture") };
        Assert.Equal("generation_vox_access_unavailable", ManualCandidateVox.PrepareAssisted(state, demon, [Pin(low)], 1, seed, 0).Error);
    }

    private static ManifestationDefinition Executable(string id, int grade = 1) => VoxLearningTests.Definition(id, grade: grade) with
    {
        Access = new([], MasteryId: "vox", Eligible: true),
        Activation = new(ActivationKind.Active, ActionCost: "main", Recitation: "Fixture")
    };

    private static SheetState Funded(decimal stock = 100000, decimal balance = 1000) => CombatEngineTests.Sheet() with
    {
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "Fixture"),
        Secrets = new(EnergyStock: stock),
        CurrentEnergy = balance
    };

    [Fact]
    public void InitialPaymentUsesActualControlAndDoesNotSpendOrBindPolicies()
    {
        var definition = Executable("paid");
        var sheet = Funded();
        sheet = sheet with { Resources = sheet.Resources! with { ControlOverride = .5m } };
        var before = System.Text.Json.JsonSerializer.Serialize(sheet);
        var result = ManualCandidateVox.Prepare(Campaign(definition), sheet, [Pin(definition)]);
        Assert.True(result.IsSuccess, result.Error);
        var payment = Assert.Single(result.Value!.Learned).Payment;
        Assert.Equal("payable", payment.Status);
        Assert.Equal(200m, payment.Cost);
        Assert.Equal(EnergyRules.Derive(sheet).Value!.Limit, payment.Limit);
        Assert.Equal(1000m, payment.Balance);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(sheet));
    }

    [Fact]
    public void LearningRemainsValidWhenInitialPaymentExceedsFlowOrBalance()
    {
        var definition = Executable("paid");
        var state = Campaign(definition);
        var byFlow = ManualCandidateVox.Prepare(state, Funded(1000, 100), [Pin(definition)]);
        Assert.True(byFlow.IsSuccess, byFlow.Error);
        var limited = Assert.Single(byFlow.Value!.Learned).Payment;
        Assert.Equal("blocked", limited.Status);
        Assert.Equal("energy_limit_exceeded", limited.Diagnostic);
        var byBalance = ManualCandidateVox.Prepare(state, Funded(balance: 1), [Pin(definition)]);
        Assert.True(byBalance.IsSuccess, byBalance.Error);
        var poor = Assert.Single(byBalance.Value!.Learned).Payment;
        Assert.Equal("blocked", poor.Status);
        Assert.Equal("insufficient_energy", poor.Diagnostic);
        Assert.Single(byBalance.Value!.Knowledge.Learned);
    }

    [Fact]
    public void MissingAdapterOrResourcesIsUnknownNotZeroOrImpossible()
    {
        var unknown = VoxLearningTests.Definition("unknown");
        var executable = Executable("paid");
        var state = Campaign(unknown, executable);
        var plan = ManualCandidateVox.Prepare(state, Human(), [Pin(unknown), Pin(executable)]);
        Assert.True(plan.IsSuccess, plan.Error);
        Assert.All(plan.Value!.Learned, row =>
        {
            Assert.Equal("unknown", row.Payment.Status);
            Assert.Null(row.Payment.Cost);
        });
        var missing = Executable("missing-policy") with { EnergyPolicyIds = ["missing"] };
        var unresolved = ManualCandidateVox.Prepare(Campaign(missing), Funded(), [Pin(missing)]);
        Assert.True(unresolved.IsSuccess, unresolved.Error);
        Assert.Equal("energy_policy_unavailable", Assert.Single(unresolved.Value!.Learned).Payment.Diagnostic);
    }

    [Fact]
    public void AssistedPoliciesPreferOrRequirePayableWithoutConfusingUnknownAndBlocked()
    {
        var free = Executable("free", 0);
        var costly = Executable("costly");
        var unknown = VoxLearningTests.Definition("unknown");
        var state = Campaign(free, costly, unknown);
        DefinitionPin[] pool = [Pin(costly), Pin(unknown), Pin(free)];
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        var sheet = Funded(1000, 100);
        var strict = ManualCandidateVox.PrepareAssisted(state, sheet, pool, 3, seed, 0, "only-payable");
        Assert.True(strict.IsSuccess, strict.Error);
        var value = strict.Value!;
        Assert.Equal(Pin(free), Assert.Single(value.Knowledge.Learned));
        Assert.Equal(0m, Assert.Single(value.Learned).Payment.Cost);
        Assert.Equal(3, value.Assisted!.Eligible);
        Assert.Equal(1, value.Assisted!.InitiallyPayable);
        Assert.Equal(1, value.Assisted!.PaymentBlocked);
        Assert.Equal(1, value.Assisted!.PaymentUnknown);
        for (ulong slot = 0; slot < 8; slot++)
        {
            var preferred = ManualCandidateVox.PrepareAssisted(state, sheet, pool, 1, seed, slot, "prefer-payable");
            Assert.True(preferred.IsSuccess, preferred.Error);
            Assert.Equal(Pin(free), Assert.Single(preferred.Value!.Knowledge.Learned));
            var replay = ManualCandidateVox.PrepareAssisted(state, sheet, pool.Reverse().ToArray(), 1, seed, slot, "prefer-payable");
            Assert.Equal(preferred.Value!.Knowledge.Learned, replay.Value!.Knowledge.Learned);
        }
        var filled = ManualCandidateVox.PrepareAssisted(state, sheet, pool, 3, seed, 0, "prefer-payable");
        Assert.True(filled.IsSuccess, filled.Error);
        Assert.Equal(3, filled.Value!.Knowledge.Learned.Length);
        var empty = ManualCandidateVox.PrepareAssisted(state, sheet, [Pin(costly), Pin(unknown)], 3, seed, 0, "only-payable");
        Assert.True(empty.IsSuccess, empty.Error);
        Assert.Empty(empty.Value!.Knowledge.Learned);
        Assert.Equal("generation_vox_invalid_plan", ManualCandidateVox.PrepareAssisted(state, sheet, pool, 1, seed, 0, "invalid").Error);
    }
}
