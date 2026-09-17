using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Partition snapshot source backed by a live Kusto query over the
    /// partition-level resiliency snapshot.
    /// </summary>
    public class KustoPartitionSnapshotSource : IPartitionSnapshotSource
    {
        // The cluster name is bound as a query parameter rather than interpolated.
        // The snapshot table is append-only, so the newest SnapshotTime is pinned
        // first and arg_max guards against duplicate rows within it.
        // Note: the binding is deliberately not named 'latest', which Kusto reserves
        // and rejects with an opaque BadRequest.
        private const string PartitionQuery = """
declare query_parameters(cluster:string);
let snapTime = toscalar(
    PartitionResiliencySnapshot
    | where Cluster == cluster and SnapshotTime > ago(7d)
    | summarize max(SnapshotTime));
PartitionResiliencySnapshot
| where Cluster == cluster and SnapshotTime == snapTime
| summarize arg_max(SnapshotTime, *) by PartitionId
| project PartitionId, Cluster, ServiceName, OwnerAlias, ServiceTreeServiceName,
          TargetReplicaSetSize, MinReplicaSetSize, QuorumSize,
          TotalReadyReplicas, PartitionStatus, IsAvailable,
          IsAZResilient, IsColoResilient, IsRowResilient,
          MaxInAnyAZ, MaxInAnyColo, MaxInAnyRow,
          Replicas, SourceTimestamp, SnapshotTime
""";

        private readonly KustoQueryExecutor _executor;

        public KustoPartitionSnapshotSource(KustoQueryExecutor executor)
        {
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        }

        /// <summary>
        /// Service Fabric cluster names are alphanumeric with separators. Validating
        /// here is defence in depth: the value is already bound as a query parameter
        /// rather than concatenated, but rejecting anything unexpected keeps a
        /// malformed catalog entry from reaching the query engine at all.
        /// </summary>
        private static readonly System.Text.RegularExpressions.Regex ClusterNamePattern =
            new(@"^[A-Za-z0-9._\-]{1,128}$", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <inheritdoc />
        public async Task<KustoResultSet?> LoadPartitionsAsync(
            string clusterName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(clusterName))
            {
                return null;
            }

            if (!ClusterNamePattern.IsMatch(clusterName))
            {
                throw new ArgumentException(
                    $"'{clusterName}' is not a valid cluster name.", nameof(clusterName));
            }

            var parameters = new Dictionary<string, string>
            {
                ["cluster"] = clusterName
            };

            var resultSet = await _executor
                .ExecuteAsync(PartitionQuery, parameters, cancellationToken)
                .ConfigureAwait(false);

            // An empty result means the cluster has no recent snapshot; surface that
            // as "not found" rather than as an empty topology.
            return resultSet.RowCount == 0 ? null : resultSet;
        }

        /// <summary>
        /// Returns <c>null</c>: a live Kusto source can serve any cluster in the
        /// catalog, so availability is not restricted up front.
        /// </summary>
        public Task<IReadOnlyCollection<string>?> ListAvailableClustersAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<string>?>(null);
    }
}
