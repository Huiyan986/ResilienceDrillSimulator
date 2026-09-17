using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Cluster catalog backed by a live Kusto query over the cluster-level
    /// resiliency snapshot.
    /// </summary>
    public class KustoClusterCatalogSource : IClusterCatalogSource
    {
        // Pins the newest snapshot, then filters by equality so the engine can prune
        // by snapshot time rather than scanning history. The ago() bound is required
        // so max() does not scan the entire table.
        // Note: the binding is deliberately not named 'latest', which Kusto reserves
        // and rejects with an opaque BadRequest.
        private const string CatalogQuery = """
let snapTime = toscalar(
    ClusterResiliencySnapshot
    | where SnapshotTime > ago(1d)
    | summarize max(SnapshotTime));
ClusterResiliencySnapshot
| where SnapshotTime == snapTime
| where isnotempty(Cluster) and Cluster !contains "-Test-"
| summarize arg_max(SnapshotTime, *) by Cluster
| extend Fleet = iff(Cluster startswith "WARP-Prod-", "WARP", "PilotFish")
| where TotalPartitions > 0
| project Cluster, Fleet, TotalPartitions,
          DistinctAZs, DistinctColos, DistinctRows,
          ExpectedAZResilience, ExpectedColoResilience, ExpectedRowResilience,
          AZNonResilientPartitions, ColoNonResilientPartitions, RowNonResilientPartitions,
          UnavailablePartitions, InQuorumLossPartitions,
          SnapshotTime, LatestSourceData
| order by Cluster asc
""";

        private readonly KustoQueryExecutor _executor;
        private readonly ClusterImportOptions _options;

        public KustoClusterCatalogSource(
            KustoQueryExecutor executor,
            IOptions<ClusterImportOptions> options)
        {
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _options = options?.Value ?? new ClusterImportOptions();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<ClusterSummary>> ListClustersAsync(
            CancellationToken cancellationToken = default)
        {
            var resultSet = await _executor
                .ExecuteAsync(CatalogQuery, parameters: null, cancellationToken)
                .ConfigureAwait(false);

            var staleBefore = DateTime.UtcNow.AddMinutes(-Math.Abs(_options.StaleAfterMinutes));

            return resultSet.Rows
                .Select(row => MapSummary(row, staleBefore))
                .Where(summary => !string.IsNullOrEmpty(summary.ClusterName))
                .OrderBy(summary => summary.ClusterName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static ClusterSummary MapSummary(KustoRow row, DateTime staleBefore)
        {
            var latestSourceData = row.DateTime("LatestSourceData");

            return new ClusterSummary
            {
                ClusterName = row.String("Cluster"),
                Fleet = row.String("Fleet"),
                TotalPartitions = row.Int("TotalPartitions"),
                DistinctAZs = row.Int("DistinctAZs"),
                DistinctColos = row.Int("DistinctColos"),
                DistinctRows = row.Int("DistinctRows"),
                ExpectedAZResilience = row.NullableBool("ExpectedAZResilience"),
                ExpectedColoResilience = row.NullableBool("ExpectedColoResilience"),
                ExpectedRowResilience = row.NullableBool("ExpectedRowResilience"),
                AZNonResilientPartitions = row.Int("AZNonResilientPartitions"),
                ColoNonResilientPartitions = row.Int("ColoNonResilientPartitions"),
                RowNonResilientPartitions = row.Int("RowNonResilientPartitions"),
                UnavailablePartitions = row.Int("UnavailablePartitions"),
                InQuorumLossPartitions = row.Int("InQuorumLossPartitions"),
                SnapshotTime = row.DateTime("SnapshotTime"),
                LatestSourceData = latestSourceData,
                IsStale = latestSourceData is null || latestSourceData < staleBefore
            };
        }
    }
}
