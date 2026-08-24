// FrontendService.Tests/Unit/BlastRadiusAnalyzerTests.cs
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Tests.Unit;

[TestClass]
public class BlastRadiusAnalyzerTests
{
    private static BlastRadiusAnalyzer NewAnalyzer()
        => new(new FailureInjectionEngine(), new ReadinessCalculator());

    [TestMethod]
    public void Analyze_CoversEveryAZColoAndRow()
    {
        var cluster = SampleClusterFactory.BuildSampleCluster();

        var impacts = NewAnalyzer().Analyze(cluster);

        var azs = impacts.Where(i => i.Dimension == FaultDimension.AZ).Select(i => i.Value).ToList();
        var colos = impacts.Where(i => i.Dimension == FaultDimension.Colo).Select(i => i.Value).ToList();
        var rows = impacts.Where(i => i.Dimension == FaultDimension.Row).Select(i => i.Value).ToList();

        CollectionAssert.AreEquivalent(new[] { "AZ1", "AZ2", "AZ3" }, azs);
        CollectionAssert.AreEquivalent(new[] { "Colo-East", "Colo-West" }, colos);
        CollectionAssert.AreEquivalent(new[] { "Row-A", "Row-B", "Row-C", "Row-D" }, rows);
    }

    [TestMethod]
    public void Analyze_SortsMostDamagingDomainFirst()
    {
        var cluster = SampleClusterFactory.BuildSampleCluster();

        var impacts = NewAnalyzer().Analyze(cluster);

        // Colo-East spans AZ1+AZ2 (8 of 12 nodes), so it strips 2 of 3 replicas from
        // every partition and is by far the worst single domain to lose.
        Assert.AreEqual(FaultDimension.Colo, impacts[0].Dimension);
        Assert.AreEqual("Colo-East", impacts[0].Value);
        Assert.AreEqual(0.0, impacts[0].ReadinessAfterPercent, 0.001, "No partition survives Colo-East");
        Assert.IsTrue(impacts[0].IsSinglePointOfFailure);
    }

    [TestMethod]
    public void Analyze_CountsNodesReplicasAndPrimariesInDomain()
    {
        var cluster = SampleClusterFactory.BuildSampleCluster();

        var az1 = NewAnalyzer().Analyze(cluster)
            .Single(i => i.Dimension == FaultDimension.AZ && i.Value == "AZ1");

        Assert.AreEqual(4, az1.NodesInDomain, "AZ1 hosts Node-01..Node-04");
        // Losing AZ1 removes one replica from several partitions but never a quorum
        // (target 3, quorum 2, replicas spread one per AZ).
        Assert.AreEqual(0, az1.PartitionsQuorumLost);
        Assert.IsTrue(az1.PartitionsNoPrimary > 0, "AZ1 hosts primaries, so failover is required");
        Assert.IsTrue(az1.PrimariesInDomain > 0);
        Assert.IsTrue(az1.ReplicasInDomain >= az1.PrimariesInDomain);
    }

    [TestMethod]
    public void Analyze_IgnoresPreExistingFailuresInTheBaseline()
    {
        var cluster = SampleClusterFactory.BuildSampleCluster();
        // A previous drill left nodes marked as lost; the blast radius must still be
        // computed from a pristine baseline.
        foreach (var node in cluster.Nodes.Where(n => n.AZ == "AZ2"))
        {
            node.IsLost = true;
        }

        var impacts = NewAnalyzer().Analyze(cluster);
        var az1 = impacts.Single(i => i.Dimension == FaultDimension.AZ && i.Value == "AZ1");

        Assert.AreEqual(0, az1.PartitionsQuorumLost,
            "AZ2's stale IsLost flags must not leak into the AZ1 scenario");
    }

    [TestMethod]
    public void Analyze_NoPartitions_NoDomainIsASinglePointOfFailure()
    {
        var impacts = NewAnalyzer().Analyze(TestClusterFactory.NodesOnlyNoPartitions());

        Assert.IsTrue(impacts.Count > 0);
        Assert.IsTrue(impacts.All(i => !i.IsSinglePointOfFailure));
        Assert.IsTrue(impacts.All(i => i.ReadinessAfterPercent == 100.0));
    }

    [TestMethod]
    public void Analyze_EmptyCluster_ReturnsNoImpacts()
    {
        var impacts = NewAnalyzer().Analyze(new Cluster());

        Assert.AreEqual(0, impacts.Count);
    }
}
