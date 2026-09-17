using System.Collections.Generic;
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

        /// <summary>
        /// Returns the set of clusters this source can actually load, or <c>null</c>
        /// when the source is unrestricted and can serve any cluster in the catalog.
        /// <para>
        /// Offline sources are restricted to the fixtures present on disk, so the UI
        /// uses this to show which catalog entries are importable rather than letting
        /// the user select one that is guaranteed to fail.
        /// </para>
        /// </summary>
        Task<IReadOnlyCollection<string>?> ListAvailableClustersAsync(
            CancellationToken cancellationToken = default);
    }
}
