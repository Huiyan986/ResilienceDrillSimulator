// FrontendService.Tests/Unit/WriteQuorumAtRiskTests.cs
using FrontendService.Engine;
using FrontendService.Engine.Placement;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

/// <summary>
/// Covers phase 14.1: partitions that keep a primary and read quorum but fall
/// below their configured MinReplicaSetSize are reported as
/// <see cref="PartitionHealthStatus.WriteQuorumAtRisk"/> rather than Healthy,
/// because Service Fabric refuses writes in that state.
/// </summary>
[TestClass]
public class WriteQuorumAtRiskTests
{
    private static Node NewNode(string name, bool isLost = false)
        => new() { Name = name, AZ = "az1", Colo = "colo1", Row = "row1", IsLost = isLost };

    /// <summary>
    /// Builds a single-partition cluster where the first <paramref name="lostCount"/>
    /// secondaries are on lost nodes. The primary is always on a surviving node
    /// unless <paramref name="losePrimary"/> is set.
    /// </summary>
    private static Cluster BuildCluster(
        int targetReplicaSetSize,
        int minReplicaSetSize,
        int quorumSize,
        int lostCount,
        bool losePrimary = false)
    {
        var partition = new Partition
        {
            Id = "P01",
            ServiceName = "Svc",
            TargetReplicaSetSize = targetReplicaSetSize,
            MinReplicaSetSize = minReplicaSetSize,
            QuorumSize = quorumSize
        };

        var cluster = new Cluster { ClusterId = "test" };

        for (int i = 0; i < targetReplicaSetSize; i++)
        {
            var isPrimary = i == 0;

            // Secondaries are killed from the end of the list so the primary keeps
            // its node unless the caller explicitly asks to lose it.
            var isLost = losePrimary && isPrimary
                || !isPrimary && i > targetReplicaSetSize - 1 - lostCount;

            var node = NewNode($"n{i}", isLost);
            cluster.Nodes.Add(node);

            partition.Replicas.Add(new Replica
            {
                PartitionId = partition.Id,
                Node = node,
                Role = isPrimary ? ReplicaRole.Primary : ReplicaRole.Secondary
            });
        }

        cluster.Partitions.Add(partition);
        return cluster;
    }

    private static PartitionHealth AssessSingle(Cluster cluster)
        => new ReadinessCalculator().CalculateReadiness(cluster).PartitionHealthDetails.Single();

    // ---- The bug this phase fixes -------------------------------------------------

    [TestMethod]
    public void TRS4_MinRS3_LoseOneReplica_IsWriteQuorumAtRisk_NotHealthy()
    {
        // 4 replicas, quorum 3, min 3. Losing one leaves 3 alive: read quorum holds
        // (3 >= 3) but the replica set is exactly at min, still writable.
        // Losing a second leaves 2: below both. The interesting case is a config
        // where quorum < min, which is what MinReplicaSetSize=4 models below.
        // Here we model the real reported shape: quorum 3, min 4.
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 4, quorumSize: 3, lostCount: 1);

        var health = AssessSingle(cluster);

