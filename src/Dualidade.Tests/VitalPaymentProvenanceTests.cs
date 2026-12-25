using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class VitalPaymentProvenanceTests
{
    private const string PolicyId = "strahl-provenance";
    private const decimal InitialHp = 500;
    private const decimal InitialEnergy = 4900;
    private const decimal EnergyStock = 100000;
    private const decimal ReferenceCost = 5000;
    private const decimal ExpectedVitalCost = 20;

    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    private static EnergyPolicy Policy() => new(
        PolicyId, "Strahl sintético de proveniência", "test-1", EnergyCategory.Strahl, ReferenceCost,
        KnownToController: true, SurchargeApplies: false, IgnoreLimit: true,
        VitalPayment: true, Source: "P2-B QA fixture");

    private static SheetState Fixture()
    {
        var sheet = SheetRules.Create() with
        {
            Level = 1,
            Experience = SheetRules.ExperienceToReach(1),
            Secrets = new(EnergyStock: EnergyStock),
            CurrentEnergy = InitialEnergy,
            CurrentHp = InitialHp
        };
        sheet = sheet with
        {
            Attributes = sheet.Attributes.Select(a => a with
            {
                NaturalValue = a.Kind == AttributeKind.Constitution ? 320 : 10,
                NaturalBudgetCost = 0
            }).ToArray()
        };
        return sheet with
        {
            Resources = new ResourceState(
                VitalPaymentEligible: true,
                Policies: [Policy()],
                Health: HealthRules.Initialize(sheet),
                ControlLevel: 4)
        };
    }

    [Fact]
    public void VitalParcelIdentityIsOpaqueStableAndOrdinalScoped()
    {
        var campaignId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var commandId = Guid.NewGuid();
        var identity = new VitalPaymentProvenance(campaignId, actorId, commandId);

        var first = identity.ParcelId(0);
        var second = identity.ParcelId(1);
        var third = identity.ParcelId(2);

        Assert.StartsWith("vital-", first, StringComparison.Ordinal);
        Assert.EndsWith("-0", first, StringComparison.Ordinal);
        Assert.EndsWith("-1", second, StringComparison.Ordinal);
        Assert.EndsWith("-2", third, StringComparison.Ordinal);
        Assert.Equal(first, identity.ParcelId(0));
        Assert.Equal(second, identity.ParcelId(1));
        Assert.Equal(3, new[] { first, second, third }.Distinct(StringComparer.Ordinal).Count());

        Assert.NotEqual(first, new VitalPaymentProvenance(campaignId, Guid.NewGuid(), commandId).ParcelId(0));
        Assert.NotEqual(first, new VitalPaymentProvenance(Guid.NewGuid(), actorId, commandId).ParcelId(0));
        Assert.NotEqual(first, new VitalPaymentProvenance(campaignId, actorId, Guid.NewGuid()).ParcelId(0));

        Assert.False(first.Contains(campaignId.ToString("N"), StringComparison.OrdinalIgnoreCase));
        Assert.False(first.Contains(actorId.ToString("N"), StringComparison.OrdinalIgnoreCase));
        Assert.False(first.Contains(commandId.ToString("N"), StringComparison.OrdinalIgnoreCase));
    }

    [PostgresFact]
    public async Task SameCommandIdFromGameMasterAndControllerUsesIndependentVitalParcelsReceiptsAndSelectiveHealing()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB");
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "DUALIDADE_TEST_DB must target the disposable UTF8 QA database.");

        await using var db = NpgsqlDataSource.Create(connectionString!);
        await new PostgresStore(db).Migrate();

        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision(
            $"p2b-gm-{Guid.NewGuid():N}@dualidade.test", "P2-B GM", "fixture_password_only_42!");
        var controller = await accounts.Provision(
            $"p2b-controller-{Guid.NewGuid():N}@dualidade.test", "P2-B controller", "fixture_password_only_42!");

        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "P2-B actor-scoped vital identity", default);

        async Task<CampaignState> Read()
        {
            await using var tx = await store.Begin(campaign, default);
            return tx.State;
        }

        async Task<CampaignAck> Setup(CampaignAction action, Guid? target = null,
            SheetChange? sheet = null, ResourceChange? resources = null)
        {
            var current = await Read();
            var result = await service.Execute(campaign, gm,
                new(Guid.NewGuid(), current.Revision, action, Name: "P2-B provenance fixture",
                    TargetId: target, SheetChange: sheet, ResourceChange: resources));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }

        async Task<(long Events, long Receipts, long Outbox)> Counts(Guid actorId, Guid commandId)
        {
            await using var command = db.CreateCommand("""
                SELECT
                    (SELECT count(*) FROM campaign_events
                        WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3),
                    (SELECT count(*) FROM campaign_receipts
                        WHERE campaign_id=$1 AND actor_id=$2 AND command_id=$3),
                    (SELECT count(*) FROM campaign_outbox o
                        JOIN campaign_events e ON e.event_id=o.event_id
                        WHERE e.campaign_id=$1 AND e.actor_id=$2 AND e.command_id=$3)
                """);
            command.Parameters.AddWithValue(campaign);
            command.Parameters.AddWithValue(actorId);
            command.Parameters.AddWithValue(commandId);
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
        }

        var characterId = (await Setup(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Setup(CampaignAction.ChangeSheet, characterId, new(SheetAction.Initialize));

        var attributes = SheetRules.Create().Attributes.Select(a => a with
        {
            NaturalValue = a.Kind == AttributeKind.Constitution ? 320 : 10,
            NaturalBudgetCost = 0
        }).ToArray();
        await Setup(CampaignAction.ChangeSheet, characterId,
            new(SheetAction.Configure, Secrets: new(EnergyStock: EnergyStock),
                Attributes: attributes, Reason: "P2-B QA fixture"));
        await Setup(CampaignAction.ChangeSheet, characterId,
            new(SheetAction.SetResourceSnapshot, CurrentHp: InitialHp,
                CurrentEnergy: InitialEnergy, Reason: "P2-B QA fixture"));
        await Setup(CampaignAction.Resources, characterId,
            resources: new(ResourceAction.Initialize,
                Configuration: new(ControlLevel: 4, VitalPaymentEligible: true, Policies: [Policy()]),
                Reason: "P2-B QA fixture"));

        var inviteState = await Read();
        var invite = await service.Execute(campaign, gm,
            new(Guid.NewGuid(), inviteState.Revision, CampaignAction.CreateInvite, Email: controller.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        Assert.False(string.IsNullOrWhiteSpace(invite.Value!.ProtectedInviteCode));

        var acceptState = await Read();
        var accepted = await service.Execute(campaign, controller,
            new(Guid.NewGuid(), acceptState.Revision, CampaignAction.AcceptInvite,
                InviteCode: invite.Value!.ProtectedInviteCode));
        Assert.True(accepted.IsSuccess, accepted.Error);

        var assignState = await Read();
        var assigned = await service.Execute(campaign, gm,
            new(Guid.NewGuid(), assignState.Revision, CampaignAction.AssignCharacter,
                TargetId: characterId, UserId: controller.Id));
        Assert.True(assigned.IsSuccess, assigned.Error);

        var ready = await Read();
        Assert.Contains(ready.Members, member => member.UserId == controller.Id && member.Role == CampaignRole.Player);
        Assert.Contains(ready.Access, access => access.CharacterId == characterId
            && access.UserId == controller.Id && access.Control);
        Assert.Equal(0, ready.Timeline?.Seconds ?? 0);

        // The GM's preview and execution use the same campaign/actor/command provenance.
        var sharedCommandId = Guid.NewGuid();
        var beforeFirst = await Read();
        var gmCommand = new CampaignCommand(sharedCommandId, beforeFirst.Revision,
            CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Pay, PolicyIds: [PolicyId]));
        var gmPreview = await service.PreviewResources(campaign, gm, gmCommand);
        Assert.True(gmPreview.IsSuccess, gmPreview.Error);
        var gmParcelId = new VitalPaymentProvenance(campaign, gm.Id, sharedCommandId).ParcelId(0);
        Assert.Contains(gmParcelId, JsonSerializer.Serialize(gmPreview.Value));

        var gmPayment = await service.Execute(campaign, gm, gmCommand);
        Assert.True(gmPayment.IsSuccess, gmPayment.Error);
        var gmRetry = await service.Execute(campaign, gm, gmCommand);
        Assert.True(gmRetry.IsSuccess, gmRetry.Error);
        Assert.Equal(gmPayment.Value, gmRetry.Value);
        Assert.Equal((1L, 1L, 1L), await Counts(gm.Id, sharedCommandId));

        var afterGm = await Read();
        var gmSheet = afterGm.Characters.Single(c => c.Id == characterId).Sheet!;
        var gmParcel = Assert.Single(gmSheet.Resources!.Health!.Parcels!);
        Assert.Equal(gmParcelId, gmParcel.Id);
        Assert.Equal(HealthParcelKind.VitalCost, gmParcel.Kind);
        Assert.Equal(ExpectedVitalCost, gmParcel.Applied);
        Assert.Equal(ExpectedVitalCost, gmParcel.Remaining);
        Assert.Equal(InitialHp - ExpectedVitalCost, gmSheet.CurrentHp);
        Assert.True(gmSheet.CurrentHp > 0);
        Assert.Equal(0, gmSheet.CurrentEnergy);
        Assert.Equal(0, afterGm.Timeline?.Seconds ?? 0);

        // A GM SetBalance is a legitimate intervening command; the controller then reuses the
        // same CommandId at the same game time. The receipt namespace remains actor-scoped.
        var beforeBalance = await Read();
        var setBalance = await service.Execute(campaign, gm,
            new(Guid.NewGuid(), beforeBalance.Revision, CampaignAction.Resources, TargetId: characterId,
                ResourceChange: new(ResourceAction.SetBalance, Balance: InitialEnergy,
                    Reason: "P2-B GM SetBalance between actor-scoped payments")));
        Assert.True(setBalance.IsSuccess, setBalance.Error);

        var beforeController = await Read();
        var controllerCharacter = beforeController.Characters.Single(c => c.Id == characterId);
        var controllerCommand = new CampaignCommand(sharedCommandId, controllerCharacter.Revision,
            CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Pay, PolicyIds: [PolicyId]));
        var controllerPreview = await service.PreviewResources(campaign, controller, controllerCommand);
        Assert.True(controllerPreview.IsSuccess, controllerPreview.Error);
        var controllerParcelId = new VitalPaymentProvenance(campaign, controller.Id, sharedCommandId).ParcelId(0);
        Assert.NotEqual(gmParcelId, controllerParcelId);

        var controllerPayment = await service.Execute(campaign, controller, controllerCommand);
        Assert.True(controllerPayment.IsSuccess, controllerPayment.Error);
        var controllerRetry = await service.Execute(campaign, controller, controllerCommand);
        Assert.True(controllerRetry.IsSuccess, controllerRetry.Error);
        Assert.Equal(controllerPayment.Value, controllerRetry.Value);
        Assert.Equal((1L, 1L, 1L), await Counts(controller.Id, sharedCommandId));

        var afterController = await Read();
        var paidSheet = afterController.Characters.Single(c => c.Id == characterId).Sheet!;
        var parcels = paidSheet.Resources!.Health!.Parcels!;
        Assert.Equal(2, parcels.Length);
        Assert.Equal(2, parcels.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(gmParcelId, parcels.Single(p => p.Id == gmParcelId).Id);
        Assert.Equal(controllerParcelId, parcels.Single(p => p.Id == controllerParcelId).Id);
        Assert.All(parcels, parcel =>
        {
            Assert.Equal(HealthParcelKind.VitalCost, parcel.Kind);
            Assert.Equal(ExpectedVitalCost, parcel.Applied);
            Assert.Equal(ExpectedVitalCost, parcel.Remaining);
            Assert.Equal(0, parcel.GameTime);
        });
        Assert.Equal(InitialHp - 2 * ExpectedVitalCost, paidSheet.CurrentHp);
        Assert.True(paidSheet.CurrentHp > 0);
        Assert.Equal(0, paidSheet.CurrentEnergy);
        Assert.Equal(0, afterController.Timeline?.Seconds ?? 0);

        // Healing the GM parcel must leave the controller's same-CommandId parcel untouched.
        var beforeHeal = await Read();
        var heal = await service.Execute(campaign, gm,
            new(Guid.NewGuid(), beforeHeal.Revision, CampaignAction.Resources, TargetId: characterId,
                ResourceChange: new(ResourceAction.Health,
                    Health: new(HealthAction.Heal, Amount: ExpectedVitalCost, Method: HealingMethod.Cure,
                        ParcelIds: [gmParcelId]),
                    Reason: "P2-B selective healing of GM-owned command parcel")));
        Assert.True(heal.IsSuccess, heal.Error);

        var healed = await Read();
        var healedSheet = healed.Characters.Single(c => c.Id == characterId).Sheet!;
        var healedParcels = healedSheet.Resources!.Health!.Parcels!;
        Assert.Equal(0, healedParcels.Single(p => p.Id == gmParcelId).Remaining);
        Assert.Equal(ExpectedVitalCost, healedParcels.Single(p => p.Id == controllerParcelId).Remaining);
        Assert.Equal(InitialHp - ExpectedVitalCost, healedSheet.CurrentHp);
        Assert.Equal(0, healed.Timeline?.Seconds ?? 0);
        Assert.Equal((1L, 1L, 1L), await Counts(gm.Id, sharedCommandId));
        Assert.Equal((1L, 1L, 1L), await Counts(controller.Id, sharedCommandId));
    }
}
