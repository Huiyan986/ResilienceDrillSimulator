// FrontendService.Tests/Unit/DrillReportGeneratorTests.cs
using System.Linq;
using FrontendService.Engine;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class DrillReportGeneratorTests
{
    [TestMethod]
    public void GenerateReport_PopulatesAllFields()
    {
        var request = new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" };

        var before = new ReadinessResult { TotalPartitions = 2, HealthyPartitions = 2, ReadinessPercent = 100 };
        var after = new ReadinessResult
        {
            TotalPartitions = 2,
            HealthyPartitions = 1,
            NoPrimaryPartitions = 1,
            ReadinessPercent = 50,
            PartitionHealthDetails =
            {
                new PartitionHealth { PartitionId = "P1", Status = PartitionHealthStatus.Healthy },
                new PartitionHealth { PartitionId = "P2", Status = PartitionHealthStatus.NoPrimary },
            }
        };
        var affected = new AffectedResult { AffectedNodes = { "Node-01" }, AffectedReplicas = { "P2/Node-01/Primary" } };
        var scope = new ResilienceScope { AZResilient = false };

        var report = new DrillReportGenerator().GenerateReport(request, before, after, affected, scope);

        Assert.IsFalse(string.IsNullOrWhiteSpace(report.Id));
        Assert.AreEqual(100, report.BeforeReadinessPercent, 0.001);
        Assert.AreEqual(50, report.AfterReadinessPercent, 0.001);
        Assert.AreEqual(1, report.ImpactedPartitions); // one non-Healthy partition
        Assert.AreSame(affected, report.AffectedResources);
        Assert.AreSame(scope, report.ResilienceAnalysis);
        Assert.AreSame(after, report.AfterReadiness);
    }

    [TestMethod]
    public void GenerateReport_NoImpact_ImpactedPartitionsZero()
    {
        var after = new ReadinessResult
        {
            TotalPartitions = 1,
            HealthyPartitions = 1,
            ReadinessPercent = 100,
            PartitionHealthDetails = { new PartitionHealth { PartitionId = "P1", Status = PartitionHealthStatus.Healthy } }
        };

        var report = new DrillReportGenerator().GenerateReport(
            new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ9" },
            after, after, new AffectedResult());

        Assert.AreEqual(0, report.ImpactedPartitions);
    }
}