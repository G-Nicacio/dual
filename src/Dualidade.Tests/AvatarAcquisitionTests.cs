using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class AvatarAcquisitionTests
{
    private static SheetState Mortal(CharacterClass characterClass = CharacterClass.Martial) => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "RESERVED_AVATAR_FIXTURE"),
        HistoricalClass = characterClass,
        Secrets = new(EnergyStock: 10000, AvatarAspect: "Aspecto reservado"),
        CurrentHp = 23,
        CurrentEnergy = 17
    };

    private static AvatarAcquisition Acquisition(string moment = "Nascimento (fixture)") => new(Guid.NewGuid(), moment, "RESERVED_AVATAR_FIXTURE");

    [Fact]
    public void ExplicitAcquisitionUnlocksOnlyTheExistingClassCap()
    {
        foreach (var characterClass in Enum.GetValues<CharacterClass>())
        {
            var sheet = Mortal(characterClass);
            var acquisition = Acquisition();
            var before = SheetRules.Cap(sheet);
            var result = AvatarAcquisitionRules.Prepare(sheet, acquisition);
            Assert.True(result.IsSuccess, result.Error);
            var candidate = result.Value!;
            Assert.Equal(characterClass == CharacterClass.Martial ? 4 : 6, before);
            Assert.Equal(characterClass == CharacterClass.Martial ? 6 : 10, SheetRules.Cap(candidate));
            Assert.Equal(characterClass, SheetRules.Class(candidate));
            Assert.Equal(acquisition, candidate.AvatarAcquisition);
            Assert.Equal(sheet, candidate with { AvatarAcquisition = null });
            Assert.Equal(SheetRules.HpMaximum(sheet), SheetRules.HpMaximum(candidate));
            Assert.Equal(SheetRules.HasSupernaturalAccess(sheet), SheetRules.HasSupernaturalAccess(candidate));
            Assert.Null(sheet.AvatarAcquisition);
        }
    }

    [Fact]
    public void MortalHybridKeepsOriginStageAndExplicitLaterMoment()
    {
        var sheet = Mortal() with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "fixture") };
        var acquisition = Acquisition("Evento posterior ao nascimento (fixture)");
        var result = AvatarAcquisitionRules.Prepare(sheet, acquisition);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(sheet.RacialIdentity, result.Value!.RacialIdentity);
        Assert.Equal(acquisition, result.Value!.AvatarAcquisition);
        Assert.Equal(sheet.Secrets, result.Value!.Secrets);
    }

    [Fact]
    public void UnknownAndExcludedOriginsCannotAcquireCondition()
    {
        RacialIdentity?[] identities =
        [
            null,
            new(null, RacialEnergyNature.Human, null, "fixture"),
            new(RacialOrigin.PureDemon, null, null, "fixture"),
            new(RacialOrigin.PureGoddess, null, null, "fixture"),
            new(RacialOrigin.Profane, null, null, "fixture")
        ];
        foreach (var identity in identities)
        {
            var sheet = Mortal() with { RacialIdentity = identity };
            Assert.Equal("avatar_origin_not_confirmed", AvatarAcquisitionRules.Prepare(sheet, Acquisition()).Error);
            Assert.Null(sheet.AvatarAcquisition);
            Assert.Equal(4, SheetRules.Cap(sheet));
        }
    }

    [Fact]
    public void LegacyFlagRetainsCapWithoutFabricatedMomentOrSecondAcquisition()
    {
        var sheet = Mortal() with { Secrets = new(Access: new(Avatar: true), EnergyStock: 10000) };
        var json = JsonSerializer.Serialize(sheet);
        Assert.DoesNotContain("AvatarAcquisition", json);
        Assert.Equal(6, SheetRules.Cap(sheet));
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(sheet, Acquisition()).Error);
        Assert.Null(JsonSerializer.Deserialize<SheetState>(json)!.AvatarAcquisition);
    }

    [Fact]
    public void InvalidEvidenceAndRepeatAcquisitionDoNotRewriteTheCondition()
    {
        var sheet = Mortal();
        var evidence = Acquisition();
        foreach (var invalid in new[] { evidence with { CommandId = Guid.Empty }, evidence with { Moment = " " }, evidence with { Source = "" } })
        {
            Assert.Equal("invalid_avatar_acquisition", AvatarAcquisitionRules.Prepare(sheet, invalid).Error);
            Assert.Equal("invalid_avatar_acquisition", SheetRules.Validate(sheet with { AvatarAcquisition = invalid }).Error);
        }
        var result = AvatarAcquisitionRules.Prepare(sheet, evidence);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(candidate, evidence).Error);
        Assert.Equal("avatar_already_recorded_or_legacy", AvatarAcquisitionRules.Prepare(candidate, Acquisition("outro momento")).Error);
        Assert.Equal(evidence, candidate.AvatarAcquisition);
    }

    [Fact]
    public void AcquisitionRoundTripsWithoutPublicProjectionOrHistoryLeak()
    {
        var sheet = Mortal();
        var result = AvatarAcquisitionRules.Prepare(sheet, Acquisition());
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var restored = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(candidate))!;
        Assert.Equal(candidate.AvatarAcquisition, restored.AvatarAcquisition);
        Assert.True(SheetRules.Validate(restored).IsSuccess);
        Assert.Equal(candidate.AvatarAcquisition, SheetRules.Project(restored, true).Private!.AvatarAcquisition);
        Assert.Equal(JsonSerializer.Serialize(SheetRules.Project(sheet, false)), JsonSerializer.Serialize(SheetRules.Project(restored, false)));
    }

    [Fact]
    public void OrdinaryProfileAndLegacyConfigurationPreserveAcquisition()
    {
        var result = AvatarAcquisitionRules.Prepare(Mortal(), Acquisition());
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var edited = SheetRules.Change(candidate, new(SheetAction.EditProfile, Profile: new(ApparentRace: "Humano")), true, [], null);
        Assert.True(edited.IsSuccess, edited.Error);
        var configured = SheetRules.Change(edited.Value!, new(SheetAction.Configure, Secrets: candidate.Secrets with { RealRace = "Rótulo" }, Reason: "Fixture"), true, [], null);
        Assert.True(configured.IsSuccess, configured.Error);
        Assert.Equal(candidate.AvatarAcquisition, configured.Value!.AvatarAcquisition);
        Assert.Equal(candidate.RacialIdentity, configured.Value!.RacialIdentity);
        Assert.Equal(6, SheetRules.Cap(configured.Value!));
    }
}
