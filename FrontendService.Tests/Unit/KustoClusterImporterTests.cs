// FrontendService.Tests/Unit/KustoClusterImporterTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FrontendService.Engine;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Tests.Unit;

/// <summary>
/// Validates the Kusto snapshot import against real exported fixture data.
/// The central assertion is parity: resilience recomputed from the imported
/// topology must match the upstream verdict for every partition.
/// </summary>
[TestClass]
public class KustoClusterImporterTests
{
    private const string FixtureCluster = "AsgardCore-Prod-asiaeast-0-058";

    private static ClusterImportResult? _cachedImport;

    /// <summary>
    /// Walks up from the test output directory to locate the repository's
    /// TestData\Kusto fixture folder.
    /// </summary>
    private static string? FindFixture(string fileName)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; current is not null && depth < 8; depth++)
        {
            var candidate = Path.Combine(current.FullName, "TestData", "Kusto", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    private static ClusterImportResult ImportFixture()
    {
        if (_cachedImport is not null)
        {
            return _cachedImport;
        }

        var path = FindFixture($"partitions-{FixtureCluster}.json");
        Assert.IsNotNull(path, $"Partition fixture for {FixtureCluster} was not found.");

        var resultSet = KustoResultSet.Parse(File.ReadAllText(path!));
        _cachedImport = new KustoClusterImporter().Import(FixtureCluster, resultSet);
        return _cachedImport;
    }

    /// <summary>
    /// Recomputes resilience using the Asgard formula:
    /// ready replicas outside the most concentrated unit must still reach quorum.
    /// </summary>
    private static bool ComputeResilient(Partition partition, Func<Node, string> unitSelector)
    {
        var ready = partition.Replicas.Where(r => r.IsBaselineReady).ToList();
        var maxInUnit = ready
            .GroupBy(r => unitSelector(r.Node), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Count())
            .DefaultIfEmpty(0)
            .Max();

        return ready.Count - maxInUnit >= partition.EffectiveQuorumSize;
    }

    [TestMethod]
    public void Import_ReadsAllPartitionsAndReplicas()
    {
        var result = ImportFixture();

        Assert.AreEqual(500, result.TotalPartitions, "Unexpected partition count.");
        Assert.AreEqual(2592, result.TotalReplicas, "Unexpected replica count.");
        Assert.AreEqual(102, result.TotalNodes, "Unexpected reverse-aggregated node count.");
        Assert.AreEqual(FixtureCluster, result.Cluster.ClusterId);
    }

    [TestMethod]
    public void Import_ReverseAggregatesNodesWithConsistentPlacement()
    {
        var result = ImportFixture();

        // Every replica must reference the shared node instance, so that marking a
        // node lost during failure injection is observed by all of its replicas.
        var nodesByName = result.Cluster.Nodes.ToDictionary(n => n.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var replica in result.Cluster.Partitions.SelectMany(p => p.Replicas))
        {
            Assert.IsTrue(
                ReferenceEquals(nodesByName[replica.Node.Name], replica.Node),
                $"Replica on {replica.Node.Name} does not share the cluster node instance.");
        }

        Assert.AreEqual(1, result.DistinctAZs, "Fixture cluster spans a single AZ.");
        Assert.AreEqual(12, result.DistinctColos, "Unexpected distinct colo count.");
        Assert.IsTrue(result.Cluster.Nodes.All(n => !string.IsNullOrEmpty(n.NodeType)));
    }

    [TestMethod]
    public void Import_LeavesAllNodesAliveAtBaseline()
    {
        var result = ImportFixture();

        // Baseline production damage must never be represented as IsLost, which is
        // owned exclusively by the failure injection engine.
        Assert.IsTrue(
            result.Cluster.Nodes.All(n => !n.IsLost),
            "Imported nodes must start alive so drill impact is attributable.");
    }

    [TestMethod]
    public void Import_ParsesCompositeReplicaState()
    {
        var result = ImportFixture();
        var replicas = result.Cluster.Partitions.SelectMany(p => p.Replicas).ToList();

        Assert.AreEqual(2472, replicas.Count(r => r.Status == ReplicaStatus.Ready));
        Assert.AreEqual(120, replicas.Count(r => r.Status == ReplicaStatus.Dropped));
        Assert.AreEqual(120, result.NotReadyReplicas);

        Assert.IsTrue(
            replicas.Where(r => r.Status == ReplicaStatus.Dropped)
                    .All(r => r.HostNodeStatus == NodeStatus.Down),
            "Dropped replicas in the fixture are reported on Down nodes.");
    }

    [TestMethod]
    public void Import_ReadyReplicaCountMatchesUpstreamTotal()
    {
        var result = ImportFixture();

        foreach (var partition in result.Cluster.Partitions)
        {
            var ready = partition.Replicas.Count(r => r.IsBaselineReady);
            Assert.AreEqual(
                partition.ImportedResilience!.TotalReadyReplicas,
                ready,
                $"Ready replica count mismatch for partition {partition.Id}.");
        }
    }

    [TestMethod]
    public void Import_ExcludesBaselineUnavailablePartitionsFromDrill()
    {
        var result = ImportFixture();

        // The fixture contains 24 partitions in the Deleting state, all unavailable.
        Assert.AreEqual(24, result.ExcludedPartitions);
        Assert.AreEqual(
            24,
            result.Cluster.Partitions.Count(p => p.Status == PartitionStatus.Deleting));
        Assert.IsTrue(
            result.Cluster.Partitions
                .Where(p => p.Status == PartitionStatus.Deleting)
                .All(p => !p.ParticipatesInDrill));
    }

    [TestMethod]
    public void Import_UsesUpstreamQuorumSize()
    {
        var result = ImportFixture();

        Assert.IsTrue(
            result.Cluster.Partitions.All(p => p.QuorumSize > 0),
            "Every imported partition must carry an authoritative quorum size.");

        // EffectiveQuorumSize must prefer the upstream value over the derived one.
        Assert.IsTrue(
            result.Cluster.Partitions.All(p => p.EffectiveQuorumSize == p.QuorumSize),
            "Imported partitions must use the upstream quorum size, not a derived value.");

        // In this fixture the upstream quorum happens to coincide with the naive
        // majority of the target replica set size for every observed shape
        // (T/M/Q of 1/1/1, 5/3/3, 7/3/4, 7/5/4). That agreement is incidental:
        // MinReplicaSetSize varies independently of quorum (7/3/4 vs 7/5/4), so the
        // upstream value remains the authoritative input rather than a redundant one.
        Assert.IsTrue(
            result.Cluster.Partitions.Any(p => p.MinReplicaSetSize != p.TargetReplicaSetSize / 2 + 1),
            "Fixture should contain partitions whose min replica set size is independent of quorum.");
    }

    [TestMethod]
    public void Import_ColoResilienceMatchesUpstreamGroundTruth()
    {
        AssertParity(FailureType.Colo, n => n.Colo);
    }

    [TestMethod]
    public void Import_RowResilienceMatchesUpstreamGroundTruth()
    {
        AssertParity(FailureType.Row, n => n.Row);
    }

    [TestMethod]
    public void Import_AZResilienceMatchesUpstreamGroundTruth()
    {
        AssertParity(FailureType.AZ, n => n.AZ);
    }

    private static void AssertParity(FailureType scope, Func<Node, string> unitSelector)
    {
        var result = ImportFixture();
        var mismatches = new List<string>();

        foreach (var partition in result.Cluster.Partitions)
        {
            var expected = partition.ImportedResilience!.IsResilientFor(scope);
            var actual = ComputeResilient(partition, unitSelector);

            if (expected != actual)
            {
                mismatches.Add($"{partition.Id} ({partition.ServiceName}): expected {expected}, computed {actual}");
            }
        }

        Assert.AreEqual(
            0,
            mismatches.Count,
            $"{scope} resilience parity failed for {mismatches.Count}/{result.TotalPartitions} partitions:{Environment.NewLine}" +
            string.Join(Environment.NewLine, mismatches.Take(10)));
    }

    [TestMethod]
    public void Import_MaxPartitionsGuardTruncatesAndWarns()
    {
        var path = FindFixture($"partitions-{FixtureCluster}.json");
        Assert.IsNotNull(path);

        var resultSet = KustoResultSet.Parse(File.ReadAllText(path!));
        var result = new KustoClusterImporter().Import(FixtureCluster, resultSet, maxPartitions: 10);

        Assert.AreEqual(10, result.TotalPartitions);
        Assert.IsTrue(result.Warnings.Any(w => w.Contains("truncated")));
    }
}
