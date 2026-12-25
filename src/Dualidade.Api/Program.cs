using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Dualidade.Api;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Npgsql;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
var connectionString = builder.Configuration.GetConnectionString("Dualidade")
    ?? throw new InvalidOperationException("Configure ConnectionStrings__Dualidade para um banco local fictício.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<PostgresStore>();
builder.Services.AddSingleton<ICommandStore>(sp => sp.GetRequiredService<PostgresStore>());
builder.Services.AddSingleton<IRandomSource, CryptoRandomSource>();
builder.Services.AddTransient<CommandProcessor>();
builder.Services.AddHostedService<LocalDelivery>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<UserIdentity>, PasswordHasher<UserIdentity>>();
builder.Services.AddSingleton<AccountStore>();
builder.Services.AddSingleton<CampaignStore>();
builder.Services.AddSingleton<ICampaignStore>(sp => sp.GetRequiredService<CampaignStore>());
builder.Services.AddSingleton<IInviteCodec, InviteCodec>();
builder.Services.AddTransient<CampaignService>();
builder.Services.AddDataProtection().SetApplicationName("Dualidade")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".keys")));
builder.Services.AddScoped<SessionEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = builder.Environment.IsDevelopment() ? "dualidade.session" : "__Host-dualidade.session";
    options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8); options.SlidingExpiration = false;
    options.EventsType = typeof(SessionEvents);
});
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "dualidade.csrf"; options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddSignalR(options => options.EnableDetailedErrors = false);
builder.Services.AddSingleton<ProjectionDelivery>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ProjectionDelivery>());
var app = builder.Build();
await PostgresEncoding.Ensure(app.Services.GetRequiredService<NpgsqlDataSource>());

if (args.Contains("--migrate") || args.Contains("--seed-dev"))
{
    // Migrar é operação de qualquer ambiente; só a carga de dados fictícios é restrita.
    if (args.Contains("--seed-dev") && !app.Environment.IsDevelopment()) throw new InvalidOperationException("--seed-dev exige Development.");
    var store = app.Services.GetRequiredService<PostgresStore>();
    await store.Migrate();
    if (args.Contains("--seed-dev")) { await store.SeedDevelopment(); await DevelopmentSeed.Run(app.Services, app.Configuration); }
    return;
}
if (args.Contains("--backup") || args.Contains("--restore"))
{
    var saving = args.Contains("--backup");
    var file = args.SkipWhile(a => a != (saving ? "--backup" : "--restore")).Skip(1).FirstOrDefault() ?? throw new InvalidOperationException("Informe o arquivo do backup.");
    var backup = new PostgresBackup(app.Services.GetRequiredService<NpgsqlDataSource>());
    var manifest = saving ? await backup.Save(file) : await backup.Restore(file);
    Console.WriteLine($"{(saving ? "Backup salvo" : "Backup restaurado")}: {file} ({manifest.Tables.Length} tabelas, {manifest.Tables.Sum(t => t.Rows)} linhas, esquema {manifest.Migrations.Max(m => m.Version)}).");
    return;
}
if (args.Contains("--provision-user"))
{
    await app.Services.GetRequiredService<AccountStore>().Provision(
        builder.Configuration["Provision:Email"] ?? "", builder.Configuration["Provision:Name"] ?? "",
        builder.Configuration["Provision:Password"] ?? "");
    return;
}

