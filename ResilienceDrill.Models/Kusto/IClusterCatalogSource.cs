using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ResilienceDrill.Models.Kusto
{
    /// <summary>
    /// Supplies the catalog of real clusters available for import. Backed either by
    /// a live Kusto query over the cluster-level resiliency snapshot or by an offline
    /// JSON fixture, so the application remains fully functional without Kusto access.
    /// </summary>
    public interface IClusterCatalogSource
    {
        /// <summary>
        /// Returns every cluster available for import, ordered by cluster name.
        /// </summary>
        Task<IReadOnlyList<ClusterSummary>> ListClustersAsync(CancellationToken cancellationToken = default);
    }
}
