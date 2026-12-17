using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Npgsql;

namespace Dualidade.Tests;

public sealed partial class ManifestationTransactionTests
{
    private static string CommandHash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void TimedEffectWithoutLinkPreservesPreL01Serialization()
    {
        var effect = new TimedResourceEffect("legacy", Guid.NewGuid(), TimedEffectKind.Maintenance, 20, 5, 5,
            "upkeep", Source: "Fixture");
        // Forma exata e ordem das propriedades do registro no commit anterior a L01.
        var legacy = JsonSerializer.Serialize(new
        {
            effect.Id,
            effect.CharacterId,
            effect.Kind,
            effect.ExpiresAt,
            effect.NextMaintenanceAt,
            effect.IntervalSeconds,
            effect.PolicyId,
            effect.ModifierId,
            effect.Dangerous,
            effect.Source,
            effect.PinnedPolicy,
            effect.PropertyId
        });
        Assert.Equal(legacy, JsonSerializer.Serialize(effect));
        Assert.Equal(effect, JsonSerializer.Deserialize<TimedResourceEffect>(legacy));
        var linked = effect with { ManifestationInstanceId = "instance" };
        Assert.Contains("\"ManifestationInstanceId\":\"instance\"", JsonSerializer.Serialize(linked));
        Assert.Equal(linked, JsonSerializer.Deserialize<TimedResourceEffect>(JsonSerializer.Serialize(linked)));
    }

    [PostgresFact]
    public async Task TimedEffectReceiptReplaysBothHistoricalShapesWithoutReapplying()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var effect = new TimedResourceEffect("legacy-upkeep", f.Caster, TimedEffectKind.Maintenance, 20, 5, 5,
            "upkeep", Source: "Fixture");
        var initial = await f.Read();
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Resources, TargetId: f.Caster,
            ResourceChange: new(ResourceAction.RegisterTimedEffect, Effect: effect, Reason: "Fixture"));
        var executed = await f.Service.Execute(f.Campaign, f.Master, input);
        Assert.True(executed.IsSuccess, executed.Error);
        var canonical = JsonSerializer.Serialize(input);
        Assert.DoesNotContain("ManifestationInstanceId", canonical);
        // Reproduzir a forma intermediária, com um único campo nulo adicional no efeito.
        var effectJson = JsonSerializer.Serialize(effect);
        var transitional = canonical.Replace(effectJson, effectJson[..^1] + ",\"ManifestationInstanceId\":null}", StringComparison.Ordinal);
        Assert.NotEqual(canonical, transitional);
        var before = Snapshot(await f.Read());
        await using (var tx = await f.Store.Begin(f.Campaign, default))
        {
            var receipt = await tx.FindReceipt(f.Master.Id, input.CommandId, default);
            Assert.NotNull(receipt);
            Assert.Equal(CommandHash(canonical), receipt.Fingerprint);
        }
        foreach (var json in new[] { canonical, transitional })
        {
            // Apenas a fixture descartável simula recibos das duas versões históricas.
            await using (var update = db.CreateCommand("UPDATE campaign_receipts SET receipt=jsonb_set(receipt,'{Fingerprint}',to_jsonb($1::text)) WHERE campaign_id=$2 AND actor_id=$3 AND command_id=$4"))
            {
                update.Parameters.AddWithValue(CommandHash(json));
                update.Parameters.AddWithValue(f.Campaign);
                update.Parameters.AddWithValue(f.Master.Id);
                update.Parameters.AddWithValue(input.CommandId);
                Assert.Equal(1, await update.ExecuteNonQueryAsync());
            }
            var replay = await f.Service.Execute(f.Campaign, f.Master, input);
            Assert.True(replay.IsSuccess, replay.Error);
            Assert.Equal(executed.Value, replay.Value);
            var altered = input with { ResourceChange = input.ResourceChange! with { Effect = effect with { ExpiresAt = 21 } } };
            Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master, altered)).Error);
            var forged = input with { ResourceChange = input.ResourceChange! with { Effect = effect with { ManifestationInstanceId = "forged" } } };
            Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master, forged)).Error);
            Assert.Equal(before, Snapshot(await f.Read()));
            await f.AssertRecords(input.CommandId, 1);
        }
    }
}
