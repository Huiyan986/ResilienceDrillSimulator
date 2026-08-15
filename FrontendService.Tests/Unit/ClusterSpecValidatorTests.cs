// FrontendService.Tests/Unit/ClusterSpecValidatorTests.cs
using FrontendService.Engine;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ClusterSpecValidatorTests
{
    private readonly ClusterSpecValidator _validator = new();

    private static ClusterSpec ValidSpec() => new()
    {
        Name = "T1",
        NodeGroups = new()
        {
            new NodeGroupSpec { AZ = "AZ1", Colo = "C1", Row = "R1", Count = 3 },
        },
        Applications = new()
        {
            new AppSpec { ServiceName = "Svc", PartitionCount = 1, TargetReplicaSetSize = 3 },
        },
    };

    [TestMethod]
    public void Validate_ValidSpec_Passes()
    {
        Assert.IsTrue(_validator.Validate(ValidSpec()).IsValid);
    }

    [TestMethod]
    public void Validate_MissingName_Fails()
    {
        var spec = ValidSpec();
        spec.Name = "";
        Assert.IsFalse(_validator.Validate(spec).IsValid);
    }

    [TestMethod]
    public void Validate_NoNodes_Fails()
    {
        var spec = ValidSpec();
        spec.NodeGroups.Clear();
        Assert.IsFalse(_validator.Validate(spec).IsValid);
    }

    [TestMethod]
    public void Validate_NoApplications_Fails()
    {
        var spec = ValidSpec();
        spec.Applications.Clear();
        Assert.IsFalse(_validator.Validate(spec).IsValid);
    }

    [TestMethod]
    public void Validate_NonPositiveCounts_Fail()
    {
        var spec = ValidSpec();
        spec.Applications[0].PartitionCount = 0;
        spec.Applications[0].TargetReplicaSetSize = 0;
        Assert.IsFalse(_validator.Validate(spec).IsValid);
    }

    [TestMethod]
    public void Validate_ManualPlacementWithUnknownNode_Fails()
    {
        var spec = ValidSpec();
        spec.Applications[0].Strategy = PlacementStrategy.Manual;
        spec.Applications[0].ManualPlacements.Add(
            new ManualPlacement { PartitionId = "Svc-P01", NodeNames = new() { "no-such-node" } });

        var result = _validator.Validate(spec);
        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors.Exists(e => e.Contains("unknown node")));
    }

    [TestMethod]
    public void Validate_DuplicateServiceName_Fails()
    {
        var spec = ValidSpec();
        spec.Applications.Add(new AppSpec { ServiceName = "Svc", PartitionCount = 1, TargetReplicaSetSize = 3 });
        Assert.IsFalse(_validator.Validate(spec).IsValid);
    }
}
