using System.Threading;
using System.Threading.Tasks;

namespace ResilienceDrill.Models.Kusto
{
    /// <summary>
    /// Supplies the partition-level topology snapshot for a single cluster. Backed
    /// either by a live Kusto query or by an offline JSON fixture.
    /// </summary>
    public interface IPartitionSnapshotSource
    {
        /// <summary>
        /// Loads the most recent partition snapshot for the given cluster, or
        /// <c>null</c> when no snapshot is available for it.
        /// </summary>
        /// <param name="clusterName">The cluster to load, as listed by the catalog.</param>
        Task<KustoResultSet?> LoadPartitionsAsync(
            string clusterName,
            CancellationToken cancellationToken = default);
    }
}
