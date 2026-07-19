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
    public void TestedScopeArrays_ArePopulated()
    {
        var scope = NewAnalyzer().AnalyzeResilience(TestClusterFactory.SinglePartitionThreeAZ());

        CollectionAssert.AreEquivalent(new[] { "AZ1", "AZ2", "AZ3" }, scope.TestedAZs);
        CollectionAssert.AreEquivalent(new[] { "Colo1", "Colo2", "Colo3" }, scope.TestedColos);
        CollectionAssert.AreEquivalent(new[] { "RowA", "RowB", "RowC" }, scope.TestedRows);
    }
}