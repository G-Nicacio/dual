using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class StrahlCombatTests
{
    public const string DefinitionId = "test-author-strahl", PolicyId = "test-strahl-cost", MasteryId = "test-strahl-mastery";
    public static ManifestationDefinition Definition => new(DefinitionId, "test-1", "Strahl convencional (fixture)", "", "",
        ManifestationCategory.Racial, new(EntityKind.Character), new([], MasteryId: MasteryId, Eligible: true, Known: true),
        new(ActivationKind.Active, "main"), new("one", 60, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will),
        new(), [new(0, EffectOperation.Damage, "success", "Fixture", 800, DamageKind: HealthParcelKind.Cursed)], "Fixture, não conteúdo autoral",
        Verified: true, EnergyPolicyIds: [PolicyId]);
    public static CombatAttack Strahl => Attack("strahl") with { Strahl = new(DefinitionId, "test-1"), AccuracyBonus = 999, Cost = CombatCost.Free, EchoEligible = true };
    public static SheetState Caster(decimal hp = 500, decimal energy = 4000)
    {
        var s = Sheet(320) with { CurrentHp = hp, CurrentEnergy = energy, RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, Source: "Fixture") };
        return s with
        {
            Resources = s.Resources! with
            {
                ControlOverride = null,
                ControlLevel = 2,
                LimitAdjustment = -.025m,
                VitalPaymentEligible = true,
                Health = HealthRules.Initialize(s),
                Policies = [new(PolicyId, "Strahl", "test-1", EnergyCategory.Strahl, 5000, KnownToController: true,
                IgnoreLimit: true, VitalPayment: true, Source: "Fixture", ManifestationId: DefinitionId)]
            }
        };
    }
    public static CampaignState Ready(decimal hp = 500, decimal energy = 4000, CombatProfile? defender = null)
    {
        var baseState = Setup();
        var s = baseState with
        {
            Encounters = [],
            Assets = new(Catalog: new(Manifestations: [Definition])),
            Characters = baseState.Characters
            .Select(c => c with { Sheet = c.Id == A ? Caster(hp, energy) : Sheet(320) }).ToList()
        };
        s = Do(s, new(CombatAction.Create, Name: "Strahl sintético", Profiles: [Profile(A, Strahl), defender ?? Profile(B, x: 60)]));
        return Do(s, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    public static CampaignState Declare(CampaignState state) => Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "strahl"));
    public static CampaignState Fire(CampaignState state, int natural = 15, DefenseChoice defense = DefenseChoice.None) =>
        Do(state, new(CombatAction.React, ActorId: B, Defense: defense, PhysicalRolls: [new(20, natural)]));
    public static CampaignState WithCaster(CampaignState state, Func<SheetState, SheetState> update) => state with
    {
        Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = update(c.Sheet!) } : c).ToList()
    };

    // Xeque-Mate vale também para o Strahl comum: o enganado não responde; a marca contra outro só é gasta.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckmateReachesTheOrdinaryShot(bool fooled)
    {
        var s = Ready(energy: 6000); var e = Encounter(s); var against = fooled ? B : Guid.NewGuid();
        s = s with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Talents = new(Openings: [new(TalentOpeningKind.Unanswered, against, e.Round + 5)]) } : p)] }] };
        s = Declare(s); Assert.Equal(fooled, Encounter(s).Pending is null); if (!fooled) s = Fire(s);
        Assert.Single(Encounter(s).Events!, x => x.Kind == "attack"); Assert.Empty(CombatValidation.Participant(Encounter(s), A).Talents?.Openings ?? []);
        Assert.Equal(0, CombatValidation.Participant(Encounter(s), B).ReactionsUsed);
    }

    [Theory]
    [InlineData(500, LifeState.Alive, 50)]
    [InlineData(450, LifeState.Dying, 0)]
    [InlineData(400, LifeState.Dead, 0)]
    public void R001_RealShotPrecedesAllVitalBoundaries(decimal hp, LifeState life, decimal remaining)
    {
        var s = SurvivalRulesTests.Survivors(Ready(hp)); var original = JsonSerializer.Serialize(s); var cursor = Encounter(s).RandomCursor;
        Assert.Equal(1500, EnergyRules.Derive(Character(s, A)).Value!.Limit);
        s = Declare(s); Assert.Equal(hp, Character(s, A).CurrentHp); Assert.Equal(4000, Character(s, A).CurrentEnergy);
        Assert.Equal(cursor, Encounter(s).RandomCursor); Assert.True(Encounter(s).Turn!.MainAvailable);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!; // janela persistida/reconectada
        s = Fire(s);
        Assert.Equal(life, Character(s, A).Resources!.Health!.Life); Assert.Equal(remaining, Character(s, A).CurrentHp);
        Assert.Equal(0, Character(s, A).CurrentEnergy); Assert.Equal(200, Character(s, B).CurrentHp);
        Assert.Equal(cursor + 1, Encounter(s).RandomCursor); Assert.False(Encounter(s).Turn!.MainAvailable);
        var overload = Assert.Single(Character(s, A).Resources!.ManifestationOverloads!); Assert.Equal(DefinitionId, overload.ManifestationId); Assert.Equal(1, overload.Accumulations);
        var vital = Assert.Single(Character(s, A).Resources!.Health!.Parcels!); Assert.Equal(HealthParcelKind.VitalCost, vital.Kind);
        var events = Encounter(s).Events!; var shot = Assert.Single(events, e => e.Kind == "attack");
        Assert.True(Assert.Single(events, e => e.Kind == "strahl_energy_committed").Sequence < shot.Sequence);
        Assert.True(shot.Sequence < Assert.Single(events, e => e.Kind == "strahl_vital_settled").Sequence);
        Assert.Equal(DamageType.Cursed, Assert.Single(shot.Damage!.Components).Type); Assert.False(shot.Echo);
        Assert.Equal(DamageSourceNature.Demonic, Assert.Single(Character(s, B).Resources!.Health!.Parcels!).Impact!.Source!.Nature);
        Assert.NotEqual(original, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: life == LifeState.Dying ? [new(20, 10)] : []));
        Assert.Equal(B, Encounter(s).Turn!.CharacterId);
        Assert.Equal(life == LifeState.Dying ? 1 : 0, Encounter(s).Events!.Count(e => e.Kind == "death_save"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void MissAndCriticalNeverRollEchoOrRefundVital(int natural, bool critical)
    {
        var s = Ready(400); var cursor = Encounter(s).RandomCursor;
        s = Fire(Declare(s), natural);
        var shot = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Equal(critical, shot.Critical); Assert.False(shot.Echo); Assert.Null(shot.EchoDie); Assert.Single(shot.Rolls!);
        Assert.Equal(cursor + 1, Encounter(s).RandomCursor); Assert.Equal(LifeState.Dead, Character(s, A).Resources!.Health!.Life);
        Assert.Equal(0, Character(s, A).CurrentEnergy); Assert.Equal(critical ? 1200 : 0, shot.Damage?.Gross ?? 0);
        Assert.Equal(natural != 1, shot.Hit);
    }

    [Fact]
    public void CanonicalBindingRejectsAccessLossAndIgnoresForgedCombatNumbers()
    {
        var s = Ready(); var attack = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single();
        Assert.Equal(CombatCost.Main, attack.Cost); Assert.Equal(0, attack.AccuracyBonus); Assert.Equal(60, attack.ReachMetres);
        Assert.Equal(AttributeKind.Will, attack.Attribute); Assert.Empty(attack.Dice); Assert.False(attack.EchoEligible);
        Assert.Equal(800, Assert.Single(attack.FixedDamage!).Amount);
        foreach (var invalid in new[] {
            WithCaster(s, sheet => sheet with { RacialIdentity = null }),
            WithCaster(s, sheet => sheet with { Resources = sheet.Resources! with { Policies = [] } }),
            s with { Assets = s.Assets! with { Catalog = new(Manifestations: [Definition with { Access = Definition.Access with { Known = false } }]) } },
            s with { Assets = s.Assets! with { CapabilitySeals = [new("seal", A, DefinitionId, "test-instance", 0, 0, null)] } }
        })
        {
            var before = JsonSerializer.Serialize(invalid);
            Assert.False(CombatEngine.Apply(invalid, Guid.NewGuid(), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "strahl")).IsSuccess);
            Assert.Equal(before, JsonSerializer.Serialize(invalid));
        }
    }

    [Theory]
    [InlineData("main")]
    [InlineData("frozen")]
    [InlineData("range")]
    [InlineData("body")]
    public void TechnicalRejectionConsumesNothing(string reason)
    {
        var s = Ready();
        if (reason == "frozen") s = WithCaster(s, x => x with { Resources = x.Resources! with { Health = x.Resources.Health! with { Frozen = true } } });
        else s = s with
        {
            Encounters = [Encounter(s) with {
            Turn = Encounter(s).Turn! with { MainAvailable = reason != "main" },
            Participants = Encounter(s).Participants.Select(p => reason == "range" && p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(61) } }
                : reason == "body" && p.Profile.CharacterId == A ? p with { Conditions = [new("restrained", "test", "fixture", Restrictions: ActionRestriction.Body)] } : p).ToArray() }]
        };
        var before = JsonSerializer.Serialize(s);
        Assert.False(CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "strahl")).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void CurrentHpChangeDuringReactionRequiresNewApprovalAndCancelCannotRefundCommittedShot()
    {
        var s = Declare(Ready()); s = WithCaster(s, x => x with { CurrentHp = 400, Resources = x.Resources! with { Health = HealthRules.Initialize(x with { CurrentHp = 400 }) } });
        var before = JsonSerializer.Serialize(s);
        Assert.Equal("combat_cost_changed", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.CancelPending)); Assert.Equal(4000, Character(s, A).CurrentEnergy);
        s = Fire(Declare(s));
        Assert.Equal("reaction_window_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.CancelPending)).Error);
        Assert.Equal(0, Character(s, A).CurrentEnergy);
    }

    [Fact]
    public void MitigationAndPaidDodgeUseExistingRulesAndSacrificeIsNotMitigated()
    {
        var s = Ready(defender: Profile(B, x: 60) with { Traits = [new(DamageType.Cursed, Resistant: true)] });
        s = Fire(Declare(s), 15, DefenseChoice.Dodge);
        Assert.Equal(600, Character(s, B).CurrentHp); Assert.Equal(50, Character(s, A).CurrentHp);
        Assert.Equal(1, Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(400, Assert.Single(Encounter(s).Events!, e => e.Kind == "attack").Effective);
    }

    [Fact]
    public void CostPreviewIsPureAndPrivateEventsOnlyReachPayerOrMaster()
    {
        var s = Ready(); var p = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A); var sheet = Character(s, A);
        var before = JsonSerializer.Serialize(s); var preview = StrahlRules.Prepare(sheet, p.Profile.Attacks.Single(), false, 0);
        Assert.True(preview.IsSuccess, preview.Error); Assert.Equal(4000, preview.Value!.OwnCost); Assert.Equal(450, preview.Value.VitalCost);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        s = Fire(Declare(s));
        var gm = Guid.NewGuid(); var owner = Guid.NewGuid(); var victim = Guid.NewGuid();
        s = s with
        {
            Members = [new(gm, CampaignRole.GameMaster), new(owner, CampaignRole.Player), new(victim, CampaignRole.Player)],
            Access = [new(A, owner, true), new(B, victim, true)]
        };
        Assert.Equal(2, CombatProjection.Project(s, owner).Single().Events.Count(e => e.Kind.StartsWith("strahl_")));
        Assert.Equal(2, CombatProjection.Project(s, gm).Single().Events.Count(e => e.Kind.StartsWith("strahl_")));
        Assert.DoesNotContain(CombatProjection.Project(s, victim).Single().Events, e => e.Kind.StartsWith("strahl_"));
    }

    [Fact]
    public void LowerSurchargeTalentReachesTheShotAndItsPreviewAlike()
    {
        var talent = new TalentDefinition("rhythm", "Ritmo", "Fixture", 1, 1, [], "Fixture", "fixture", "test-1", true, true, Effects: [new(TalentEffectKind.SurchargeStep, "Fixture", .2m)]);
        var s = WithCaster(Ready(1000, 20000), x => x with { Secrets = x.Secrets with { EnergyStock = 100000 }, Talents = [.. x.Talents, new(talent.Id, talent.Version, 1)] });
        s = s with { TalentCatalog = [.. s.TalentCatalog ?? [], talent], TalentRevisionHistory = [], TalentExecutorAuthorizations = s.TalentExecutorAuthorizations ?? [] };
        s = TalentExecutorRules.SetAuthorization(s, new(talent.Id, talent.Version), A, "fixture", true).Value!;
        s = Fire(Declare(s), 10); Assert.Equal(13750, Character(s, A).CurrentEnergy);
        // 5.000 x 1,20 / 0,8, no lugar dos 7.813 da sobretaxa comum.
        var attack = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single();
        Assert.Equal(7500, StrahlRules.Prepare(Character(s, A), attack, false, 0, campaign: s).Value!.OwnCost);
        Assert.Contains("\"Own\":7500", CombatValidation.PaymentFingerprint(Character(s, A), attack, false, s));
    }

    [Fact]
    public void ProtectedStockCurrentMasteryAndPerManifestationOverloadRemainAuthoritative()
    {
        var s = Ready(1000, 20000);
        s = WithCaster(s, x => x with { Masteries = [new(MasteryId, 3, 0)], Secrets = x.Secrets with { EnergyStock = 100000 } });
        var sheet = Character(s, A); var derived = EnergyRules.Derive(sheet).Value!;
        Assert.True(derived.Protected > 0);
        s = Fire(Declare(s), 10);
        var shot = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Equal(10 + CombatMath.Mod(sheet, AttributeKind.Will) + 3, shot.AttackTotal);
        Assert.Equal(13750, Character(s, A).CurrentEnergy); Assert.Equal(derived.Protected, EnergyRules.Derive(Character(s, A)).Value!.Protected);
        Assert.Equal(800, shot.Damage!.Gross);
        s = WithCaster(s, x => x with { Resources = x.Resources! with { Policies = [.. x.Resources.Policies!, new("other", "other", "test", EnergyCategory.Conventional, 10, Source: "Fixture", ManifestationId: "other")] } });
        var p = Encounter(s).Participants.Single(p => p.Profile.CharacterId == A);
        var next = StrahlRules.Prepare(Character(s, A), p.Profile.Attacks.Single(), false, 0).Value!;
        Assert.Equal(7813, next.OwnCost); Assert.Equal(2, next.Sheet.Resources!.ManifestationOverloads!.Single(o => o.ManifestationId == DefinitionId).Accumulations);
        Assert.Equal(0, EnergyRules.OverloadFor(next.Sheet.Resources, next.Sheet.Resources.Policies!.Single(p => p.Id == "other")));
    }

    [Fact]
    public void LegitimateConventionalAccessProvesVitalAptitudeWithoutGrantingLegacyFlag()
    {
        var s = WithCaster(Ready(400), x => x with { Resources = x.Resources! with { VitalPaymentEligible = false } });
        s = Fire(Declare(s));
        Assert.Equal(LifeState.Dead, Character(s, A).Resources!.Health!.Life);
        Assert.False(Character(s, A).Resources!.VitalPaymentEligible);
    }

    [Fact]
    public void GenericManifestationCannotBypassStrahlCombatAccessAndJointResolution()
    {
        var s = WithCaster(Ready(1000, 20000), x => x with { RacialIdentity = null });
        var before = JsonSerializer.Serialize(s);
        var activation = new AssetChange(AssetAction.RecordManifestation, CharacterId: A, DefinitionId: DefinitionId,
            ScopeId: Encounter(s).ScopeId, Targets: [B], Reason: "Fixture");
        Assert.Equal("strahl_joint_executor_required", AssetEngine.Apply(s, Guid.NewGuid(), activation).Error);
        Assert.Equal("strahl_joint_executor_required", ManifestationCommitRules.ResolveImmediate(s, s.Revision,
            Guid.NewGuid(), activation, [new(0, B)]).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArenaUsesZeroMovementShotAndRevalidatesLineOfEffect(bool obstruct)
    {
        var s = Arena(Ready());
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "strahl");
        var plan = ArenaExecutionTests.Plan(s, change); Assert.Equal(0, plan.Cost);
        s = ArenaExecutionTests.Execute(s, change); Assert.NotNull(Encounter(s).Pending);
        if (obstruct) s = s with { Arena = s.Arena! with { Instance = s.Arena.Instance! with { DynamicEntities = [SpatialTests.Wall() with { Position = new(5, 5) }] } } };
        var before = JsonSerializer.Serialize(s);
        var result = CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15)]));
        Assert.Equal(!obstruct, result.IsSuccess);
        if (obstruct) { Assert.Equal("spatial_action_unavailable", result.Error); Assert.Equal(before, JsonSerializer.Serialize(s)); }
        else { Assert.Equal(200, Character(result.Value!, B).CurrentHp); Assert.Equal(0, Encounter(result.Value!).Turn!.MovementSpent); }
    }

    public static CampaignState Arena(CampaignState s, decimal distance = 8, SpatialEntity[]? entities = null)
    {
        s = s with
        {
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p with { Profile = p.Profile with { Position = new(p.Profile.CharacterId == A ? 1 : 1 + distance, 5) } }).ToArray() }],
            Members = [new(A, CampaignRole.GameMaster), new(B, CampaignRole.Player)],
            Access = [new(A, B, true)]
        };
        var map = new MapDefinition("strahl-map", "test-1", "Fixture", "Fixture", new(new(0), new(Math.Max(12, distance + 3), 12, 8)), new(.5m), entities ?? []);
        var saved = ArenaRules.Admin(s, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: map)); Assert.True(saved.IsSuccess, saved.Error); s = saved.Value!;
        var opened = ArenaRules.Admin(s, new(ArenaAction.OpenMap, Reason: "Fixture", MapId: map.Id, MapVersion: map.Version, EncounterId: Encounter(s).Id,
            Profiles: [new(A, SpatialTests.Body, [NavigationMode.Walk], "Fixture", PublicPosition: true), new(B, SpatialTests.Body, [NavigationMode.Walk], "Fixture", PublicPosition: true)]));
        Assert.True(opened.IsSuccess, opened.Error); return opened.Value!;
    }

    [Fact]
    public void ExpertRankNowIgnoresCoverWithoutAddingDamage()
    {
        var cover = SpatialTests.Wall() with { BlocksMovement = false, BlocksEffect = false, BlocksVision = false, CoverBonus = 5 };
        var s = Arena(WithCaster(Ready(1000, 10000), x => x with { Masteries = [new(MasteryId, 4, 0)] }), entities: [cover]);
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "strahl"));
        s = Fire(s, 10);
        var shot = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Equal(14, shot.AttackTotal); Assert.True(shot.Hit); Assert.Equal(200, Character(s, B).CurrentHp);
    }

    [Fact]
    public void HazardDuringApproachCannotSilentlyAuthorizeNewLethalCost()
    {
        var hazard = new SpatialEntity("hazard", "Fixture", new(2, 5), new(.5m, 2, 2), false, false, false, Public: true, Source: "Fixture",
            Trigger: new("hazard", "Fixture", Damage: [new(DamageType.Physical, 100)], Known: true));
        var s = Arena(Ready(500), distance: 63, entities: [hazard]);
        var change = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "strahl");
        s = ArenaExecutionTests.Execute(s, change);
        Assert.Equal(4000, Character(s, A).CurrentEnergy); Assert.Equal(400, Character(s, A).CurrentHp);
        Assert.True(Encounter(s).Turn!.MainAvailable); Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Empty(Character(s, A).Resources!.ManifestationOverloads ?? []);
        Assert.Null(Encounter(s).Pending);
    }
}
