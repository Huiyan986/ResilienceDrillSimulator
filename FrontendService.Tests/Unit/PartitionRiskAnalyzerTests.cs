// FrontendService.Tests/Unit/PartitionRiskAnalyzerTests.cs
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Tests.Unit;

[TestClass]
public class PartitionRiskAnalyzerTests
{
    private static Cluster ClusterAfter(Cluster cluster, FailureRequest request)
    {
        new FailureInjectionEngine().InjectFailure(cluster, request);
        return cluster;
    }

    [TestMethod]
    public void HealthyPartitionWithSpread_IsLowRisk()
    {
        var cluster = TestClusterFactory.SinglePartitionThreeAZ();

        var risk = new PartitionRiskAnalyzer().Analyze(cluster).Single();

        Assert.AreEqual(PartitionHealthStatus.Healthy, risk.Status);
        Assert.AreEqual(3, risk.AliveReplicas);
        Assert.AreEqual(2, risk.QuorumSize);
        Assert.AreEqual(1, risk.QuorumMargin);
        Assert.AreEqual(RiskLevel.Low, risk.RiskLevel);
        Assert.IsNull(risk.NextWeakestDomain);
    }

    [TestMethod]
    public void LosingThePrimaryAZ_IsHighRiskNoPrimary()
    {
        var cluster = ClusterAfter(
            TestClusterFactory.SinglePartitionThreeAZ(),
            new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });

        var risk = new PartitionRiskAnalyzer().Analyze(cluster).Single();

        Assert.AreEqual(PartitionHealthStatus.NoPrimary, risk.Status);
        Assert.IsFalse(risk.HasPrimary);
        Assert.AreEqual(RiskLevel.High, risk.RiskLevel);
        Assert.AreEqual(0, risk.QuorumMargin, "2 alive against a quorum of 2 leaves no headroom");
    }

    [TestMethod]
    public void LosingTwoOfThreeReplicas_IsCriticalQuorumLoss()
    {
        // Drop both secondaries: the primary survives, so this is quorum loss rather
        // than the NoPrimary case covered above.
        var cluster = ClusterAfter(
            TestClusterFactory.SinglePartitionThreeAZ(),
            new FailureRequest { FailureType = FailureType.Nodes, NodeNames = new List<string> { "N2", "N3" } });

        var risk = new PartitionRiskAnalyzer().Analyze(cluster).Single();

        Assert.AreEqual(PartitionHealthStatus.QuorumLost, risk.Status);
        Assert.AreEqual(RiskLevel.Critical, risk.RiskLevel);
        Assert.IsTrue(risk.QuorumMargin < 0);
    }

    [TestMethod]
    public void SurvivingReplicasSharingADomain_FlagTheNextWeakestDomain()
    {
        // Two secondaries share Colo-Shared; losing it next would break quorum.
        var n1 = new Node { Name = "N1", AZ = "AZ1", Colo = "Colo-Solo", Row = "Row-1" };
        var n2 = new Node { Name = "N2", AZ = "AZ2", Colo = "Colo-Shared", Row = "Row-2" };
        var n3 = new Node { Name = "N3", AZ = "AZ3", Colo = "Colo-Shared", Row = "Row-3" };

        var cluster = new Cluster
        {
            ClusterId = "concentrated",
            Nodes = new List<Node> { n1, n2, n3 },
            Partitions = new List<Partition>
            {
                new()
                {
                    Id = "P1",
                    ServiceName = "SvcA",
                    TargetReplicaSetSize = 3,
                    Replicas = new List<Replica>
                    {
                        new() { PartitionId = "P1", Node = n1, Role = ReplicaRole.Primary },
                        new() { PartitionId = "P1", Node = n2, Role = ReplicaRole.Secondary },
                        new() { PartitionId = "P1", Node = n3, Role = ReplicaRole.Secondary },
                    }
                }
            }
        };

        var risk = new PartitionRiskAnalyzer().Analyze(cluster).Single();

        Assert.AreEqual(PartitionHealthStatus.Healthy, risk.Status);
        Assert.AreEqual(RiskLevel.Medium, risk.RiskLevel);
        Assert.AreEqual(FaultDimension.Colo, risk.NextWeakestDimension);
        Assert.AreEqual("Colo-Shared", risk.NextWeakestDomain);
        Assert.AreEqual(2, risk.MaxSurvivingConcentration);
    }

    [TestMethod]
    public void UnderReplicatedPartition_IsHighRisk()
    {
        var n1 = new Node { Name = "N1", AZ = "AZ1", Colo = "C1", Row = "R1" };
        var n2 = new Node { Name = "N2", AZ = "AZ2", Colo = "C2", Row = "R2" };
        var n3 = new Node { Name = "N3", AZ = "AZ3", Colo = "C3", Row = "R3" };

        var cluster = new Cluster
        {
            ClusterId = "under-replicated",
            Nodes = new List<Node> { n1, n2, n3 },
            Partitions = new List<Partition>
            {
                new()
                {
                    // Target 4 but only 3 replicas placed: quorum (3) is still met, so
                    // the partition reads as healthy while running with zero headroom.
                    Id = "P1",
                    ServiceName = "SvcA",
                    TargetReplicaSetSize = 4,
                    Replicas = new List<Replica>
                    {
                        new() { PartitionId = "P1", Node = n1, Role = ReplicaRole.Primary },
                        new() { PartitionId = "P1", Node = n2, Role = ReplicaRole.Secondary },
                        new() { PartitionId = "P1", Node = n3, Role = ReplicaRole.Secondary },
                    }
                }
            }
        };

        var risk = new PartitionRiskAnalyzer().Analyze(cluster).Single();

        Assert.AreEqual(PartitionHealthStatus.Healthy, risk.Status);
        Assert.AreEqual(3, risk.PlacedReplicas);
        Assert.AreEqual(4, risk.TargetReplicaSetSize);
        Assert.AreEqual(RiskLevel.High, risk.RiskLevel);
    }

    [TestMethod]
    public void Analyze_OrdersMostAtRiskFirst()
    {
        var cluster = ClusterAfter(
            SampleClusterFactory.BuildSampleCluster(),
            new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-East" });

        var risks = new PartitionRiskAnalyzer().Analyze(cluster);

        Assert.IsTrue(risks.Count > 1);
        for (var i = 1; i < risks.Count; i++)
        {
            Assert.IsTrue(risks[i - 1].RiskLevel >= risks[i].RiskLevel, "Risks must be sorted descending");
        }
        Assert.AreEqual(RiskLevel.Critical, risks[0].RiskLevel);
    }
}
