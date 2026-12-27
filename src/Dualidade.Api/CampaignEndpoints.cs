using System.Security.Claims;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules.Generation;

namespace Dualidade.Api;

public static class CampaignEndpoints
{
    private static IResult Missing() => Results.Json(new { error = "not_found" }, statusCode: 404);
    private static IResult CreationRecord<T>(Result<T>? record) => record is null ? Missing()
        : record.IsSuccess ? Results.Ok(record.Value) : Results.Json(new { error = record.Error }, statusCode: record.Error == "forbidden" ? 403 : 409);
    private static IResult QuickDraftResponse(Result<GenerationQuickDraftResult> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_generation_draft_revision" or "generation_quick_draft_format_invalid"
                or "generation_quick_draft_revalidation_required" or "generation_quick_draft_content_changed"
                or "generation_quick_draft_already_current" => 409,
            _ => 400
        });

    private static IResult EquipmentSetResponse<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        var error = result.Error == "stale_generation_draft_revision" ? "stale_equipment_set_revision" : result.Error;
        return Results.Json(new { error }, statusCode: error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_equipment_set_revision" or "equipment_set_unreadable" or "generation_equipment_model_unavailable"
                or "generation_draft_integrity_invalid" => 409,
            _ => 400
        });
    }

    private static IResult TalentSetResponse<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        var error = result.Error == "stale_generation_draft_revision" ? "stale_talent_set_revision" : result.Error;
        return Results.Json(new { error }, statusCode: error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_talent_set_revision" or "talent_set_unreadable" or "starter_talent_preference_withheld"
                or "generation_draft_integrity_invalid" => 409,
            _ => 400
        });
    }

    private static IResult NarrativeSetResponse<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        var error = result.Error == "stale_generation_draft_revision" ? "stale_narrative_set_revision" : result.Error;
        return Results.Json(new { error }, statusCode: error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_narrative_set_revision" or "narrative_set_unreadable" or "generation_draft_integrity_invalid" => 409,
            _ => 400
        });
    }

    private static IResult ArchetypeSetResponse<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        var error = result.Error == "stale_generation_draft_revision" ? "stale_archetype_set_revision" : result.Error;
        return Results.Json(new { error }, statusCode: error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_archetype_set_revision" or "archetype_set_unreadable" or "generation_draft_integrity_invalid" => 409,
            _ => 400
        });
    }

    private static IResult TemplateResponse<T>(Result<T> result)
    {
        if (result.IsSuccess) return Results.Ok(result.Value);
        // A trava de versão é a mesma dos rascunhos; o mestre precisa ler que foi o template que mudou.
        var error = result.Error == "stale_generation_draft_revision" ? "stale_generation_template_revision" : result.Error;
        return Results.Json(new { error }, statusCode: error switch
        {
            "not_found" => 404,
            "stale_revision" or "stale_generation_template_revision" or "template_recipe_version_unavailable" or "template_revision_unavailable"
                or "template_revision_unreadable" or "template_part_differs_from_parent" or "generation_draft_integrity_invalid" => 409,
            _ => 400
        });
    }

    public static void MapCampaigns(this WebApplication app)
    {
        app.MapPost("/api/campaigns/{campaign:guid}/generation/starter-catalog", async (Guid campaign, GenerationStarterInstall request,
            ClaimsPrincipal user, CampaignService service, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await service.Execute(campaign, SessionIdentity.User(user), new(request.CommandId, request.ExpectedRevision,
                CampaignAction.InstallReviewedStarterTalents, Reason: "Instalação explícita do catálogo experimental G09-MEGA1"), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" or "forbidden" => 404,
                "stale_revision" or "idempotency_conflict" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-preview", async (Guid campaign, Guid draft,
            GenerationStarterRequest request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Prepare(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : 409);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-check", async (Guid campaign, Guid draft,
            GenerationStarterRequest request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Check(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : 409);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-scenario", async (Guid campaign, Guid draft,
            GenerationStarterScenarioRequest request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Evaluate(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : result.Error == "invalid_generation_scenario" ? 400 : 409);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-power", async (Guid campaign, Guid draft,
            GenerationStarterPowerRequest request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Power(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : result.Error == "invalid_power_reference" ? 400 : 409);
        });
        // Índice de Poder de um personagem da campanha: completo para o mestre, só o índice próprio para o jogador liberado.
        app.MapPost("/api/campaigns/{campaign:guid}/characters/{character:guid}/power", async (Guid campaign, Guid character, PowerReference reference,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = SheetPower.Master(tx.State, SessionIdentity.User(user).Id, character, reference);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : 400);
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/characters/{character:guid}/rebalance-suggestion", async (Guid campaign, Guid character, CharacterRebalanceRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = CharacterRebalance.Suggest(tx.State, SessionIdentity.User(user).Id, character, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch { "not_found" => 404, "stale_revision" => 409, _ => 400 });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapGet("/api/campaigns/{campaign:guid}/characters/{character:guid}/own-power", async (Guid campaign, Guid character,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = SheetPower.Own(tx.State, SessionIdentity.User(user).Id, character);
                return result.IsSuccess ? Results.Ok(result.Value) : Missing();
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-explanation", async (Guid campaign, Guid draft,
            GenerationSheetExplanationRequest request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Explain(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : 409);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/starter-confirm", async (Guid campaign, Guid draft,
            GenerationStarterCommit request, ClaimsPrincipal user, CampaignStore store, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationStarterConfirmation(store, clock).Confirm(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "not_found" ? 404 : 409);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts", async (Guid campaign, GenerationQuickDraftRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var service = new GenerationQuickDrafts(new GenerationDraftService(store));
            return QuickDraftResponse(await service.Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/quick-drafts", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var service = new GenerationQuickDrafts(new GenerationDraftService(store));
            var result = await service.List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error },
                statusCode: result.Error == "not_found" ? 404 : 400);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/confirmation-readiness", async (Guid campaign, Guid draft,
            GenerationQuickReadinessRequest request, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var result = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, SessionIdentity.User(user), draft, request, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "stale_revision" or "stale_generation_draft_revision" or "generation_quick_readiness_unsaved_review"
                    or "generation_quick_draft_content_changed" or "generation_quick_draft_version_invalid"
                    or "generation_quick_draft_format_invalid" or "generation_draft_integrity_invalid" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/revalidate", async (Guid campaign, Guid draft,
            GenerationQuickRevalidationRequest request, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var service = new GenerationQuickDrafts(new GenerationDraftService(store));
            return QuickDraftResponse(await service.Revalidate(campaign, SessionIdentity.User(user), draft, request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}/revisions/{sourceRevision:long}/copy-preview", async (Guid campaign, Guid draft,
            long sourceRevision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var service = new GenerationQuickDrafts(new GenerationDraftService(store));
            return QuickDraftResponse(await service.PrepareRevisionCopy(campaign, SessionIdentity.User(user), draft,
                sourceRevision, expectedCampaignRevision, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/quick-drafts/{draft:guid}", async (Guid campaign, Guid draft,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var service = new GenerationQuickDrafts(new GenerationDraftService(store));
            return QuickDraftResponse(await service.Read(campaign, SessionIdentity.User(user), draft, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/templates", async (Guid campaign, GenerationTemplateRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TemplateResponse(await new GenerationTemplates(store).Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/templates", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TemplateResponse(await new GenerationTemplates(store).List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/templates/{template:guid}/revisions/{revision:long}", async (Guid campaign, Guid template,
            long revision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TemplateResponse(await new GenerationTemplates(store).Read(campaign, SessionIdentity.User(user), template, revision, expectedCampaignRevision, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/equipment-sets", async (Guid campaign, EquipmentSetRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return EquipmentSetResponse(await new GenerationEquipmentSets(store).Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/equipment-sets", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return EquipmentSetResponse(await new GenerationEquipmentSets(store).List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/equipment-sets/{set:guid}/revisions/{revision:long}", async (Guid campaign, Guid set,
            long revision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return EquipmentSetResponse(await new GenerationEquipmentSets(store).Read(campaign, SessionIdentity.User(user), set, revision, expectedCampaignRevision, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/talent-sets", async (Guid campaign, TalentSetRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TalentSetResponse(await new GenerationTalentSets(store).Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/talent-sets", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TalentSetResponse(await new GenerationTalentSets(store).List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/talent-sets/{set:guid}/revisions/{revision:long}", async (Guid campaign, Guid set,
            long revision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return TalentSetResponse(await new GenerationTalentSets(store).Read(campaign, SessionIdentity.User(user), set, revision, expectedCampaignRevision, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/narrative-sets", async (Guid campaign, NarrativeSetRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return NarrativeSetResponse(await new GenerationNarrativeSets(store).Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/narrative-sets", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return NarrativeSetResponse(await new GenerationNarrativeSets(store).List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/narrative-sets/{set:guid}/revisions/{revision:long}", async (Guid campaign, Guid set,
            long revision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return NarrativeSetResponse(await new GenerationNarrativeSets(store).Read(campaign, SessionIdentity.User(user), set, revision, expectedCampaignRevision, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/archetype-sets", async (Guid campaign, ArchetypeSetRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return ArchetypeSetResponse(await new GenerationArchetypes(store).Save(campaign, SessionIdentity.User(user), request, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/archetype-sets", async (Guid campaign, Guid? after, int? limit,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return ArchetypeSetResponse(await new GenerationArchetypes(store).List(campaign, SessionIdentity.User(user), after, limit ?? 20, ct));
        });
        app.MapGet("/api/campaigns/{campaign:guid}/generation/archetype-sets/{set:guid}/revisions/{revision:long}", async (Guid campaign, Guid set,
            long revision, long expectedCampaignRevision, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return ArchetypeSetResponse(await new GenerationArchetypes(store).Read(campaign, SessionIdentity.User(user), set, revision, expectedCampaignRevision, ct));
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-preview", async (Guid campaign, GenerationQuickRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationQuickPreview.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/composite-preview", async (Guid campaign, GenerationCompositeRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationComposites.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-odds", async (Guid campaign, GenerationQuickRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationQuickOdds.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-sample", async (Guid campaign, GenerationQuickRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                // A campanha é solta antes da amostra: são centenas de gerações, e ninguém na mesa deve esperar por elas.
                CampaignState state;
                await using (var tx = await store.Begin(campaign, ct))
                    state = tx.State;
                var result = GenerationQuickSample.Build(state, SessionIdentity.User(user).Id, request, ct);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/power-reading", async (Guid campaign, GenerationPowerRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationPowerReading.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        // Só regras públicas do jogo e os números enviados: não lê campanha nenhuma.
        app.MapPost("/api/generation/reference-opponent", (PowerReference reference) => CandidateOptimization.Opponent(reference) is { IsSuccess: true } found
            ? Results.Ok(found.Value) : Results.Json(new { error = "invalid_power_reference" }, statusCode: 400));
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-explanation", async (Guid campaign, GenerationQuickRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationQuickExplanation.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/generation/quick-limits-check", async (Guid campaign, GenerationQuickRequest request,
            ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = GenerationQuickLimitCheck.Build(tx.State, SessionIdentity.User(user).Id, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapPost("/api/campaigns/{campaign:guid}/table-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewTable(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch { "not_found" => 404, "forbidden" => 403, "stale_revision" => 409, _ => 400 });
        });
        app.MapGet("/api/campaigns/{campaign:guid}/table-checkpoints", async (Guid campaign, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.TableCheckpoints(campaign, SessionIdentity.User(user), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error == "forbidden" ? 403 : 404);
        });
        app.MapPost("/api/campaigns/{campaign:guid}/arena-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewArena(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch { "not_found" => 404, "forbidden" => 403, "stale_revision" => 409, _ => 400 });
        });
        app.MapGet("/api/campaigns/{campaign:guid}/arena-reachable/{character:guid}", async (Guid campaign, Guid character, int mode, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.ReachableArena(campaign, SessionIdentity.User(user), character, (NavigationMode)mode, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch { "not_found" => 404, "forbidden" => 403, _ => 400 });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/combat-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewCombat(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/catalog-dry-run", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewCatalogImport(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/economy-quote", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.QuoteEconomy(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/economy-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewEconomy(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/asset-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewAssets(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/resource-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewResources(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapPost("/api/campaigns/{campaign:guid}/sheet-preview", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user, CampaignService service, CancellationToken ct) =>
        {
            var result = await service.PreviewSheet(campaign, SessionIdentity.User(user), command, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
            {
                "not_found" => 404,
                "forbidden" => 403,
                "stale_revision" => 409,
                _ => 400
            });
        });
        app.MapGet("/api/campaigns", async (ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            Results.Ok((await store.List(SessionIdentity.User(user).Id, ct)).Select(c => new { id = c.Id, name = c.Name })));
        app.MapPost("/api/campaigns", async (CreateCampaign request, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
        {
            var id = await store.Create(SessionIdentity.User(user).Id, request.CommandId, request.Name, ct);
            return Results.Ok(new { commandId = request.CommandId, id });
        });
        app.MapGet("/api/campaigns/{campaign:guid}", async (Guid campaign, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            await store.Project(campaign, SessionIdentity.User(user).Id, ct) is { } view ? Results.Ok(view) : Missing());
        app.MapGet("/api/campaigns/{campaign:guid}/characters/{character:guid}", async (Guid campaign, Guid character, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            (await store.Project(campaign, SessionIdentity.User(user).Id, ct))?.Characters.FirstOrDefault(c => c.Id == character) is { } visible ? Results.Ok(visible) : Missing());
        app.MapPost("/api/campaigns/{campaign:guid}/characters/{character:guid}/resurgence-peak-reading", async (Guid campaign, Guid character,
            PeakReadingRequest request, ClaimsPrincipal user, CampaignStore store, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                await using var tx = await store.Begin(campaign, ct);
                var result = ResurgencePeakReading.Build(tx.State, SessionIdentity.User(user).Id, character, request);
                return result.IsSuccess ? Results.Ok(result.Value) : Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "stale_revision" => 409,
                    _ => 400
                });
            }
            catch (KeyNotFoundException) { return Missing(); }
        });
        app.MapGet("/api/campaigns/{campaign:guid}/characters/{character:guid}/initial-deficits", async (Guid campaign, Guid character, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            CreationRecord(await store.InitialDeficits(campaign, SessionIdentity.User(user).Id, character, ct)));
        app.MapGet("/api/campaigns/{campaign:guid}/characters/{character:guid}/initial-injuries", async (Guid campaign, Guid character, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            CreationRecord(await store.InitialInjuries(campaign, SessionIdentity.User(user).Id, character, ct)));
        app.MapGet("/api/campaigns/{campaign:guid}/characters/{character:guid}/initial-naturals", async (Guid campaign, Guid character, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            CreationRecord(await store.InitialNaturals(campaign, SessionIdentity.User(user).Id, character, ct)));
        app.MapGet("/api/campaigns/{campaign:guid}/entries/{entry:guid}", async (Guid campaign, Guid entry, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            (await store.Project(campaign, SessionIdentity.User(user).Id, ct))?.Entries.FirstOrDefault(e => e.Id == entry) is { } visible ? Results.Ok(visible) : Missing());
        app.MapGet("/api/campaigns/{campaign:guid}/search", async (Guid campaign, string? q, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            await store.Project(campaign, SessionIdentity.User(user).Id, ct) is not { } view ? Missing() : Results.Ok(new
            {
                characters = view.Characters.Where(c => c.Name.Contains(q ?? "", StringComparison.OrdinalIgnoreCase)),
                entries = view.Entries.Where(e => e.Title.Contains(q ?? "", StringComparison.OrdinalIgnoreCase))
            }));
        app.MapGet("/api/campaigns/{campaign:guid}/export", async (Guid campaign, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            await store.Project(campaign, SessionIdentity.User(user).Id, ct) is not { } view ? Missing() :
                Results.File(JsonSerializer.SerializeToUtf8Bytes(view, new JsonSerializerOptions(JsonSerializerDefaults.Web)), "application/json", "mesa.json"));
        app.MapGet("/api/campaigns/{campaign:guid}/audit", async (Guid campaign, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
        {
            if (await store.Audit(campaign, SessionIdentity.User(user).Id, ct) is not { } audit) return Missing();
            return audit.IsSuccess ? Results.Ok(audit.Value) : Results.Json(new { error = audit.Error }, statusCode: 403);
        });
        app.MapGet("/api/campaigns/{campaign:guid}/encounters/{encounter}/events", async (Guid campaign, string encounter, int? page, ClaimsPrincipal user, CampaignStore store, CancellationToken ct) =>
            page is < 0 or > 100_000 ? Results.BadRequest(new { error = "invalid_page" })
                : await store.CombatHistory(campaign, SessionIdentity.User(user).Id, encounter, page ?? 0, ct) is { } history ? Results.Ok(history) : Missing());
        app.MapPost("/api/campaigns/{campaign:guid}/commands", async (Guid campaign, CampaignCommand command, ClaimsPrincipal user,
            CampaignService service, IInviteCodec codes, ProjectionDelivery delivery, CancellationToken ct) =>
        {
            var result = await service.Execute(campaign, SessionIdentity.User(user), command, ct);
            if (!result.IsSuccess)
                return Results.Json(new { error = result.Error }, statusCode: result.Error switch
                {
                    "not_found" => 404,
                    "forbidden" => 403,
                    "stale_revision" or "idempotency_conflict" => 409,
                    _ => 400
                });
            await delivery.PublishAfterCommand(campaign);
            return Results.Ok(new
            {
                result.Value!.CommandId,
                result.Value.CreatedId,
                inviteCode = result.Value.ProtectedInviteCode is { } protectedCode ? codes.Unprotect(protectedCode) : null
            });
        });
    }
}
public sealed record CreateCampaign(Guid CommandId, string Name);
