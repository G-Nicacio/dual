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
public sealed class ProjectionDelivery(CampaignStore store, AccountStore accounts, IHubContext<CampaignHub> hub, ILogger<ProjectionDelivery> logger) : BackgroundService
{
    // Quem não recebe nesse prazo é desconectado e volta pela reconexão, com uma visão nova.
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);
    // Quem enviou o comando espera pouco pelos outros; a entrega continua sem essa pessoa.
    public static readonly TimeSpan CommandGrace = TimeSpan.FromSeconds(1);
    private sealed class Subscription(Guid actor, string session, Guid campaign, Action abort, bool sequenced)
    {
        public Guid Actor { get; } = actor;
        public string Session { get; } = session;
        public Guid Campaign { get; } = campaign;
        public Action Abort { get; } = abort;
        public string? Last { get; set; }
        public bool Closed { get; set; }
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
    public void Remove(string connection)
    {
        if (subscriptions.TryRemove(connection, out var subscription)) subscription.Closed = true;
    }
    public void EndSession(string session)
    {
        foreach (var (connection, subscription) in subscriptions.Where(kv => kv.Value.Session == session))
        { Remove(connection); subscription.Abort(); }
    }
    // A visão e a sessão são lidas dentro do Gate da conexão, logo antes do envio. Dois envios para a
    // mesma conexão nunca se invertem, e o commit de uma revogação sempre gera um AccessRevoked posterior.
    private async Task<bool> Emit(string connection, Subscription subscription, CancellationToken ct)
    {
        await subscription.Gate.WaitAsync(ct);
        try
        {
            if (subscription.Closed) return false;
            var projection = await store.Project(subscription.Campaign, subscription.Actor, ct);
            using var sending = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (projection is null || await accounts.Session(subscription.Session, ct) is null)
            {
                Remove(connection); subscription.Closed = true;
                sending.CancelAfter(SendTimeout);
                if (subscription.Last is not null) await hub.Clients.Client(connection).SendAsync("AccessRevoked", cancellationToken: sending.Token);
                return false;
            }
            var json = JsonSerializer.Serialize(projection, Json);
            if (json != subscription.Last)
            {
                sending.CancelAfter(SendTimeout);
                if (subscription.Stream is { } stream)
                {
                    if (stream.Next(projection) is { } packet) await hub.Clients.Client(connection).SendAsync("SessionProjection", packet, sending.Token);
                }
                else await hub.Clients.Client(connection).SendAsync("Projection", projection, sending.Token);
                subscription.Last = json;
            }
            return true;
        }
        finally { subscription.Gate.Release(); }
    }
    public async Task Publish(Guid campaign, CancellationToken ct)
    {
        long revision;
        await using (var tx = await store.Begin(campaign, ct)) revision = tx.State.Revision;
        await Task.WhenAll(subscriptions.Where(s => s.Value.Campaign == campaign).Select(async entry =>
        {
            try { await Emit(entry.Key, entry.Value, ct); }
            catch (Exception error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Projection delivery dropped a connection {Cause}", SafeFailure.Describe(error));
                Remove(entry.Key); entry.Value.Abort();
            }
        }));
        await store.Acknowledge(campaign, revision, ct);
    }
    // O comando já está gravado: falha ou demora aqui não pode virar erro para quem o enviou.
    // O outbox continua pendente e o serviço de fundo repete.
    public async Task PublishAfterCommand(Guid campaign)
    {
        var publishing = Guarded(campaign, CancellationToken.None);
        await Task.WhenAny(publishing, Task.Delay(CommandGrace));
    }
    private async Task Guarded(Guid campaign, CancellationToken ct)
    {
        try { await Publish(campaign, ct); }
        catch (Exception error) when (!ct.IsCancellationRequested) { logger.LogWarning("Projection delivery failed; outbox retry scheduled {Cause}", SafeFailure.Describe(error)); }
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var running = new Dictionary<Guid, Task>();
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                foreach (var done in running.Where(r => r.Value.IsCompleted).Select(r => r.Key).ToArray()) running.Remove(done);
                try
                {
                    // Uma campanha lenta não atrasa as demais.
                    foreach (var campaign in await store.Pending(stoppingToken))
                        if (!running.ContainsKey(campaign)) running[campaign] = Guarded(campaign, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning("Outbox unavailable; retry scheduled {Cause}", SafeFailure.Describe(error)); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
