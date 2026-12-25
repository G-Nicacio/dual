using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;

namespace Dualidade.Tests;

public sealed class ImmortalityTests
{
    private static SheetState Ordinary() => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "Fixture"),
        ManagedAccess = new(true, false),
        HistoricalClass = CharacterClass.Supernatural,
        Profile = new(ApparentRace: "Humano", Age: 5),
        CurrentHp = 23,
        CurrentEnergy = 17
    };

    private static ImmortalAcquisition Acquisition(decimal age = 5) => new(Guid.NewGuid(), "Momento reservado", "Fonte reservada", age, true);

    private static SheetState Conventional(SheetState? original = null, ImmortalAcquisition? acquisition = null)
    {
        var result = ImmortalityRules.PrepareConventional(original ?? Ordinary(), acquisition ?? Acquisition());
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Theory]
    [InlineData(ImmortalHeartState.IntactInBody, true, true, false)]
    [InlineData(ImmortalHeartState.IntactRemoved, true, true, true)]
    [InlineData(ImmortalHeartState.Destroyed, false, false, false)]
    public void ConventionalComponentsFollowHeartIntegrity(ImmortalHeartState heart, bool protectedFromDeath, bool regenerates, bool trance)
    {
        var sheet = Conventional();
        var state = sheet.Immortality! with { Heart = heart };
        Assert.Equal(new ImmortalityProperties(protectedFromDeath, false, regenerates, trance, 5), ImmortalityRules.Properties(state));
        Assert.True(SheetRules.Validate(sheet with { Immortality = state }).IsSuccess);
        Assert.Equal(23m, sheet.CurrentHp);
        Assert.Equal(17m, sheet.CurrentEnergy);
    }

    [Theory]
    [InlineData(ImmortalHeartState.IntactInBody, true, false)]
    [InlineData(ImmortalHeartState.IntactRemoved, true, true)]
    [InlineData(ImmortalHeartState.Destroyed, false, false)]
    public void ExtractionVictimRetainsConditionalSurvivalAndHistoricalCost(ImmortalHeartState heart, bool protectedFromDeath, bool trance)
    {
        var sheet = Conventional();
        var original = sheet.Immortality!;
        var residual = original with { Heart = heart, Regeneration = ImmortalRegeneration.None };
        Assert.Equal(original.Acquisition, residual.Acquisition);
        Assert.True(residual.Acquisition.MemoriesSacrificed);
        Assert.Equal(new ImmortalityProperties(protectedFromDeath, false, false, trance, 5), ImmortalityRules.Properties(residual));
        Assert.True(SheetRules.Validate(sheet with { Immortality = residual }).IsSuccess);
    }

    [Theory]
    [InlineData(ImmortalHeartState.IntactInBody)]
    [InlineData(ImmortalHeartState.IntactRemoved)]
    [InlineData(ImmortalHeartState.Destroyed)]
    public void AbsoluteReturnAndRegenerationDoNotDependOnHeart(ImmortalHeartState heart)
    {
        // Estado excepcional de fixture; nenhuma rota genérica de concessão absoluta.
        var state = new ImmortalityState(Acquisition(30) with { MemoriesSacrificed = false }, heart,
            ImmortalSurvival.UnconditionalReturn, ImmortalRegeneration.Unconditional, false);
        Assert.Equal(new ImmortalityProperties(false, true, true, false, null), ImmortalityRules.Properties(state));
        Assert.False(state.Acquisition.MemoriesSacrificed);
        Assert.True(SheetRules.Validate(Ordinary() with { Immortality = state }).IsSuccess);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(15)]
    [InlineData(40)]
    public void AgeIsFrozenAtAcquisitionWithoutMaturation(int age)
    {
        var sheet = Conventional(acquisition: Acquisition(age));
        Assert.Equal((decimal)age, ImmortalityRules.Properties(sheet.Immortality!).FrozenAge);
        Assert.Equal(Ordinary().Profile, sheet.Profile);
    }

    [Fact]
    public void AcquisitionPreservesIdentityBudgetsResourcesAndOrdinarySupernaturalCap()
    {
        var original = Ordinary();
        var sheet = Conventional(original);
        Assert.Equal(original, sheet with { Immortality = null });
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet));
        Assert.Equal(6, SheetRules.Cap(sheet));
        Assert.Equal(SheetRules.Spent(original), SheetRules.Spent(sheet));
        Assert.Equal(SheetRules.HpMaximum(original), SheetRules.HpMaximum(sheet));
        Assert.Null(sheet.AvatarAcquisition);
        Assert.False(sheet.Secrets.Access?.FirstEcho ?? false);
        Assert.Equal("immortality_already_recorded", ImmortalityRules.PrepareConventional(sheet, Acquisition()).Error);
    }

    [Theory]
    [InlineData(RacialEnergyNature.Demonic)]
    [InlineData(RacialEnergyNature.Divine)]
    public void HybridOriginAndEveryStageArePreserved(RacialEnergyNature nature)
    {
        foreach (var stage in Enum.GetValues<HybridStage>())
        {
            // Apenas a evidência racial: não fabricar Ascensão, Assimilação ou capacidades.
            var original = Ordinary() with { RacialIdentity = new(RacialOrigin.Hybrid, nature, stage, "Fixture") };
            var sheet = Conventional(original);
            Assert.Equal(original.RacialIdentity, sheet.RacialIdentity);
            Assert.Equal(original, sheet with { Immortality = null });
        }
    }

    [Fact]
    public void NewConventionalAcquisitionRequiresManagedInnateAndExplicitHistoricalCost()
    {
        var original = Ordinary();
        Assert.Equal("immortality_innate_registration_required", ImmortalityRules.PrepareConventional(original with { ManagedAccess = null }, Acquisition()).Error);
        Assert.Equal("immortality_innate_registration_required", ImmortalityRules.PrepareConventional(original with { ManagedAccess = new(false, true) }, Acquisition()).Error);
        Assert.Equal("invalid_immortality_acquisition", ImmortalityRules.PrepareConventional(original, Acquisition() with { MemoriesSacrificed = false }).Error);
        Assert.Equal("immortality_origin_not_supported", ImmortalityRules.PrepareConventional(original with { RacialIdentity = null }, Acquisition()).Error);
        Assert.Equal("immortality_combination_pending", ImmortalityRules.PrepareConventional(original with { Secrets = new(Access: new(FirstEcho: true)) }, Acquisition()).Error);
        Assert.Equal("immortality_level_not_supported", ImmortalityRules.PrepareConventional(original with { Level = 7 }, Acquisition()).Error);
        Assert.Null(original.Immortality);
    }

    [Fact]
    public void InvalidRecordCannotPassSheetValidationAndLegacySheetRemainsUnchanged()
    {
        var original = Ordinary();
        var state = Conventional(original).Immortality!;
        foreach (var bad in new[] { state with { Acquisition = state.Acquisition with { CommandId = Guid.Empty } },
            state with { Acquisition = state.Acquisition with { AgeAtAcquisition = -1 } },
            state with { Acquisition = state.Acquisition with { Source = " " } },
            state with { Acquisition = state.Acquisition with { Moment = "" } },
            state with { Heart = (ImmortalHeartState)99 }, state with { Survival = (ImmortalSurvival)99 },
            state with { Regeneration = (ImmortalRegeneration)99 } })
            Assert.Equal("invalid_immortality_record", SheetRules.Validate(original with { Immortality = bad }).Error);
        Assert.Equal("immortality_requires_supernatural_class", SheetRules.Validate(SheetRules.Create() with { Immortality = state }).Error);
        Assert.True(SheetRules.Validate(original).IsSuccess);
        Assert.DoesNotContain("Immortality", JsonSerializer.Serialize(original));
        Assert.Null(JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(original))!.Immortality);
    }

    [Fact]
    public void PrivateProjectionAndJsonRoundTripDoNotRevealConditionToPlayer()
    {
        var original = Ordinary();
        var sheet = Conventional(original);
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!;
        Assert.Equal(sheet.Immortality, restored.Immortality);
        Assert.Equal(sheet.Immortality, SheetRules.Project(restored, true).Private!.Immortality);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(original, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
        Assert.DoesNotContain("Immortality", JsonSerializer.Serialize(SheetRules.Project(original, true)));
        var edited = SheetRules.Change(restored, new(SheetAction.EditProfile, Profile: new(ApparentRace: "Humano")), true, [], null);
        Assert.True(edited.IsSuccess, edited.Error);
        Assert.Equal(sheet.Immortality, edited.Value!.Immortality);
        var sealedInnate = restored with { ManagedAccess = new(false, false) };
        Assert.True(SheetRules.Validate(sealedInnate).IsSuccess);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sealedInnate));
    }

    [Fact]
    public void RegenerationAloneDoesNotImplyDeathProtectionOrReturn()
    {
        var state = Conventional().Immortality! with
        {
            Survival = ImmortalSurvival.None,
            Regeneration = ImmortalRegeneration.Unconditional,
            Heart = ImmortalHeartState.Destroyed
        };
        Assert.Equal(new ImmortalityProperties(false, false, true, false, 5), ImmortalityRules.Properties(state));
    }

    [PostgresFact]
    public async Task ReservedStateSurvivesPostgresJsonbRoundTrip()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var sheet = Conventional();
        await using var command = db.CreateCommand("SELECT $1::jsonb::text");
        command.Parameters.AddWithValue(JsonSerializer.Serialize(sheet));
        var restored = JsonSerializer.Deserialize<SheetState>((string)(await command.ExecuteScalarAsync())!)!;
        Assert.Equal(sheet.Immortality, restored.Immortality);
        Assert.Equal(sheet.Immortality, SheetRules.Project(restored, true).Private!.Immortality);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(sheet, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
        Assert.True(SheetRules.Validate(restored).IsSuccess);
    }
}
