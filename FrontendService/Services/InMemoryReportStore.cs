using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Services
{
    /// <summary>
    /// In-memory <see cref="IReportStore"/>. Used for local hosting and tests
    /// where no Service Fabric cluster is available.
    /// </summary>
    public sealed class InMemoryReportStore : IReportStore
    {
        private readonly ConcurrentDictionary<string, DrillReport> _reports = new();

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
            IReadOnlyList<DrillReport> list = _reports.Values.ToList();
            return Task.FromResult(list);
        }
    }
}
