using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Xunit.Abstractions;

namespace Dualidade.Tests;

// Sozinho, fora do paralelo da suíte: outro teste rodando junto mudaria o tempo e o pico.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProductMeasurementCollection
{
    public const string Name = "medida-do-produto";
}

// D09-147, 157 e 227: os limites oficiais medidos pelo caminho do produto. Com DUALIDADE_MEASURE=1 repete três vezes; sem ela, uma, só para provar limite e determinismo.
[Collection(ProductMeasurementCollection.Name)]
public sealed class ProductMeasurementTests(ITestOutputHelper output)
{
    private static readonly GenerationQuickOptimization Full = new(100, 50, Synergy: 50);

    [Fact]
    public async Task TheOfficialLimitsRunInTheProductWithTimeMemoryAndDeterminism()
    {
        var rounds = Environment.GetEnvironmentVariable("DUALIDADE_MEASURE") == "1" ? 3 : 1;
        var gm = Guid.NewGuid();
        var campaign = new CampaignState(Guid.NewGuid(), "Medida", 1, [new(gm, CampaignRole.GameMaster)], [], [], [], [], [], [], [], []);
        var before = JsonSerializer.Serialize(campaign);
        var report = new StringBuilder();
        void Line(string text) { output.WriteLine(text); report.AppendLine(text); }
        Line($"G09-MEDIDA ambiente={RuntimeInformation.FrameworkDescription}; so={RuntimeInformation.OSDescription}; arquitetura={RuntimeInformation.ProcessArchitecture}; processadores={Environment.ProcessorCount}; coletor_servidor={System.Runtime.GCSettings.IsServerGC}; repeticoes={rounds}");
        Line("G09-MEDIDA alocado_mb soma tudo o que a operação pediu ao longo do tempo; pico_mb é o máximo ocupado ao mesmo tempo acima do que já existia, lido a cada 5 ms");

        GenerationQuickRequest Recipe(int level, string? preset, bool smart, SpecializationRole role) => new(1, "42", 20, level, 1, 10000, .25m, OriginPreset: preset, Limits: new(Role: role), Optimization: smart ? Full : null);
        foreach (var (name, request, sample) in new (string, GenerationQuickRequest, bool)[]
        {
            ("previa-20", Recipe(4, null, false, SpecializationRole.Generalist), false),
            ("previa-20-escolha-inteligente", Recipe(4, null, true, SpecializationRole.Artillery), false),
            ("previa-20-racial-escolha-inteligente", Recipe(6, "pure-demon", true, SpecializationRole.Artillery), false),
            ("amostra-400", Recipe(4, null, false, SpecializationRole.Generalist), true),
            ("amostra-100-escolha-inteligente", Recipe(4, null, true, SpecializationRole.Artillery), true)
        })
        {
            var times = new List<double>();
            var allocated = 0L; var peak = 0L; var candidates = 0;
            string? first = null;
            for (var round = 0; round < rounds; round++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                var resting = GC.GetTotalMemory(true);
                using var stop = new CancellationTokenSource();
                var highest = resting;
                var watcher = Task.Factory.StartNew(() =>
                {
                    while (!stop.IsCancellationRequested) { highest = Math.Max(highest, GC.GetTotalMemory(false)); Thread.Sleep(5); }
                }, TaskCreationOptions.LongRunning);
                var start = GC.GetTotalAllocatedBytes(true);
                var clock = Stopwatch.StartNew();
                string answer;
                if (sample)
                {
                    var result = GenerationQuickSample.Build(campaign, gm, request);
                    clock.Stop();
                    Assert.True(result.IsSuccess, result.Error);
                    candidates = result.Value!.Asked;
                    answer = JsonSerializer.Serialize(result.Value);
                }
                else
                {
                    var result = GenerationQuickPreview.Build(campaign, gm, request);
                    clock.Stop();
                    Assert.True(result.IsSuccess, result.Error);
                    candidates = result.Value!.Candidates.Length;
                    answer = JsonSerializer.Serialize(result.Value);
                }
                allocated = Math.Max(allocated, GC.GetTotalAllocatedBytes(true) - start);
                await stop.CancelAsync(); await watcher;
                peak = Math.Max(peak, highest - resting);
                times.Add(clock.Elapsed.TotalMilliseconds);
                first ??= answer;
                Assert.Equal(first, answer);
            }
            Assert.Equal(sample ? request.Optimization is null ? 400 : 100 : 20, candidates);
            Line(FormattableString.Invariant($"G09-MEDIDA operacao={name}; candidatos={candidates}; nivel={request.Level}; origem={request.OriginPreset ?? "human-martial"}; papel={request.Limits!.Role}; escolha={request.Optimization?.Quality ?? 0}; mediana_ms={times.Order().ElementAt(times.Count / 2):F1}; pior_ms={times.Max():F1}; alocado_mb={allocated / 1048576d:F1}; pico_mb={peak / 1048576d:F1}; deterministico=sim"));
        }
        // Medir não muda a campanha, e pedir mais que o limite é recusado pelo servidor.
        Assert.Equal(before, JsonSerializer.Serialize(campaign));
        Assert.False(GenerationQuickPreview.Build(campaign, gm, Recipe(4, null, false, SpecializationRole.Generalist) with { Quantity = 21 }).IsSuccess);
        CatalogInventoryTests.Report("medida-produto.txt", report.ToString());
    }
}
