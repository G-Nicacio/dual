using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Dualidade.Api;

[Authorize]
public sealed class CampaignHub(ProjectionDelivery delivery) : Hub
{
    public Task Subscribe(Guid campaignId) => delivery.Subscribe(Context.ConnectionId, Context.User!, campaignId, Context.Abort, Context.ConnectionAborted);
    public Task SubscribeStream(Guid campaignId) => delivery.Subscribe(Context.ConnectionId, Context.User!, campaignId, Context.Abort, Context.ConnectionAborted, true);
    public override Task OnDisconnectedAsync(Exception? exception) { delivery.Remove(Context.ConnectionId); return base.OnDisconnectedAsync(exception); }
}
public sealed class ProjectionDelivery(CampaignStore store, AccountStore accounts, IHubContext<CampaignHub> hub) : BackgroundService
{
    private sealed class Subscription(Guid actor, string session, Guid campaign, Action abort, bool sequenced)
    {
        public Guid Actor { get; } = actor;
        public string Session { get; } = session;
        public Guid Campaign { get; } = campaign;
        public Action Abort { get; } = abort;
        public string? Last { get; set; }
        public ProjectionStream? Stream { get; } = sequenced ? new(Guid.NewGuid().ToString("N")) : null;
        public SemaphoreSlim Gate { get; } = new(1);
    }
    private readonly ConcurrentDictionary<string, Subscription> subscriptions = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public async Task Subscribe(string connection, ClaimsPrincipal principal, Guid campaign, Action abort, CancellationToken ct, bool sequenced = false)
    {
        var actor = SessionIdentity.User(principal);
        var subscription = new Subscription(actor.Id, principal.FindFirstValue(SessionIdentity.SessionClaim)!, campaign, abort, sequenced);
        var available = await Emit(connection, subscription, ct);
        if (!available) throw new HubException("not_found");
        subscriptions[connection] = subscription;
        // Revalida após registrar: revogação entre primeira leitura e registro não deixa uma assinatura antiga.
        await Emit(connection, subscription, ct);
    }
    public void Remove(string connection) => subscriptions.TryRemove(connection, out _);
    public void EndSession(string session)
    {
        foreach (var (connection, subscription) in subscriptions.Where(kv => kv.Value.Session == session))
        { Remove(connection); subscription.Abort(); }
    }
    private async Task<bool> Emit(string connection, Subscription subscription, CancellationToken ct)
    {
        await subscription.Gate.WaitAsync(ct);
        try
        {
            return await store.WithProjection(subscription.Campaign, subscription.Actor, async projection =>
            {
                if (projection is null || await accounts.Session(subscription.Session, ct) is null)
                {
                    Remove(connection);
                    if (subscription.Last is not null) await hub.Clients.Client(connection).SendAsync("AccessRevoked", cancellationToken: ct);
                    return false;
                }
                var json = JsonSerializer.Serialize(projection, Json);
                if (json != subscription.Last)
                {
                    using var deliveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    deliveryTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                    if (subscription.Stream is { } stream)
                    {
                        if (stream.Next(projection) is { } packet) await hub.Clients.Client(connection).SendAsync("SessionProjection", packet, deliveryTimeout.Token);
                    }
                    else await hub.Clients.Client(connection).SendAsync("Projection", projection, deliveryTimeout.Token);
                    subscription.Last = json;
                }
                return true;
            }, ct);
        }
        finally { subscription.Gate.Release(); }
    }
    public async Task Publish(Guid campaign, CancellationToken ct)
    {
        long revision;
        await using (var tx = await store.Begin(campaign, ct)) revision = tx.State.Revision;
        foreach (var (connection, subscription) in subscriptions.Where(s => s.Value.Campaign == campaign).ToArray())
        {
            try { await Emit(connection, subscription, ct); }
            catch (Exception) when (!ct.IsCancellationRequested) { Remove(connection); subscription.Abort(); }
        }
        await store.Acknowledge(campaign, revision, ct);
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try { foreach (var campaign in await store.Pending(stoppingToken)) await Publish(campaign, stoppingToken); }
                catch (Exception) when (!stoppingToken.IsCancellationRequested) { /* durable outbox retries; no private payload in logs */ }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
