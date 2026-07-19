// FrontendService.Tests/Unit/FailureInjectionEngineTests.cs
using System.Linq;
using FrontendService.Data;
using FrontendService.Engine;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class FailureInjectionEngineTests
{
    private static Cluster Sample() => new SampleClusterProvider().GetCluster();

    [TestMethod]
    public void InjectFailure_AZ_MarksAllNodesInThatAZ()
    {
        var cluster = Sample();
        var engine = new FailureInjectionEngine();

        var result = engine.InjectFailure(cluster, new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });

        var az1Nodes = cluster.Nodes.Where(n => n.AZ == "AZ1").ToList();
        Assert.IsTrue(az1Nodes.All(n => n.IsLost), "All AZ1 nodes should be lost");
        Assert.IsTrue(cluster.Nodes.Where(n => n.AZ != "AZ1").All(n => !n.IsLost), "Other AZs stay healthy");
        CollectionAssert.AreEquivalent(az1Nodes.Select(n => n.Name).ToList(), result.AffectedNodes);
        Assert.IsTrue(result.AffectedReplicas.Count > 0);
    }

    [TestMethod]
    public void InjectFailure_Colo_MarksNodesInThatColo()
    {
        var cluster = Sample();
        var engine = new FailureInjectionEngine();

        engine.InjectFailure(cluster, new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-West" });

        Assert.IsTrue(cluster.Nodes.Where(n => n.Colo == "Colo-West").All(n => n.IsLost));
        Assert.IsTrue(cluster.Nodes.Where(n => n.Colo != "Colo-West").All(n => !n.IsLost));
    }

    [TestMethod]
    public void InjectFailure_Row_MarksNodesInThatRow()
    {
        var cluster = Sample();
        var engine = new FailureInjectionEngine();

        engine.InjectFailure(cluster, new FailureRequest { FailureType = FailureType.Row, Failure = "Row-A" });

        Assert.IsTrue(cluster.Nodes.Where(n => n.Row == "Row-A").All(n => n.IsLost));
        Assert.IsTrue(cluster.Nodes.Where(n => n.Row != "Row-A").All(n => !n.IsLost));
    }

    [TestMethod]
    public void InjectFailure_Nodes_MarksOnlyNamedNodes()
    {
        var cluster = Sample();
        var engine = new FailureInjectionEngine();

        var result = engine.InjectFailure(cluster, new FailureRequest
        {
            FailureType = FailureType.Nodes,
            NodeNames = new() { "Node-01", "Node-05" }
        });

        CollectionAssert.AreEquivalent(new[] { "Node-01", "Node-05" }, result.AffectedNodes);
        Assert.IsTrue(cluster.Nodes.Where(n => n.Name is "Node-01" or "Node-05").All(n => n.IsLost));
        Assert.AreEqual(2, cluster.Nodes.Count(n => n.IsLost));
    }

    [TestMethod]
    public void InjectFailure_UnknownTarget_AffectsNothing()
    {
        var cluster = Sample();
        var engine = new FailureInjectionEngine();

        var result = engine.InjectFailure(cluster, new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ-DoesNotExist" });

        Assert.AreEqual(0, result.AffectedNodes.Count);
        Assert.AreEqual(0, result.AffectedReplicas.Count);
        Assert.IsTrue(cluster.Nodes.All(n => !n.IsLost));
    }
}