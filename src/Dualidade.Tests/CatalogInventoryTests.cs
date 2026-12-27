using System.Globalization;
using System.Text;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;
using Xunit.Abstractions;

namespace Dualidade.Tests;

// Diretriz de 27/12/2026, §6: inventário que separa cadastro, elegibilidade, aquisição, geração, execução automática e arbitragem.
// O catálogo da mesa é privado e nunca entra no repositório. Com DUALIDADE_CATALOG_DIR apontando para a pasta de importação, o teste usa
// o catálogo real; sem ela, um sintético. Nomes só vão para o relatório em DUALIDADE_REPORT_DIR; a saída do teste leva apenas contagens.
[Collection(ProductMeasurementCollection.Name)]
public sealed class CatalogInventoryTests(ITestOutputHelper output)
{
    internal sealed record Row(string Id, string Name, string Group, string Registered, string Eligible, string Acquired, string Generated, string Alone, string Execution);
    private sealed record Scenario(string Name, string? Preset, int Level, SpecializationRole Role);
    private sealed record Table(CampaignStore Store, CampaignService Service, Guid Id, UserIdentity Gm, GenerationQuickDrafts Drafts, GenerationStarterConfirmation Starter)
    {
        internal Task<CampaignState> State() => GenerationDraftPersistenceTests.State(Store, Id);
    }
    private sealed record Draft(Scenario Scenario, Guid Id, GenerationStarterRequest Input);

