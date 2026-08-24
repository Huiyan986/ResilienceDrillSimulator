// FrontendService.Tests/Unit/PlacementQualityAnalyzerTests.cs
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Tests.Unit;

[TestClass]
public class PlacementQualityAnalyzerTests
{
    private static List<LayoutFinding> Analyze(Cluster cluster)
    {
        var blastRadius = new BlastRadiusAnalyzer(new FailureInjectionEngine(), new ReadinessCalculator())
            .Analyze(cluster);
        return new PlacementQualityAnalyzer().Analyze(cluster, blastRadius);
    }

    [TestMethod]
    public void SampleCluster_FlagsColoAsASinglePointOfFailure()
    {
        var findings = Analyze(SampleClusterFactory.BuildSampleCluster());

        var spof = findings.SingleOrDefault(f => f.Code == "SPOF_COLO");
        Assert.IsNotNull(spof, "Colo-East holds two of three AZs, so it must be flagged");
        Assert.AreEqual(FindingSeverity.Critical, spof!.Severity);
        Assert.IsTrue(spof.Evidence.Any(e => e.Contains("Colo-East")));
        Assert.IsFalse(string.IsNullOrWhiteSpace(spof.Recommendation));
    }

    [TestMethod]
    public void SampleCluster_FlagsReplicaConcentration()
    {
        var findings = Analyze(SampleClusterFactory.BuildSampleCluster());

        var concentration = findings.SingleOrDefault(f => f.Code == "REPLICA_CONCENTRATION");
        Assert.IsNotNull(concentration);
        Assert.AreEqual(FindingSeverity.Critical, concentration!.Severity);
        Assert.IsTrue(concentration.Evidence.Count > 0);
    }

    [TestMethod]
    public void WellSpreadCluster_HasNoCriticalFindings()
    {
        var findings = Analyze(TestClusterFactory.SinglePartitionThreeAZ());

        Assert.IsFalse(findings.Any(f => f.Severity == FindingSeverity.Critical),
            "One replica per AZ/Colo/Row cannot lose quorum to a single domain");
    }

    [TestMethod]
    public void SingleAZTopology_IsFlagged()
    {
        var n1 = new Node { Name = "N1", AZ = "AZ1", Colo = "C1", Row = "R1" };
        var n2 = new Node { Name = "N2", AZ = "AZ1", Colo = "C2", Row = "R2" };
        var cluster = new Cluster
        {
            ClusterId = "single-az",
            Nodes = new List<Node> { n1, n2 },
            Partitions = new List<Partition>()
        };

        var findings = Analyze(cluster);

        var single = findings.SingleOrDefault(f => f.Code == "SINGLE_AZ");
        Assert.IsNotNull(single);
        Assert.AreEqual(FindingSeverity.Warning, single!.Severity);
    }

    [TestMethod]
    public void IdleNodes_ReportedAsInfo()
    {
        var findings = Analyze(TestClusterFactory.NodesOnlyNoPartitions());

        var idle = findings.SingleOrDefault(f => f.Code == "IDLE_NODES");
        Assert.IsNotNull(idle);
        Assert.AreEqual(FindingSeverity.Info, idle!.Severity);
        Assert.AreEqual(3, idle.Evidence.Count);
    }

    [TestMethod]
    public void Findings_AreOrderedBySeverityDescending()
    {
        var findings = Analyze(SampleClusterFactory.BuildSampleCluster());

        for (var i = 1; i < findings.Count; i++)
        {
            Assert.IsTrue(findings[i - 1].Severity >= findings[i].Severity);
        }
    }

    [TestMethod]
    public void ComputeScore_PenalizesBySeverityAndNeverGoesNegative()
    {
        var analyzer = new PlacementQualityAnalyzer();

        Assert.AreEqual(100, analyzer.ComputeScore(new List<LayoutFinding>()));

        Assert.AreEqual(65, analyzer.ComputeScore(new List<LayoutFinding>
        {
            new() { Code = "A", Severity = FindingSeverity.Critical },
            new() { Code = "B", Severity = FindingSeverity.Warning },
            new() { Code = "C", Severity = FindingSeverity.Info },
        }));

        var manyCritical = Enumerable.Range(0, 10)
            .Select(i => new LayoutFinding { Code = $"C{i}", Severity = FindingSeverity.Critical })
            .ToList();
        Assert.AreEqual(0, analyzer.ComputeScore(manyCritical));
    }
}
