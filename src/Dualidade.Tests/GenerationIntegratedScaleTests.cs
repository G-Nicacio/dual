using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules.Generation;
using Xunit.Abstractions;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class GenerationIntegratedScaleTests(ITestOutputHelper output)
{
    [Fact]
    public void FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign()
    {
        var campaign = Campaign(Node("complete", 4));
        var original = JsonSerializer.Serialize(campaign);
        var seed = CandidateAttributeGenerationTests.Seed();
        var previous = new List<string>();
        output.WriteLine($"G09-BENCH environment={RuntimeInformation.FrameworkDescription}; os={RuntimeInformation.OSDescription}; architecture={RuntimeInformation.ProcessArchitecture}; processors={Environment.ProcessorCount}; seed={seed.BatchSeed}; algorithm={seed.AlgorithmVersion}; rules={seed.RulesVersion}; catalog={seed.CatalogVersion}; template={seed.TemplateVersion}");
        foreach (var size in new[] { 1, 50, 100, 1000 })
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var clock = Stopwatch.StartNew();
            var result = CandidateBatchBuild.Generate("scale-fixture", seed, [new("r", size)], size,
                slot => CandidateBatchTests.Input(slot, campaign), (_, _) => true);
            clock.Stop();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            Assert.True(result.IsSuccess, result.Error);
            var batch = result.Value!;
            output.WriteLine(FormattableString.Invariant($"G09-BENCH requested={size}; ready={batch.Ready}; failed={size - batch.Ready}; build_ms={clock.Elapsed.TotalMilliseconds:F3}; allocated_current_thread_bytes={bytes}; profile=human-martial-level1-synthetic; evaluations=not_instrumented"));
            Assert.Equal(size, batch.Requested);
            Assert.True(batch.AllReady, string.Join(";", batch.Rows.SelectMany(row => row.Attempt.Diagnostics).Distinct()));
            Assert.Equal(size, batch.Rows.Select(row => row.Slot.CandidateId).Distinct(StringComparer.Ordinal).Count());
            var fingerprints = new List<string>();
            foreach (var row in batch.Rows)
            {
                var preview = Assert.IsType<CandidateBuildPreview>(row.Attempt.Value);
                Assert.Equal(new SheetSpent(120, 18, 2, 4), preview.Foundation.Spent);
                Assert.False(preview.HasBlockingDiagnostics);
                Assert.Equal(preview.Resources.HpMaximum, preview.Resources.CurrentHp);
                var seal = CandidateReplaySeal.Capture(preview, campaign.Id, campaign.Revision, row.Slot.CandidateId);
                Assert.True(seal.IsSuccess, seal.Error);
                fingerprints.Add(seal.Value!);
            }
            Assert.Equal(previous, fingerprints.Take(previous.Count));
            Assert.Equal(original, JsonSerializer.Serialize(campaign));
            previous = fingerprints;
        }
    }
}