    internal static T[]? Real<T>(string file, string? property)
    {
        var folder = Environment.GetEnvironmentVariable("DUALIDADE_CATALOG_DIR");
        if (string.IsNullOrWhiteSpace(folder)) return null;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, file)));
        var list = property is null ? json.RootElement : json.RootElement.GetProperty(property);
        return list.Deserialize<T[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    internal static void Report(string name, string text)
    {
        if (Environment.GetEnvironmentVariable("DUALIDADE_REPORT_DIR") is { Length: > 0 } folder)
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(folder).FullName, name), text, new UTF8Encoding(true));
    }

    private static string Csv(IEnumerable<Row> rows, string eligible) => string.Join("\n", rows.Select(row => string.Join(";", new[]
        { row.Id, row.Name, row.Group, row.Registered, row.Eligible, row.Acquired, row.Generated, row.Alone, row.Execution }.Select(text => $"\"{text.Replace("\"", "\"\"")}\""))
    ).Prepend($"id;nome;grupo;cadastro;{eligible};aquisicao;geracao;sorteado_sem_pedido;execucao")) + "\n";

    private static async Task<Table> Open(NpgsqlDataSource db)
    {
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Inventário", default);
        return new(store, new(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System), id, gm, new(new GenerationDraftService(store)), new(store, TimeProvider.System));
    }

    private static async Task Run(Table table, Func<long, CampaignCommand> command)
    {
        var result = await table.Service.Execute(table.Id, table.Gm, command((await table.State()).Revision));
        Assert.True(result.IsSuccess, result.Error);
    }

    private static async Task ImportTalents(Table table, TalentDefinition[] catalog)
    {
        await Run(table, revision => new(Guid.NewGuid(), revision, CampaignAction.ImportTalents, TalentCatalog: catalog, Reason: "inventário"));
        if (catalog.Any(TalentExecutorRules.NeedsAuthorization))
            await Run(table, revision => new(Guid.NewGuid(), revision, CampaignAction.AuthorizeTalentExecutor, Reason: "inventário"));
    }

    private static async Task<Result<Draft>> Save(Table table, Scenario scenario, GenerationQuickLimits? limits = null, decimal potential = 1)
    {
        var state = await table.State();
        GenerationQuickReviewRow[] rows = [new(0, false, true, false, $"P{Guid.NewGuid():N}"[..12])];
        var pure = scenario.Preset?.StartsWith("pure-", StringComparison.Ordinal) == true;
        GenerationQuickFirstEchoChoice[]? echo = pure && scenario.Level > 6 ? [new(new InitialFirstEcho(0, "Momento", "Fonte"))] : null;
        var request = new GenerationQuickRequest(state.Revision, "42", 1, scenario.Level, potential, 100000, .25m, OriginPreset: scenario.Preset, InitialFirstEchoes: echo, Limits: (limits ?? new()) with { Role = scenario.Role });
        var draft = Guid.NewGuid();
        var saved = await table.Drafts.Save(table.Id, table.Gm, new(draft, 0, GenerationQuickPreview.Version, 1, request, rows, SheetRules.MasteryBudgetVersion));
        return !saved.IsSuccess ? Result<Draft>.Fail(saved.Error!) : Result<Draft>.Success(new(scenario, draft,
            new(1, state.Revision, rows, InitialInnates: pure ? [new(0, "Inata", "Conceito")] : null, InitialFirstEchoes: echo)));
    }

    // Aquisição manual, pelo mesmo comando da ficha do jogador: cada pré-requisito primeiro, e então o talento.
    private static bool Buy(SheetState sheet, TalentDefinition wanted, TalentDefinition[] catalog, out SheetState bought)
    {
        bought = sheet;
        foreach (var id in wanted.Prerequisites)
        {
            if (bought.Talents.Any(item => item.DefinitionId == id)) continue;
            if (catalog.FirstOrDefault(item => item.Id == id) is not { } needed || !Buy(bought, needed, catalog, out bought)) return false;
        }
        var result = SheetRules.Change(bought, new(SheetAction.AcquireTalent, TalentId: wanted.Id), false, catalog, null);
        if (!result.IsSuccess) return false;
        bought = result.Value!;
        return true;
    }

    private static readonly (string Name, SheetState Sheet)[] Buyers =
    [
        ("Humano", SheetRules.Create() with { Level = 10 }),
        ("Demônio puro", Pure(RacialOrigin.PureDemon, RacialEnergyNature.Demonic)),
        ("Deusa pura", Pure(RacialOrigin.PureGoddess, RacialEnergyNature.Divine))
    ];

    private static SheetState Pure(RacialOrigin origin, RacialEnergyNature nature) => SheetRules.Create() with
    {
        Level = 10,
        RacialIdentity = new(origin, nature, null, "inventário"),
        Secrets = SheetRules.Create().Secrets with { Access = new(Innate: true) },
        RacialKnowledge = [.. Enum.GetValues<RacialAbility>().Where(ability => RacialKnowledgeRules.Nature(ability) == nature && !RacialKnowledgeRules.Intrinsic(ability))]
    };

    private static TalentDefinition[] SyntheticTalents()
    {
        TalentDefinition Node(string id, string? needs = null, string? capability = null) => new(id, $"Talento {id}", "Fixture", 1, 1, needs is null ? [] : [needs], "Texto arbitrado pelo mestre.", "fixture", "1", true, true,
            TypedPrerequisites: capability is null ? null : [new(TalentRequirementKind.LearnedCapability, capability, "fixture", CapabilityName: capability)]);
        return [.. Enumerable.Range(0, 40).Select(index => Node($"X{index}", index % 4 == 0 ? null : $"X{index - 1}")), .. RacialNames().Select((name, index) => Node($"R{index}", capability: name))];
    }

    private static string[] RacialNames() => [.. Enum.GetValues<RacialAbility>().Select(RacialKnowledgeRules.Name)];

    [Fact]
    public async Task EveryTalentIsRegisteredBoughtByHandAndGeneratedInAnEligibleSheet()
    {
        var real = Real<TalentDefinition>("1-talentos.json", null);
        var catalog = real ?? SyntheticTalents();
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var table = await Open(db);
        await ImportTalents(table, catalog);
        var state = await table.State();
        var offered = CatalogTalentPolicies.Policies(state).Select(policy => policy.Definition.Id).ToHashSet(StringComparer.Ordinal);

        Scenario[] scenarios = [new("Humano N4", null, 4, SpecializationRole.Generalist),
            .. new[] { ("Demônio puro N10", "pure-demon"), ("Deusa pura N10", "pure-goddess") }.SelectMany(origin => Enum.GetValues<SpecializationRole>().Select(role => new Scenario(origin.Item1, origin.Item2, 10, role)))];
        var drafts = new List<Draft>();
        foreach (var scenario in scenarios)
        {
            var draft = await Save(table, scenario);
            Assert.True(draft.IsSuccess, $"{scenario}: {draft.Error}");
            drafts.Add(draft.Value!);
        }
        var alone = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var draft in drafts)
        {
            var ready = await table.Starter.Prepare(table.Id, table.Gm, draft.Id, draft.Input);
            Assert.True(ready.IsSuccess, $"{draft.Scenario}: {ready.Error}");
            foreach (var talent in ready.Value!.Candidates[0].Talents) alone[talent.Id] = alone.GetValueOrDefault(talent.Id) + 1;
        }

        var rows = new List<Row>();
        foreach (var talent in catalog)
        {
            var buyers = Buyers.Where(buyer => Buy(buyer.Sheet, talent, catalog, out _)).Select(buyer => buyer.Name).ToArray();
            string? generated = null, refusal = null;
            foreach (var draft in drafts)
            {
                var ready = await table.Starter.Prepare(table.Id, table.Gm, draft.Id, draft.Input with { TalentPreferences = [new(talent.Id, CandidateTalentPreference.Required)] });
                if (!ready.IsSuccess) { refusal = ready.Error; continue; }
                Assert.Contains(ready.Value!.Candidates[0].Talents, item => item.Id == talent.Id);
                generated = $"{draft.Scenario.Name}, {draft.Scenario.Role}";
                break;
            }
            var stored = state.TalentCatalog!.SingleOrDefault(item => item.Id == talent.Id);
            rows.Add(new(talent.Id, talent.Name, talent.Category, stored is { Verified: true, Public: true } ? "sim" : "não", buyers.Length > 0 ? string.Join(", ", buyers) : "ninguém",
                buyers.Length > 0 ? "sim" : "não", generated ?? $"não ({refusal})", $"{alone.GetValueOrDefault(talent.Id)} de {drafts.Count}",
                !TalentExecutorRules.NeedsAuthorization(talent) ? "arbitragem do mestre" : !TalentExecutorRules.Authorized(state, talent) ? "sem autorização"
                    : talent.Effects!.Any(effect => effect.Kind == TalentEffectKind.ReviewedContextualCheck) ? "executor no motor, com a situação informada na cena" : "executor no motor"));
        }
        Report("inventario-talentos.csv", Csv(rows, "compravel_por"));
        output.WriteLine($"INVENTARIO talentos catalogo={(real is null ? "sintetico" : "real")} cadastro={rows.Count(row => row.Registered == "sim")}/{catalog.Length} ofertados_ao_gerador={offered.Count} aquisicao_manual={rows.Count(row => row.Acquired == "sim")} "
            + $"geracao={rows.Count(row => !row.Generated.StartsWith("não", StringComparison.Ordinal))} sorteados_sem_pedido={alone.Count} " + string.Join(" ", rows.GroupBy(row => row.Execution).Select(group => $"[{group.Key}]={group.Count()}")));
        foreach (var row in rows.Where(row => row.Generated.StartsWith("não", StringComparison.Ordinal))) output.WriteLine($"INVENTARIO nao_gerado {row.Id} {row.Generated}");
        Assert.All(rows, row => Assert.Equal(("sim", "sim"), (row.Registered, row.Acquired)));
        Assert.All(rows, row => Assert.False(row.Generated.StartsWith("não", StringComparison.Ordinal), $"{row.Id}: {row.Generated}"));
        Assert.Equal(catalog.Length, offered.Count);
    }

    private static ManifestationDefinition[] SyntheticVox() => [.. Enumerable.Range(0, 10).Select(grade =>
        new ManifestationDefinition($"v{grade}", "1", $"Vox {grade}", "Fixture", "Arbitrado", ManifestationCategory.Vox, new(EntityKind.Character),
            new([], MasteryId: "vox", Eligible: true), new(ActivationKind.Active, "main"), new("manual"), new(null, "manual"), [new(0, EffectOperation.Manual, "always", Description: "Fixture")], "fixture", Verified: true, Visibility: AssetVisibility.Campaign, VoxGrade: grade))];

    [Fact]
    public async Task EveryVoxIsRegisteredLearnedAtItsIntelligenceAndGeneratedWhereAStartingSheetReachesIt()
    {
        var real = Real<ManifestationDefinition>("3-vox.json", "manifestations");
        var catalog = real ?? SyntheticVox();
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var table = await Open(db);
        await ImportTalents(table, Real<TalentDefinition>("1-talentos.json", null) ?? SyntheticTalents());
        await Run(table, revision => new(Guid.NewGuid(), revision, CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: catalog), Reason: "inventário")));
        var state = await table.State();
        var stored = state.Assets?.Catalog?.Manifestations ?? [];

        // Uma ficha por grau, com a INT que o grau cobra. Só entra o que uma receita legal alcança.
        var drafts = new Dictionary<int, (Draft? Draft, string? Refusal)>();
        foreach (var grade in catalog.Select(item => item.VoxGrade!.Value).Distinct().Order())
        {
            var needed = VoxRules.Baseline(grade).Value!.LearningIntelligence;
            (Draft?, string?) found = (null, null);
            foreach (var scenario in new Scenario[] { new("Humano N4", null, 4, SpecializationRole.Artillery), new("Deusa pura N6", "pure-goddess", 6, SpecializationRole.Artillery) })
            {
                var draft = await Save(table, scenario, new(Attributes: [new(AttributeKind.Intelligence, Minimum: (int)needed)]), 2);
                found = draft.IsSuccess ? (draft.Value, null) : (null, draft.Error);
                if (draft.IsSuccess) break;
            }
            drafts[grade] = found;
        }
        var alone = new Dictionary<string, int>(StringComparer.Ordinal);
        var tries = 0;
        foreach (var (grade, (draft, _)) in drafts.Where(item => item.Value.Draft is not null))
            foreach (var role in Enum.GetValues<SpecializationRole>())
            {
                tries++;
                var again = await Save(table, draft!.Scenario with { Role = role }, new(Attributes: [new(AttributeKind.Intelligence, Minimum: (int)VoxRules.Baseline(grade).Value!.LearningIntelligence)]), 2);
                Assert.True(again.IsSuccess, again.Error);
                var ready = await table.Starter.Prepare(table.Id, table.Gm, again.Value!.Id, again.Value.Input with { InitialVox = [.. catalog.Select(item => new DefinitionPin(item.Id, item.Version))], AssistedVoxLimit = 3, AssistedVoxPolicy = ManualCandidateVox.FitPolicy });
                Assert.True(ready.IsSuccess, ready.Error);
                foreach (var row in ready.Value!.Candidates[0].Vox!.Learned) alone[row.Pin.Id] = alone.GetValueOrDefault(row.Pin.Id) + 1;
            }

        var rows = new List<Row>();
        foreach (var vox in catalog)
        {
            var grade = vox.VoxGrade!.Value;
            var needed = VoxRules.Baseline(grade).Value!.LearningIntelligence;
            SheetState Mind(decimal intelligence) => SheetRules.Create() with { Attributes = [.. SheetRules.Create().Attributes.Select(item => item.Kind == AttributeKind.Intelligence ? item with { NaturalValue = intelligence } : item)] };
            var learned = VoxRules.PrepareLearning(Mind(needed), new([]), vox);
            Assert.True(needed <= 1 || !VoxRules.PrepareLearning(Mind(needed - 1), new([]), vox).IsSuccess, $"{vox.Id} aprendido abaixo da INT do grau");
            var (draft, refusal) = drafts[grade];
            var generated = $"não (INT {needed.ToString(CultureInfo.InvariantCulture)} fora do alcance de uma ficha inicial)";
            if (draft is not null)
            {
                var ready = await table.Starter.Prepare(table.Id, table.Gm, draft.Id, draft.Input with { InitialVox = [new(vox.Id, vox.Version)] });
                Assert.True(ready.IsSuccess, $"{vox.Id}: {ready.Error}");
                Assert.Equal(vox.Id, Assert.Single(ready.Value!.Candidates[0].Vox!.Learned).Pin.Id);
                generated = draft.Scenario.Name;
            }
            else Assert.NotNull(refusal);
            var adapter = VoxInstantRules.Supported(vox) || VoxInstantRules.SupportedReaction(vox);
            var resolved = adapter && vox.Effects.Any(effect => effect.Operation != EffectOperation.Manual);
            rows.Add(new(vox.Id, vox.Name, $"grau {grade}", stored.Any(item => item.Id == vox.Id && item.Verified) ? "sim" : "não", $"INT {needed.ToString(CultureInfo.InvariantCulture)}", learned.IsSuccess ? "sim" : $"não ({learned.Error})",
                generated, $"{alone.GetValueOrDefault(vox.Id)} de {tries}", resolved ? "conjuração e números automáticos" : adapter ? "conjuração automática, efeito arbitrado" : "arbitragem do mestre"));
        }
        Report("inventario-vox.csv", Csv(rows, "elegibilidade"));
        output.WriteLine($"INVENTARIO vox catalogo={(real is null ? "sintetico" : "real")} cadastro={rows.Count(row => row.Registered == "sim")}/{catalog.Length} aprendizado={rows.Count(row => row.Acquired == "sim")} geracao={rows.Count(row => !row.Generated.StartsWith("não", StringComparison.Ordinal))} "
            + $"escolhidos_pela_funcao={alone.Count} " + string.Join(" ", rows.GroupBy(row => row.Execution).Select(group => $"[{group.Key}]={group.Count()}")));
        output.WriteLine("INVENTARIO vox por grau: " + string.Join("; ", rows.GroupBy(row => row.Group).Select(group => $"{group.Key}: {group.Count()}, {group.First().Generated}")));
        Assert.All(rows, row => Assert.Equal(("sim", "sim"), (row.Registered, row.Acquired)));
    }
}