        Assert.AreEqual(PartitionHealthStatus.WriteQuorumAtRisk, health.Status,
            "3 alive >= quorum 3 but < min 4 means reads work and writes do not.");
        Assert.IsTrue(health.HasPrimary);
        Assert.AreEqual(3, health.AliveReplicas);
    }

    [TestMethod]
    public void WriteQuorumAtRisk_IsNotCountedAsHealthy_AndLowersReadiness()
    {
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 4, quorumSize: 3, lostCount: 1);

        var result = new ReadinessCalculator().CalculateReadiness(cluster);

        Assert.AreEqual(0, result.HealthyPartitions);
        Assert.AreEqual(1, result.WriteQuorumAtRiskPartitions);
        Assert.AreEqual(0, result.NoPrimaryPartitions);
        Assert.AreEqual(0, result.QuorumLostPartitions);
        Assert.AreEqual(0.0, result.ReadinessPercent, 0.001,
            "A read-only partition must not count toward readiness.");
    }

    // ---- Boundaries ---------------------------------------------------------------

    [TestMethod]
    public void AliveExactlyAtMinReplicaSetSize_StaysHealthy()
    {
        // 4 replicas, min 3, quorum 3, lose one => 3 alive == min => still writable.
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 3, quorumSize: 3, lostCount: 1);

        Assert.AreEqual(PartitionHealthStatus.Healthy, AssessSingle(cluster).Status);
    }

    [TestMethod]
    public void BelowReadQuorum_IsQuorumLost_NotWriteQuorumAtRisk()
    {
        // Quorum loss is the more severe verdict and must win over the write check.
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 4, quorumSize: 3, lostCount: 2);

        Assert.AreEqual(PartitionHealthStatus.QuorumLost, AssessSingle(cluster).Status);
    }

    [TestMethod]
    public void PrimaryLost_IsNoPrimary_EvenWhenBelowMinReplicaSetSize()
    {
        // 5 replicas, quorum 3, min 5. Losing only the primary leaves 4 alive:
        // below min, but the missing primary is the headline problem.
        var cluster = BuildCluster(
            targetReplicaSetSize: 5, minReplicaSetSize: 5, quorumSize: 3,
            lostCount: 0, losePrimary: true);

        var health = AssessSingle(cluster);

        Assert.AreEqual(PartitionHealthStatus.NoPrimary, health.Status);
        Assert.IsFalse(health.HasPrimary);
    }

    // ---- Backward compatibility ---------------------------------------------------

    [TestMethod]
    public void MinReplicaSetSizeUnknown_SkipsCheck_PreservesLegacyBehaviour()
    {
        // MinReplicaSetSize = 0 is how synthetic topologies and older snapshots look.
        // The write check must be skipped entirely rather than treating 0 as a bound.
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 0, quorumSize: 3, lostCount: 1);

        var result = new ReadinessCalculator().CalculateReadiness(cluster);

        Assert.AreEqual(PartitionHealthStatus.Healthy, result.PartitionHealthDetails.Single().Status);
        Assert.AreEqual(0, result.WriteQuorumAtRiskPartitions);
        Assert.AreEqual(100.0, result.ReadinessPercent, 0.001);
    }

    [TestMethod]
    public void ClusterBuilder_SyntheticMinReplicaSetSize_NeverExceedsQuorum()
    {
        // Guards the zero-regression promise: if the synthetic default were ever
        // raised above the effective quorum, generated clusters would start
        // reporting WriteQuorumAtRisk and every existing expectation would shift.
        var builder = new ClusterBuilder(new IReplicaPlacementStrategy[]
        {
            new MaxAZSpreadPlacementStrategy(),
            new PackByColoPlacementStrategy(),
            new RandomPlacementStrategy(new System.Random(1)),
        });
        var spec = new ClusterSpec
        {
            Name = "synthetic",
            DefaultStrategy = PlacementStrategy.MaxAZSpread,
            NodeGroups = { new NodeGroupSpec { AZ = "az1", Colo = "c1", Row = "r1", Count = 6 } },
            Applications =
            {
                new AppSpec { ServiceName = "S3", PartitionCount = 1, TargetReplicaSetSize = 3 },
                new AppSpec { ServiceName = "S4", PartitionCount = 1, TargetReplicaSetSize = 4 },
                new AppSpec { ServiceName = "S5", PartitionCount = 1, TargetReplicaSetSize = 5 }
            }
        };

        var cluster = builder.Build(spec);

        Assert.IsTrue(cluster.Partitions.Count > 0);
        foreach (var p in cluster.Partitions)
        {
            Assert.IsTrue(p.MinReplicaSetSize > 0, $"{p.Id} should carry a synthetic minimum.");
            Assert.IsTrue(p.MinReplicaSetSize <= p.EffectiveQuorumSize,
                $"{p.Id}: min {p.MinReplicaSetSize} must not exceed quorum {p.EffectiveQuorumSize}.");
        }
    }

    // ---- Diagnostics --------------------------------------------------------------

    [TestMethod]
    public void PartitionHealth_ExposesQuorumInputsUsedForTheVerdict()
    {
        var cluster = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 4, quorumSize: 3, lostCount: 1);

        var health = AssessSingle(cluster);

        Assert.AreEqual(4, health.TotalReplicas);
        Assert.AreEqual(3, health.AliveReplicas);
        Assert.AreEqual(1, health.LostReplicas);
        Assert.AreEqual(3, health.EffectiveQuorumSize, "Authoritative QuorumSize wins over the majority rule.");
        Assert.AreEqual(4, health.MinReplicaSetSize);
    }

    [TestMethod]
    public void EffectiveQuorumSize_FallsBackToMajority_WhenSnapshotHasNone()
    {
        var cluster = BuildCluster(
            targetReplicaSetSize: 5, minReplicaSetSize: 0, quorumSize: 0, lostCount: 0);

        Assert.AreEqual(3, AssessSingle(cluster).EffectiveQuorumSize, "5/2 + 1 = 3");
    }

    // ---- Clone fidelity (regression found while implementing 14.1) ----------------

    [TestMethod]
    public void CloneCluster_PreservesQuorumMetadata()
    {
        // ResilienceScopeAnalyzer clones the cluster for every scope probe. If the
        // clone dropped QuorumSize/MinReplicaSetSize, scope verdicts would silently
        // use the synthetic majority rule and disagree with the drill result.
        var source = BuildCluster(
            targetReplicaSetSize: 4, minReplicaSetSize: 4, quorumSize: 3, lostCount: 0);

        var clone = SampleClusterFactory.CloneCluster(source);
        var cloned = clone.Partitions.Single();

        Assert.AreEqual(4, cloned.MinReplicaSetSize);
        Assert.AreEqual(3, cloned.QuorumSize);
        Assert.AreEqual(3, cloned.EffectiveQuorumSize);
    }

    [TestMethod]
    public void ResilienceScope_HonoursMinReplicaSetSize_ForImportedPartitions()
    {
        // Three AZs, one replica each plus a fourth on az1, quorum 3, min 4.
        // Losing any AZ leaves at most 3 alive => below min => not resilient.
        var partition = new Partition
        {
            Id = "P01",
            ServiceName = "Svc",
            TargetReplicaSetSize = 4,
            MinReplicaSetSize = 4,
            QuorumSize = 3
        };

        var cluster = new Cluster { ClusterId = "imported" };
        var azs = new[] { "az1", "az2", "az3", "az1" };
        for (int i = 0; i < azs.Length; i++)
        {
            var node = new Node { Name = $"n{i}", AZ = azs[i], Colo = $"colo{i}", Row = $"row{i}" };
            cluster.Nodes.Add(node);
            partition.Replicas.Add(new Replica
            {
                PartitionId = partition.Id,
                Node = node,
                Role = i == 0 ? ReplicaRole.Primary : ReplicaRole.Secondary
            });
        }

        cluster.Partitions.Add(partition);

        var scope = new ResilienceScopeAnalyzer(new FailureInjectionEngine(), new ReadinessCalculator())
            .AnalyzeResilience(cluster);

        Assert.IsFalse(scope.AZResilient,
            "Every AZ loss pushes the replica set below MinReplicaSetSize.");
    }
}
