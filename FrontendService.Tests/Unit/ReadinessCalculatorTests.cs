// FrontendService.Tests/Unit/ResilienceScopeAnalyzerTests.cs
using FrontendService.Engine;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ResilienceScopeAnalyzerTests
{
    private ResilienceScopeAnalyzer NewAnalyzer()
        => new(new FailureInjectionEngine(), new ReadinessCalculator());

    [TestMethod]
    public void NodesOnly_NoPartitions_IsResilientEverywhere()
    {
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.NodesOnlyNoPartitions());

        Assert.IsTrue(scope.AZResilient);
        Assert.IsTrue(scope.ColoResilient);
        Assert.IsTrue(scope.RowResilient);
    }

    [TestMethod]
    public void NodesOnly_NoPartitions_EveryInstanceStays100Percent()
    {
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.NodesOnlyNoPartitions());

        Assert.IsTrue(scope.AZResults.Count > 0);
        foreach (var r in scope.AZResults.Concat(scope.ColoResults).Concat(scope.RowResults))
        {
            Assert.AreEqual(100.0, r.ReadinessPercent, 0.001, $"{r.Instance} should stay 100%");
            Assert.AreEqual(0, r.ImpactedPartitions, $"{r.Instance} should impact no partitions");
        }
    }

    [TestMethod]
    public void SinglePartition_PrimaryDependency_NotResilient()
    {
        // Losing the AZ/Colo/Row that hosts the primary drops readiness below 100%,
        // and the static model performs no primary re-election.
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.SinglePartitionThreeAZ());

        Assert.IsFalse(scope.AZResilient);
        Assert.IsFalse(scope.ColoResilient);
        Assert.IsFalse(scope.RowResilient);
    }

    [TestMethod]
    public void SinglePartition_PerInstanceResults_RecordReadinessDrop()
    {
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.SinglePartitionThreeAZ());

        // Each dimension records one result per tested instance.
        Assert.AreEqual(scope.TestedAZs!.Length, scope.AZResults.Count);
        Assert.AreEqual(scope.TestedColos!.Length, scope.ColoResults.Count);
        Assert.AreEqual(scope.TestedRows!.Length, scope.RowResults.Count);

        // Losing the instance that hosts the primary drops readiness below 100% and impacts a partition.
        Assert.IsTrue(scope.AZResults.Any(r => r.ReadinessPercent < 100.0 && r.ImpactedPartitions > 0),
            "At least one AZ failure should degrade readiness.");

        foreach (var r in scope.AZResults)
        {
            Assert.IsTrue(r.TotalPartitions > 0);
            Assert.IsTrue(r.ReadinessPercent is >= 0.0 and <= 100.0);
        }
    }

    [TestMethod]
    public void TestedScopeArrays_ArePopulated()
    {
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.SinglePartitionThreeAZ());

        CollectionAssert.AreEquivalent(new[] { "AZ1", "AZ2", "AZ3" }, scope.TestedAZs);
        CollectionAssert.AreEquivalent(new[] { "Colo1", "Colo2", "Colo3" }, scope.TestedColos);
        CollectionAssert.AreEquivalent(new[] { "RowA", "RowB", "RowC" }, scope.TestedRows);
    }
}