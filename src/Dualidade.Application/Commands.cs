using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Construído pelo servidor, jamais desserializado do corpo do cliente.
public sealed record ActorContext(EntityId Id, CampaignId AllowedCampaign);
public sealed record CommandReceipt(string Fingerprint, Result<DiagnosticState> Result);
public interface ICommandTransaction : IAsyncDisposable
{
    DiagnosticState State { get; }
    Task<CommandReceipt?> FindReceipt(CommandId id, EntityId actor, CancellationToken ct);
    Task Commit(DiagnosticInput input, EntityId actor, string fingerprint,
        DiagnosticState state, DiagnosticEvent evt, CancellationToken ct);
}
public interface ICommandStore
{
    Task<ICommandTransaction> Begin(CampaignId campaign, CancellationToken ct);
    Task<DiagnosticState> ReadProjection(CampaignId campaign, CancellationToken ct);
}

public sealed class CommandProcessor(ICommandStore store, IRandomSource rng)
{
    public async Task<Result<DiagnosticState>> Execute(DiagnosticInput input, ActorContext actor, CancellationToken ct = default)
    {
        if (actor.Id.Value == Guid.Empty || input.CampaignId != actor.AllowedCampaign)
            return Result<DiagnosticState>.Fail("not_found");
        await using var tx = await store.Begin(input.CampaignId, ct);
        var fingerprint = System.Text.Json.JsonSerializer.Serialize(input);
        var receipt = await tx.FindReceipt(input.CommandId, actor.Id, ct);
        if (receipt is not null)
            return receipt.Fingerprint == fingerprint ? receipt.Result : Result<DiagnosticState>.Fail("idempotency_conflict");
        var result = DiagnosticEngine.Execute(tx.State, input, rng);
        if (!result.IsSuccess) return Result<DiagnosticState>.Fail(result.Error!);
        var outcome = result.Value!;
        var evt = new DiagnosticEvent(new(Guid.NewGuid()), input.CampaignId, outcome.State.Revision,
            input.CommandId, actor.Id, input.RuleVersion, outcome.State.Time, outcome.Roll);
        await tx.Commit(input, actor.Id, fingerprint, outcome.State, evt, ct);
        return Result<DiagnosticState>.Success(outcome.State);
    }
}
