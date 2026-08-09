using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.ServiceFabric.Services.Remoting;

namespace ResilienceDrill.Models.Stores
{
    /// <summary>
    /// Service Remoting contract for the stateful drill report store.
    /// Implemented by <c>ReportStoreService</c> (backed by Reliable Collections)
    /// and consumed from <c>FrontendService</c> via a remoting proxy.
    /// </summary>
    public interface IReportStore : IService
    {
        /// <summary>
        /// Persists a drill report keyed by its <see cref="DrillReport.Id"/>.
        /// </summary>
        Task SaveReportAsync(DrillReport report);

        /// <summary>
        /// Gets a report by id, or <c>null</c> when it does not exist.
        /// </summary>
        Task<DrillReport?> GetReportAsync(string id);

        /// <summary>
        /// Lists all stored reports.
        /// </summary>
        Task<IReadOnlyList<DrillReport>> ListAsync();
    }
}
