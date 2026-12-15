using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CountingRandom : IRandomSource
{
    public int Calls { get; private set; }
    public int NextInclusive(int sides) { Calls++; return sides; }
}

// Test double transacional; a implementação real é exercitada separadamente com PostgreSQL.
public sealed class MemoryStore : ICommandStore
{
    private readonly SemaphoreSlim gate = new(1);
    private readonly Dictionary<(EntityId, CommandId), CommandReceipt> receipts = [];
    public DiagnosticState State { get; private set; } = new(0, new(0), null);
    public List<DiagnosticEvent> Events { get; } = [];
    public bool FailCommit { get; set; }
    public async Task<ICommandTransaction> Begin(CampaignId campaign, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        return new Transaction(this);
    }
    public Task<DiagnosticState> ReadProjection(CampaignId campaign, CancellationToken ct) => Task.FromResult(State);
    private sealed class Transaction(MemoryStore store) : ICommandTransaction
    {
        public DiagnosticState State => store.State;
        public Task<CommandReceipt?> FindReceipt(CommandId id, EntityId actor, CancellationToken ct) =>
            Task.FromResult(store.receipts.GetValueOrDefault((actor, id)));
        public Task Commit(DiagnosticInput input, EntityId actor, string fingerprint, DiagnosticState state, DiagnosticEvent evt, CancellationToken ct)
        {
            if (store.FailCommit) throw new InvalidOperationException("Fixture storage failure");
            store.State = state;
            store.Events.Add(evt);
            store.receipts.Add((actor, input.CommandId), new(fingerprint, Result<DiagnosticState>.Success(state)));
            return Task.CompletedTask;
        }
        public ValueTask DisposeAsync() { store.gate.Release(); return ValueTask.CompletedTask; }
    }
}

public sealed class FoundationTests
{
    private static readonly CampaignId Campaign = new(Guid.NewGuid());
    private static readonly ActorContext Actor = new(new(Guid.NewGuid()), Campaign);
    private static DiagnosticInput Input(long revision = 0, int sides = 20) => new(new(Guid.NewGuid()), Campaign, revision, DiagnosticEngine.Version, sides);

    [Theory]
    [InlineData(-2.5, -3)]
    [InlineData(2.5, 3)]
    [InlineData(-2.49, -2)]
    [InlineData(0, 0)]
    public void F003_RoundAway(decimal value, decimal expected) => Assert.Equal(expected, Numbers.RoundAway(value));

    [Fact]
    public void F004_UnavailableIsNotZero()
    {
        Assert.Equal(0, Numbers.AttributeModifier(new(null)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Numbers.AttributeModifier(new(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Numbers.AttributeModifier(new(-1)));
        Assert.Equal(16, Numbers.AttributeModifier(new(400)));
        Assert.Equal(-10, Numbers.AttributeModifier(new(1)));
    }

    [Fact]
    public void NumericBoundaries()
    {
        Assert.Equal(-3, Numbers.Floor(-2.5m));
        Assert.Equal(-2, Numbers.Ceil(-2.5m));
        Assert.Equal(2, Numbers.Clamp(3, -2, 2));
        Assert.Throws<ArgumentException>(() => Numbers.Clamp(0, 2, 1));
        var max = decimal.MaxValue;
        Assert.Throws<OverflowException>(() => { _ = checked(max * 2); });
    }

    [Fact]
    public async Task F001_ConcurrentDuplicatesReturnOriginalEvenAfterNewCommands()
    {
        var store = new MemoryStore(); var rng = new CountingRandom(); var processor = new CommandProcessor(store, rng);
        var input = Input();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => processor.Execute(input, Actor)));
        Assert.All(results, result => Assert.Equal(1, result.Value!.Revision));
        Assert.Single(store.Events); Assert.Equal(1, rng.Calls);
        await processor.Execute(Input(1), Actor);
        Assert.Equal(1, (await processor.Execute(input, Actor)).Value!.Revision);
        Assert.Equal(2, store.State.Revision);
    }

    [Fact]
    public async Task F002_StaleRevisionAndInvalidInputsDoNotConsumeRandomness()
    {
        var store = new MemoryStore(); var rng = new CountingRandom(); var processor = new CommandProcessor(store, rng);
        Assert.Equal("stale_revision", (await processor.Execute(Input(9), Actor)).Error);
        Assert.Equal("invalid_command", (await processor.Execute(Input(sides: 0), Actor)).Error);
        Assert.Equal("rule_version_mismatch", (await processor.Execute(Input() with { RuleVersion = new("other") }, Actor)).Error);
        Assert.Equal(0, rng.Calls); Assert.Equal(0, store.State.Revision); Assert.Empty(store.Events);
    }

    [Fact]
    public async Task SameRevisionHasExactlyOneWinner()
    {
        var store = new MemoryStore(); var rng = new CountingRandom(); var processor = new CommandProcessor(store, rng);
        var results = await Task.WhenAll(processor.Execute(Input(), Actor), processor.Execute(Input(), Actor));
        Assert.Single(results, r => r.IsSuccess); Assert.Equal(1, rng.Calls);
    }

    [Fact]
    public async Task AlteredIdempotencyKeyAndScopeAreRejected()
    {
        var store = new MemoryStore(); var processor = new CommandProcessor(store, new CountingRandom()); var input = Input();
        await processor.Execute(input, Actor);
        Assert.Equal("idempotency_conflict", (await processor.Execute(input with { Sides = 6 }, Actor)).Error);
        Assert.Equal("not_found", (await processor.Execute(input with { CampaignId = new(Guid.NewGuid()) }, Actor)).Error);
        Assert.Single(store.Events);
    }

    [Fact]
    public async Task FailedCommitDoesNotPublishStateOrEvent()
    {
        var store = new MemoryStore { FailCommit = true }; var processor = new CommandProcessor(store, new CountingRandom());
        await Assert.ThrowsAsync<InvalidOperationException>(() => processor.Execute(Input(), Actor));
        Assert.Equal(0, store.State.Revision); Assert.Empty(store.Events);
    }

    [Fact]
    public void HeadlessSeedAndLargeDiceAreReproducible()
    {
        var a = new SeededRandomSource(42); var b = new SeededRandomSource(42);
        var rolls = Enumerable.Range(0, 1000).Select(_ => a.NextInclusive(2_000_001)).ToArray();
        Assert.Equal(rolls, Enumerable.Range(0, 1000).Select(_ => b.NextInclusive(2_000_001)));
        Assert.All(rolls, value => Assert.InRange(value, 1, 2_000_001));
        Assert.Equal(1, a.NextInclusive(1));
        Assert.InRange(new CryptoRandomSource().NextInclusive(int.MaxValue), 1, int.MaxValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.NextInclusive(0));
    }
}