app.Use(async (context, next) =>
{
    var correlationId = Guid.NewGuid().ToString("N");
    context.TraceIdentifier = correlationId;
    context.Response.Headers["X-Correlation-ID"] = correlationId;
    context.Response.Headers.CacheControl = "no-store";
    using var scope = app.Logger.BeginScope(new Dictionary<string, object> { ["correlationId"] = correlationId });
    try { await next(context); }
    catch (BadHttpRequestException) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = "invalid_request", correlationId }); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
    catch (KeyNotFoundException) { context.Response.StatusCode = 404; await context.Response.WriteAsJsonAsync(new { error = "not_found" }); }
    catch (IdempotencyConflictException) { context.Response.StatusCode = 409; await context.Response.WriteAsJsonAsync(new { error = "idempotency_conflict" }); }
    catch (ArgumentException error)
    {
        app.Logger.LogWarning("Request rejected: {CorrelationId} {Cause}", correlationId, SafeFailure.Describe(error));
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new { error = "invalid_command" });
    }
    catch (Exception error)
    {
        app.Logger.LogError("Request failed: {CorrelationId} {Cause}", correlationId, SafeFailure.Describe(error));
        // Relançar faria o servidor registrar a mensagem original.
        if (context.Response.HasStarted) { context.Abort(); return; }
        context.Response.StatusCode = 503;
        await context.Response.WriteAsJsonAsync(new { error = "service_unavailable", correlationId });
    }
});
app.UseAuthentication();
app.Use(async (context, next) =>
{
    var origin = context.Request.Headers.Origin.ToString();
    var configured = builder.Configuration["Web:Origin"] ?? "http://127.0.0.1:5173";
    var originAllowed = origin.Length == 0 || origin == configured || app.Environment.IsDevelopment() && origin == "http://localhost:5173";
    if ((context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/hubs")) && !originAllowed)
    { context.Response.StatusCode = 403; await context.Response.WriteAsJsonAsync(new { error = "forbidden" }); return; }
    if (context.Request.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException)
        { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = "invalid_csrf" }); return; }
    }
    await next(context);
});
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/health/ready", async (PostgresStore store, CancellationToken ct) =>
    await store.SchemaCurrent(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503)).AllowAnonymous();
app.MapGet("/api/auth/csrf", (HttpContext context, IAntiforgery antiforgery) =>
    Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken })).AllowAnonymous();
app.MapPost("/api/auth/login", async (LoginRequest request, HttpContext context, AccountStore accounts, CancellationToken ct) =>
{
    var login = await accounts.Login(request.Email ?? "", request.Password ?? "", ct);
    if (login is null) return Results.Json(new { error = "invalid_credentials" }, statusCode: 401);
    await context.SignInAsync(SessionIdentity.Principal(login.Value.User, login.Value.Session), new AuthenticationProperties { IsPersistent = false });
    return Results.Ok(login.Value.User);
}).AllowAnonymous().RequireRateLimiting("login");
app.MapGet("/api/auth/me", (ClaimsPrincipal user) => Results.Ok(SessionIdentity.User(user)));
app.MapPost("/api/auth/logout", async (HttpContext context, AccountStore accounts, ProjectionDelivery delivery, CancellationToken ct) =>
{
    var session = context.User.FindFirstValue(SessionIdentity.SessionClaim)!;
    await accounts.Logout(session, ct); delivery.EndSession(session);
    await context.SignOutAsync(); return Results.Ok();
});
app.MapCampaigns();
app.MapHub<CampaignHub>("/hubs/campaigns", options => options.CloseOnAuthenticationExpiration = true);

// Sem login nesta fase: apenas fixture Development e loopback. Fora disso, deny by default.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/api/foundation", async (HttpContext context, ICommandStore store, CancellationToken ct) =>
    {
        if (!IsLocal(context)) return Results.NotFound();
        return Results.Ok(await store.ReadProjection(PostgresStore.DemoCampaign, ct));
    });
    app.MapPost("/api/foundation/commands", async (HttpContext context, DiagnosticRequest request, CommandProcessor processor, CancellationToken ct) =>
    {
        if (!IsLocal(context)) return Results.NotFound();
        // Rejeita POST de origem estrangeira; Vite encaminha a origem local conhecida.
        var origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && origin != "http://127.0.0.1:5173" && origin != "http://localhost:5173")
            return Results.StatusCode(403);
        var input = new DiagnosticInput(new(request.CommandId), PostgresStore.DemoCampaign,
            request.ExpectedRevision, new(request.RuleVersion), request.Sides);
        var result = await processor.Execute(input, new(new(SessionIdentity.User(context.User).Id), PostgresStore.DemoCampaign), ct);
        return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error is "stale_revision" or "idempotency_conflict" ? 409 : 400);
    });
}
app.Run();

static bool IsLocal(HttpContext context) => context.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip);
public sealed record DiagnosticRequest(Guid CommandId, long ExpectedRevision, string RuleVersion, int Sides);
public sealed record LoginRequest(string Email, string Password);
public sealed class LocalDelivery(PostgresStore store, ILogger<LocalDelivery> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    var count = await store.DeliverLocalOutbox(stoppingToken);
                    if (count > 0) logger.LogInformation("Local projection delivery acknowledged: {Count}", count);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception error) { logger.LogWarning("Local delivery unavailable; retry scheduled {Cause}", SafeFailure.Describe(error)); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
