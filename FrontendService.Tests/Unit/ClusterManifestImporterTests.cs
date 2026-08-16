// FrontendService.Tests/Unit/ClusterManifestImporterTests.cs
using System.Linq;
using FrontendService.Engine;
using FrontendService.Engine.Placement;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ClusterManifestImporterTests
{
    private const string SampleManifest = """
<?xml version="1.0" encoding="utf-8"?>
<ClusterManifest xmlns="http://schemas.microsoft.com/2011/01/fabric" Name="WARP-Prod-ATE" Version="1.0">
  <Infrastructure>
    <WindowsServer>
      <NodeList>
        <Node NodeName="Node-01" IPAddressOrFQDN="10.0.0.1" NodeTypeRef="nt1" FaultDomain="fd:/AZ1/Colo-East/Row-A" UpgradeDomain="UD0" IsSeedNode="true" />
        <Node NodeName="Node-02" IPAddressOrFQDN="10.0.0.2" NodeTypeRef="nt1" FaultDomain="fd:/AZ1/Colo-East/Row-B" UpgradeDomain="UD1" />
        <Node NodeName="Node-03" IPAddressOrFQDN="10.0.0.3" NodeTypeRef="nt1" FaultDomain="fd:/AZ2/Colo-West/Row-A" UpgradeDomain="UD2" />
        <Node NodeName="Node-04" IPAddressOrFQDN="10.0.0.4" NodeTypeRef="nt1" FaultDomain="fd:/AZ3/Colo-West/Row-B" UpgradeDomain="UD0" />
      </NodeList>
    </WindowsServer>
  </Infrastructure>
</ClusterManifest>
""";

    private static ClusterManifestImporter CreateImporter()
    {
        var builder = new ClusterBuilder(new IReplicaPlacementStrategy[]
        {
            new MaxAZSpreadPlacementStrategy(),
            new PackByColoPlacementStrategy(),
            new RandomPlacementStrategy(new System.Random(1)),
        });
        return new ClusterManifestImporter(builder);
    }

    [TestMethod]
    public void ParseNodes_ReadsAllNodesAndClusterName()
    {
        var parsed = CreateImporter().ParseNodes(SampleManifest);

        Assert.AreEqual("WARP-Prod-ATE", parsed.ClusterName);
        Assert.AreEqual(4, parsed.Nodes.Count);
        Assert.IsTrue(parsed.Nodes.Any(n => n.Name == "Node-01"));
    }

    [TestMethod]
    public void ParseNodes_MapsFaultDomainToAzColoRow()
    {
        var parsed = CreateImporter().ParseNodes(SampleManifest);

        var n1 = parsed.Nodes.Single(n => n.Name == "Node-01");
        Assert.AreEqual("AZ1", n1.AZ);
        Assert.AreEqual("Colo-East", n1.Colo);
        Assert.AreEqual("Row-A", n1.Row);
    }

    [TestMethod]
    public void MapFaultDomain_FewerSegments_FallsBack()
    {
        var (az, colo, row) = ClusterManifestImporter.MapFaultDomain("fd:/AZ1", "UD5");
        Assert.AreEqual("AZ1", az);
        Assert.AreEqual("Colo-Unknown", colo);
        Assert.AreEqual("UD5", row); // Row falls back to UpgradeDomain
    }

    [TestMethod]
    public void BuildCluster_GeneratesSampleAppWithPartitionsOnRealNodes()
    {
        var importer = CreateImporter();
        var parsed = importer.ParseNodes(SampleManifest);

        var cluster = importer.BuildCluster(parsed, "MyImport", partitionCount: 4, replicaSetSize: 3);

        Assert.AreEqual(4, cluster.Nodes.Count);
        Assert.AreEqual(4, cluster.Partitions.Count);
        Assert.IsTrue(cluster.Partitions.All(p => p.Replicas.Count(r => r.IsPrimary) == 1));
        // Replicas must reference the imported nodes.
        Assert.IsTrue(cluster.Partitions
            .SelectMany(p => p.Replicas)
            .All(r => cluster.Nodes.Contains(r.Node)));
    }

    [TestMethod]
    public void BuildCluster_CapsReplicaSetToNodeCount()
    {
        var importer = CreateImporter();
        var parsed = importer.ParseNodes(SampleManifest);

        // Request 10 replicas but only 4 nodes exist — every partition caps at 4.
        var cluster = importer.BuildCluster(parsed, "X", partitionCount: 1, replicaSetSize: 10);

        Assert.IsTrue(cluster.Partitions.Count > 0);
        Assert.IsTrue(cluster.Partitions.All(p => p.Replicas.Count <= 4));
    }

    [TestMethod]
    public void BuildCluster_SpreadsReplicasAcrossAllNodes()
    {
        var importer = CreateImporter();
        var parsed = importer.ParseNodes(SampleManifest);

        var cluster = importer.BuildCluster(parsed, "Spread", partitionCount: 1, replicaSetSize: 3);

        // Per-partition rotation must cover every node (so failing any AZ shows impact).
        var hosts = cluster.Partitions
            .SelectMany(p => p.Replicas)
            .Select(r => r.Node.Name)
            .Distinct()
            .ToList();
        Assert.AreEqual(cluster.Nodes.Count, hosts.Count,
            "Every node should host at least one replica");

        // Primaries should not all sit on the same node.
        var primaryHosts = cluster.Partitions
            .Select(p => p.Replicas.First(r => r.IsPrimary).Node.Name)
            .Distinct()
            .Count();
        Assert.IsTrue(primaryHosts > 1, "Primaries should spread across nodes");
    }
}
