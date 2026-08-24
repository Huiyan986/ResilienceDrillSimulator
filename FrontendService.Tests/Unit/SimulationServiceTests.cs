// FrontendService.Tests/Unit/SimulationServiceTests.cs
using System.Collections.Generic;
using System.Threading.Tasks;
using FrontendService.Data;
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using FrontendService.Services;
using FrontendService.Services.Ai;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Tests.Unit;

[TestClass]
public class SimulationServiceTests
{
    private static SimulationService CreateService(
        FakeClusterStore clusterStore,
        FakeReportStore reportStore)
    {
        var injection = new FailureInjectionEngine();
        var readiness = new ReadinessCalculator();
        var scope = new ResilienceScopeAnalyzer(injection, readiness);
        var generator = new DrillReportGenerator();
        var cache = new SimulationMemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCache(
            new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()));
        var insightBuilder = new DrillInsightBuilder(
            new BlastRadiusAnalyzer(injection, readiness),
            new PartitionRiskAnalyzer(),
            new PlacementQualityAnalyzer());
        var analyst = new RuleBasedDrillAnalyst();

        return new SimulationService(
            clusterStore, reportStore, injection, readiness, scope, generator, cache, insightBuilder, analyst);
    }

    [TestMethod]
    public async Task RunSimulation_ReadsBaselineFromClusterStore()
    {
        var clusterStore = new FakeClusterStore();
        var reportStore = new FakeReportStore();
        var service = CreateService(clusterStore, reportStore);

        await service.RunSimulationAsync(new FailureRequest
        {
            FailureType = FailureType.AZ,
            Failure = "AZ1"
        });

        Assert.IsTrue(clusterStore.GetCalls >= 1, "Baseline cluster should be read from the store");
    }

    [TestMethod]
    public async Task RunSimulation_PersistsReportToReportStore()
    {
        var clusterStore = new FakeClusterStore();
        var reportStore = new FakeReportStore();
        var service = CreateService(clusterStore, reportStore);

        var report = await service.RunSimulationAsync(new FailureRequest
        {
            FailureType = FailureType.AZ,
            Failure = "AZ1"
        });

        Assert.IsNotNull(report);
        var stored = await reportStore.GetReportAsync(report.Id);
        Assert.IsNotNull(stored, "Report should be persisted to the report store");
    }

    [TestMethod]
    public async Task GetReport_ReadsFromReportStore()
    {
        var clusterStore = new FakeClusterStore();
        var reportStore = new FakeReportStore();
        var service = CreateService(clusterStore, reportStore);
        await reportStore.SaveReportAsync(new DrillReport { Id = "seed-report" });

        var loaded = await service.GetReportAsync("seed-report");

        Assert.IsNotNull(loaded);
        Assert.AreEqual("seed-report", loaded!.Id);
    }

    private sealed class FakeClusterStore : IClusterStore
    {
        public int GetCalls { get; private set; }

        public Task<Cluster> GetClusterAsync()
        {
            GetCalls++;
            return Task.FromResult(SampleClusterFactory.BuildSampleCluster());
        }

        public Task SaveClusterAsync(Cluster cluster) => Task.CompletedTask;

        public Task<IReadOnlyList<string>> ListTopologyNamesAsync() =>
            Task.FromResult((IReadOnlyList<string>)new List<string>());
        public Task<Cluster?> GetTopologyAsync(string name) => Task.FromResult<Cluster?>(null);
        public Task SaveTopologyAsync(string name, Cluster cluster) => Task.CompletedTask;
        public Task DeleteTopologyAsync(string name) => Task.CompletedTask;
        public Task SetActiveTopologyAsync(string name) => Task.CompletedTask;
    }

    private sealed class FakeReportStore : IReportStore
    {
        private readonly Dictionary<string, DrillReport> _reports = new();

        public Task SaveReportAsync(DrillReport report)
        {
            _reports[report.Id] = report;
            return Task.CompletedTask;
        }

        public Task<DrillReport?> GetReportAsync(string id)
        {
            _reports.TryGetValue(id, out var report);
            return Task.FromResult(report);
        }

        public Task<IReadOnlyList<DrillReport>> ListAsync()
        {
            IReadOnlyList<DrillReport> list = new List<DrillReport>(_reports.Values);
            return Task.FromResult(list);
        }
    }
}
