using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class VitalPaymentIdentityTests
{
    private const string PolicyId = "strahl-p2b";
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
        PolicyId, "Strahl sintético P2-B", "test-1", EnergyCategory.Strahl, ReferenceCost,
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

    private static CampaignState Campaign(SheetState sheet, Guid characterId, decimal seconds) =>
        new(Guid.NewGuid(), "P2-B vital identity fixture", 0, [],
            [new(characterId, "Strahl QA", "", "", "", false, null, Sheet: sheet)],
            [], [], [], [], [], [], [], Timeline: new(Seconds: seconds));

    [Fact]
    public void IndependentNonlethalPaymentsAtTheSameInstantCreateSeparatelyRecoverableParcels()
    {
        var characterId = Guid.NewGuid();
        var initial = Campaign(Fixture(), characterId, 42);
        var initialTime = initial.Timeline!.Seconds;

        // Synthetic server-authenticated actor context for the pure ResourceEngine overload.
        var actorId = Guid.NewGuid();
        var firstCommandId = Guid.NewGuid();
        var firstIdentity = new VitalPaymentProvenance(initial.Id, actorId, firstCommandId);
        var first = ResourceEngine.Apply(initial, firstCommandId, characterId,
            new(ResourceAction.Pay, PolicyIds: [PolicyId]), firstIdentity);
        Assert.True(first.IsSuccess, first.Error);

        var firstState = first.Value!;
        var firstSheet = firstState.Characters.Single(c => c.Id == characterId).Sheet!;
        var firstParcel = Assert.Single(firstSheet.Resources!.Health!.Parcels!);
        Assert.Equal(firstIdentity.ParcelId(0), firstParcel.Id);
        Assert.Equal(HealthParcelKind.VitalCost, firstParcel.Kind);
        Assert.Equal(ExpectedVitalCost, firstParcel.Applied);
        Assert.Equal(ExpectedVitalCost, firstParcel.Remaining);
        Assert.Equal(1000, SheetRules.HpMaximum(firstSheet));
        Assert.Equal(initialTime, firstParcel.GameTime);
        Assert.Equal(InitialHp - ExpectedVitalCost, firstSheet.CurrentHp);
        Assert.True(firstSheet.CurrentHp > 0, "The first payment must be non-lethal.");
        Assert.Equal(0, firstSheet.CurrentEnergy);
        Assert.Equal(initialTime, firstState.Timeline!.Seconds);

        // This is an explicit GM balance correction between two independent commands.
        var balance = ResourceEngine.Apply(firstState, Guid.NewGuid(), characterId,
            new(ResourceAction.SetBalance, Reason: "GM SetBalance between independent P2-B payments", Balance: InitialEnergy));
        Assert.True(balance.IsSuccess, balance.Error);
        var balancedState = balance.Value!;
        var balancedSheet = balancedState.Characters.Single(c => c.Id == characterId).Sheet!;
        Assert.Equal(InitialEnergy, balancedSheet.CurrentEnergy);
        Assert.Equal(initialTime, balancedState.Timeline!.Seconds);

        var beforeSecond = JsonSerializer.Serialize(balancedState);
        var secondCommandId = Guid.NewGuid();
        Assert.NotEqual(firstCommandId, secondCommandId);
        var secondIdentity = new VitalPaymentProvenance(initial.Id, actorId, secondCommandId);
        var second = ResourceEngine.Apply(balancedState, secondCommandId, characterId,
            new(ResourceAction.Pay, PolicyIds: [PolicyId]), secondIdentity);

        if (!second.IsSuccess)
        {
            // RED assertion retained: independent command provenance must yield a distinct vital parcel.
            Assert.Equal("invalid_health_state", second.Error);
            Assert.Equal(beforeSecond, JsonSerializer.Serialize(balancedState));
        }
        else
        {
            var secondState = second.Value!;
            var secondSheet = secondState.Characters.Single(c => c.Id == characterId).Sheet!;
            var parcels = secondSheet.Resources!.Health!.Parcels!;
            Assert.Equal(2, parcels.Length);
            Assert.Equal(secondIdentity.ParcelId(0), parcels.Single(p => p.Id != firstParcel.Id).Id);
            Assert.Equal(2, parcels.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.All(parcels, p =>
            {
                Assert.Equal(HealthParcelKind.VitalCost, p.Kind);
                Assert.Equal(ExpectedVitalCost, p.Applied);
                Assert.Equal(ExpectedVitalCost, p.Remaining);
                Assert.Equal(initialTime, p.GameTime);
            });
            Assert.Equal(InitialHp - 2 * ExpectedVitalCost, secondSheet.CurrentHp);
            Assert.True(secondSheet.CurrentHp > 0, "The second payment must also be non-lethal.");
            Assert.Equal(0, secondSheet.CurrentEnergy);
            Assert.Equal(initialTime, secondState.Timeline!.Seconds);

            // Healing one payment must not consume the other payment's parcel.
            var selectiveHeal = ResourceEngine.Apply(secondState, Guid.NewGuid(), characterId,
                new(ResourceAction.Health,
                    Health: new(HealthAction.Heal, Amount: ExpectedVitalCost, Method: HealingMethod.Cure,
                        ParcelIds: [firstParcel.Id]),
                    Reason: "P2-B selective recovery of only the first payment"));
            Assert.True(selectiveHeal.IsSuccess, selectiveHeal.Error);
            var healedSheet = selectiveHeal.Value!.Characters.Single(c => c.Id == characterId).Sheet!;
            var healedParcels = healedSheet.Resources!.Health!.Parcels!;
            Assert.Equal(0, healedParcels.Single(p => p.Id == firstParcel.Id).Remaining);
            Assert.Equal(ExpectedVitalCost, healedParcels.Single(p => p.Id != firstParcel.Id).Remaining);
            Assert.Equal(InitialHp - ExpectedVitalCost, healedSheet.CurrentHp);
            Assert.Equal(initialTime, selectiveHeal.Value.Timeline!.Seconds);
        }

        Assert.True(second.IsSuccess,
            $"Expected the second independent non-lethal payment to succeed with a distinct parcel; actual error: {second.Error}");
    }

    [PostgresFact]
    public async Task PostgresVitalPaymentsAreAtomicRetryableAndSelectivelyRecoverable()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB");
        Assert.False(string.IsNullOrWhiteSpace(connectionString), "DUALIDADE_TEST_DB must target the disposable UTF8 QA database.");

        await using var db = NpgsqlDataSource.Create(connectionString!);
        await new PostgresStore(db).Migrate();

        var user = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"p2b-{Guid.NewGuid():N}@dualidade.test", "P2-B QA", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(user.Id, Guid.NewGuid(), "P2-B vital payment identity", default);

        async Task<CampaignState> Read()
        {
            await using var tx = await store.Begin(campaign, default);
            return tx.State;
        }

        async Task<CampaignAck> Setup(CampaignAction action, Guid? target = null,
            SheetChange? sheet = null, ResourceChange? resources = null)
        {
            var current = await Read();
            var result = await service.Execute(campaign, user,
                new(Guid.NewGuid(), current.Revision, action, Name: "P2-B QA fixture",
                    TargetId: target, SheetChange: sheet, ResourceChange: resources));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }

        async Task<(long Events, long Receipts, long Outbox)> Counts(Guid commandId)
        {
            await using var command = db.CreateCommand("""
                SELECT
                    (SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2),
                    (SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2),
                    (SELECT count(*) FROM campaign_outbox o
                        JOIN campaign_events e ON e.event_id=o.event_id
                        WHERE e.campaign_id=$1 AND e.command_id=$2)
                """);
            command.Parameters.AddWithValue(campaign);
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

        var ready = await Read();
        Assert.Equal(CampaignRole.GameMaster, ready.Members.Single(m => m.UserId == user.Id).Role);
        var readySheet = ready.Characters.Single(c => c.Id == characterId).Sheet!;
        Assert.Equal(1000, SheetRules.HpMaximum(readySheet));
        Assert.Equal(InitialHp, readySheet.CurrentHp);
        Assert.Equal(InitialEnergy, readySheet.CurrentEnergy);
        Assert.Equal(0, ready.Timeline?.Seconds ?? 0);

        // First prove PostgreSQL all-or-none: force the outbox insert to fail after the command
        // has prepared its state/event/receipt, then retry the exact same CommandId after rollback.
        var beforeFirst = await Read();
        var beforeFirstJson = JsonSerializer.Serialize(beforeFirst);
        var firstCommand = new CampaignCommand(Guid.NewGuid(), beforeFirst.Revision,
            CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Pay, PolicyIds: [PolicyId]));
        var constraint = $"fixture_p2b_reject_{Guid.NewGuid():N}";
        await using (var sabotage = db.CreateCommand(
            $"ALTER TABLE campaign_outbox ADD CONSTRAINT {constraint} CHECK (false) NOT VALID"))
            await sabotage.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, user, firstCommand));
            Assert.Equal(beforeFirstJson, JsonSerializer.Serialize(await Read()));
            Assert.Equal((0L, 0L, 0L), await Counts(firstCommand.CommandId));
        }
        finally
        {
            await using var remove = db.CreateCommand(
                $"ALTER TABLE campaign_outbox DROP CONSTRAINT IF EXISTS {constraint}");
            await remove.ExecuteNonQueryAsync();
        }

        var firstPreview = await service.PreviewResources(campaign, user, firstCommand);
        Assert.True(firstPreview.IsSuccess, firstPreview.Error);
        var firstParcelId = new VitalPaymentProvenance(campaign, user.Id, firstCommand.CommandId).ParcelId(0);
        Assert.Contains(firstParcelId, JsonSerializer.Serialize(firstPreview.Value));

        var first = await service.Execute(campaign, user, firstCommand);
        Assert.True(first.IsSuccess, first.Error);
        var firstRetry = await service.Execute(campaign, user, firstCommand);
        Assert.True(firstRetry.IsSuccess, firstRetry.Error);
        Assert.Equal(first.Value, firstRetry.Value);
        Assert.Equal((1L, 1L, 1L), await Counts(firstCommand.CommandId));

        var firstState = await Read();
        var firstSheet = firstState.Characters.Single(c => c.Id == characterId).Sheet!;
        var firstParcel = Assert.Single(firstSheet.Resources!.Health!.Parcels!);
        Assert.Equal(firstParcelId, firstParcel.Id);
        Assert.Equal(HealthParcelKind.VitalCost, firstParcel.Kind);
        Assert.Equal(ExpectedVitalCost, firstParcel.Applied);
        Assert.Equal(ExpectedVitalCost, firstParcel.Remaining);
        Assert.Equal(0, firstParcel.GameTime);
        Assert.Equal(InitialHp - ExpectedVitalCost, firstSheet.CurrentHp);
        Assert.True(firstSheet.CurrentHp > 0);
        Assert.Equal(0, firstSheet.CurrentEnergy);
        Assert.Equal(0, firstState.Timeline?.Seconds ?? 0);

        // SetBalance is a GM-only command. The campaign creator is the GM; no clock action is used.
        var beforeBalance = await Read();
        var setBalanceCommand = new CampaignCommand(Guid.NewGuid(), beforeBalance.Revision,
            CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.SetBalance, Balance: InitialEnergy,
                Reason: "GM SetBalance between independent P2-B vital payments"));
        var setBalance = await service.Execute(campaign, user, setBalanceCommand);
        Assert.True(setBalance.IsSuccess, setBalance.Error);
        var balanced = await Read();
        Assert.Equal(InitialEnergy, balanced.Characters.Single(c => c.Id == characterId).Sheet!.CurrentEnergy);
        Assert.Equal(0, balanced.Timeline?.Seconds ?? 0);

        var beforeSecond = await Read();
        var beforeSecondJson = JsonSerializer.Serialize(beforeSecond);
        var secondCommand = new CampaignCommand(Guid.NewGuid(), beforeSecond.Revision,
            CampaignAction.Resources, TargetId: characterId,
            ResourceChange: new(ResourceAction.Pay, PolicyIds: [PolicyId]));
        Assert.NotEqual(firstCommand.CommandId, secondCommand.CommandId);

        var secondPreview = await service.PreviewResources(campaign, user, secondCommand);
        Assert.True(secondPreview.IsSuccess, secondPreview.Error);
        var secondParcelId = new VitalPaymentProvenance(campaign, user.Id, secondCommand.CommandId).ParcelId(0);
        Assert.Contains(secondParcelId, JsonSerializer.Serialize(secondPreview.Value));

        var second = await service.Execute(campaign, user, secondCommand);
        if (!second.IsSuccess)
        {
            // A failure here must remain atomic; the fix must prevent the former cross-command collision.
            Assert.Equal("invalid_health_state", second.Error);
            Assert.Equal(beforeSecondJson, JsonSerializer.Serialize(await Read()));
            Assert.Equal((0L, 0L, 0L), await Counts(secondCommand.CommandId));

            // A rejected command has no receipt; retry remains a rejection and cannot partially mutate.
            var rejectedRetry = await service.Execute(campaign, user, secondCommand);
            Assert.False(rejectedRetry.IsSuccess);
            Assert.Equal("invalid_health_state", rejectedRetry.Error);
            Assert.Equal(beforeSecondJson, JsonSerializer.Serialize(await Read()));
            Assert.Equal((0L, 0L, 0L), await Counts(secondCommand.CommandId));
        }
        else
        {
            var secondState = await Read();
            var secondSheet = secondState.Characters.Single(c => c.Id == characterId).Sheet!;
            var parcels = secondSheet.Resources!.Health!.Parcels!;
            Assert.Equal(2, parcels.Length);
            Assert.Equal(secondParcelId, parcels.Single(p => p.Id != firstParcel.Id).Id);
            Assert.Equal(2, parcels.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
            Assert.All(parcels, p =>
            {
                Assert.Equal(HealthParcelKind.VitalCost, p.Kind);
                Assert.Equal(ExpectedVitalCost, p.Applied);
                Assert.Equal(ExpectedVitalCost, p.Remaining);
                Assert.Equal(0, p.GameTime);
            });
            Assert.Equal(InitialHp - 2 * ExpectedVitalCost, secondSheet.CurrentHp);
            Assert.True(secondSheet.CurrentHp > 0);
            Assert.Equal(0, secondSheet.CurrentEnergy);
            Assert.Equal(0, secondState.Timeline?.Seconds ?? 0);

            var secondRetry = await service.Execute(campaign, user, secondCommand);
            Assert.True(secondRetry.IsSuccess, secondRetry.Error);
            Assert.Equal(second.Value, secondRetry.Value);
            Assert.Equal((1L, 1L, 1L), await Counts(secondCommand.CommandId));

            var selectiveHeal = new CampaignCommand(Guid.NewGuid(), secondState.Revision,
                CampaignAction.Resources, TargetId: characterId,
                ResourceChange: new(ResourceAction.Health,
                    Health: new(HealthAction.Heal, Amount: ExpectedVitalCost, Method: HealingMethod.Cure,
                        ParcelIds: [firstParcel.Id]),
                    Reason: "P2-B selective recovery of only the first payment"));
            var healed = await service.Execute(campaign, user, selectiveHeal);
            Assert.True(healed.IsSuccess, healed.Error);
            var healedState = await Read();
            var healedSheet = healedState.Characters.Single(c => c.Id == characterId).Sheet!;
            var healedParcels = healedSheet.Resources!.Health!.Parcels!;
            Assert.Equal(0, healedParcels.Single(p => p.Id == firstParcel.Id).Remaining);
            Assert.Equal(ExpectedVitalCost, healedParcels.Single(p => p.Id != firstParcel.Id).Remaining);
            Assert.Equal(InitialHp - ExpectedVitalCost, healedSheet.CurrentHp);
            Assert.Equal(0, healedState.Timeline?.Seconds ?? 0);
        }

        Assert.True(second.IsSuccess,
            $"Expected the second independent non-lethal PostgreSQL payment to commit with a distinct parcel; actual error: {second.Error}");
    }
}
