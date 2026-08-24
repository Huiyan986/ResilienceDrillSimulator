// FrontendService.Tests/Unit/DrillAnalystTests.cs
using System.Text.Json;
using System.Threading.Tasks;
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using FrontendService.Services.Ai;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Tests.Unit;

[TestClass]
public class DrillAnalystTests
{
    private static DrillAnalysisContext BuildContext(FailureRequest request)
    {
        var injection = new FailureInjectionEngine();
        var readiness = new ReadinessCalculator();

        var cluster = SampleClusterFactory.BuildSampleCluster();
        var before = readiness.CalculateReadiness(cluster);
        var affected = injection.InjectFailure(cluster, request);
        var after = readiness.CalculateReadiness(cluster);

        var report = new DrillReportGenerator().GenerateReport(request, before, after, affected);

        var builder = new DrillInsightBuilder(
            new BlastRadiusAnalyzer(injection, readiness),
            new PartitionRiskAnalyzer(),
            new PlacementQualityAnalyzer());

        var baseline = SampleClusterFactory.CloneCluster(cluster);
        var insight = builder.BuildFacts(report.Id, baseline, cluster);

        return new DrillAnalysisContext(report, insight);
    }

    [TestMethod]
    public void InsightBuilder_PopulatesAllFactSections()
    {
        var context = BuildContext(new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-East" });
        var insight = context.Insight;

        Assert.AreEqual(context.Report.Id, insight.ReportId);
        Assert.AreEqual(12, insight.TotalNodes);
        Assert.AreEqual(8, insight.TotalPartitions);
        Assert.IsTrue(insight.DomainImpacts.Count > 0);
        Assert.AreEqual(8, insight.PartitionRisks.Count);
        Assert.IsTrue(insight.Findings.Count > 0);
        Assert.IsTrue(insight.LayoutScore is >= 0 and <= 100);
    }

    [TestMethod]
    public async Task RuleBasedAnalyst_ProducesCompleteNarrative()
    {
        var context = BuildContext(new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-East" });

        var analysis = await new RuleBasedDrillAnalyst().AnalyzeAsync(context);

        Assert.AreEqual(RuleBasedDrillAnalyst.ProviderName, analysis.Provider);
        Assert.IsTrue(analysis.IsFallback);
        Assert.IsNull(analysis.Model);
        Assert.IsFalse(string.IsNullOrWhiteSpace(analysis.Summary));
        Assert.IsFalse(string.IsNullOrWhiteSpace(analysis.RootCause));
        Assert.IsTrue(analysis.RecoverySteps.Count > 0);
        Assert.IsTrue(analysis.Optimizations.Count > 0);
        Assert.IsTrue(analysis.RecoverySteps.All(s => !string.IsNullOrWhiteSpace(s.Title)));
    }

    [TestMethod]
    public async Task RuleBasedAnalyst_QuorumLoss_RecoveryMentionsQuorumRestore()
    {
        var context = BuildContext(new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-East" });

        var analysis = await new RuleBasedDrillAnalyst().AnalyzeAsync(context);

        Assert.IsTrue(analysis.RecoverySteps.Any(s => s.Title.Contains("quorum", StringComparison.OrdinalIgnoreCase)),
            "A quorum-loss drill must produce a quorum restore step");
        Assert.IsTrue(analysis.RootCause.Contains("quorum", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task RuleBasedAnalyst_NoDegradation_ReportsCleanRootCause()
    {
        var context = BuildContext(new FailureRequest
        {
            FailureType = FailureType.Nodes,
            NodeNames = new List<string> { "Node-12" }
        });

        var analysis = await new RuleBasedDrillAnalyst().AnalyzeAsync(context);

        Assert.IsTrue(context.Insight.PartitionRisks.All(r => r.Status == PartitionHealthStatus.Healthy));
        Assert.IsFalse(string.IsNullOrWhiteSpace(analysis.RootCause));
        Assert.IsTrue(analysis.RootCause.Contains("No partition was degraded", StringComparison.Ordinal));
    }

    [TestMethod]
    public void DescribeScenario_CoversEveryFailureType()
    {
        Assert.AreEqual("loss of AZ 'AZ1'",
            RuleBasedDrillAnalyst.DescribeScenario(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" }));

        Assert.IsTrue(RuleBasedDrillAnalyst
            .DescribeScenario(new FailureRequest { FailureType = FailureType.Nodes, NodeNames = new List<string> { "N1", "N2" } })
            .Contains("N1, N2"));

        Assert.IsFalse(string.IsNullOrWhiteSpace(RuleBasedDrillAnalyst.DescribeScenario(null!)));
    }

    [TestMethod]
    public void PromptBuilder_EmitsValidJsonFactsWithoutRawTopology()
    {
        var context = BuildContext(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });

        var json = new DrillAnalysisPromptBuilder().BuildFactsJson(context);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.AreEqual(12, root.GetProperty("totalNodes").GetInt32());
        Assert.IsTrue(root.GetProperty("domainImpacts").GetArrayLength() > 0);
        Assert.IsTrue(root.GetProperty("partitionRisks").GetArrayLength() > 0);
        Assert.IsTrue(root.GetProperty("findings").GetArrayLength() > 0);

        // Only aggregated facts are sent — no node list, so the payload stays bounded.
        Assert.IsFalse(root.TryGetProperty("nodes", out _));
        Assert.IsFalse(root.TryGetProperty("partitions", out _));
    }

    [TestMethod]
    public void PromptBuilder_TruncatesLargeFactSets()
    {
        var context = BuildContext(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });
        for (var i = 0; i < 50; i++)
        {
            context.Insight.PartitionRisks.Add(new PartitionRisk { PartitionId = $"Filler-{i}" });
        }

        var json = new DrillAnalysisPromptBuilder().BuildFactsJson(context);

        using var doc = JsonDocument.Parse(json);
        Assert.AreEqual(DrillAnalysisPromptBuilder.MaxPartitions,
            doc.RootElement.GetProperty("partitionRisks").GetArrayLength());
        Assert.IsTrue(doc.RootElement.GetProperty("truncated").GetBoolean());
    }

    [TestMethod]
    public void PromptBuilder_SystemPromptForbidsInventedNumbers()
    {
        var prompt = new DrillAnalysisPromptBuilder().BuildSystemPrompt();

        Assert.IsTrue(prompt.Contains("never compute", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(prompt.Contains("JSON", StringComparison.OrdinalIgnoreCase));
    }
}
