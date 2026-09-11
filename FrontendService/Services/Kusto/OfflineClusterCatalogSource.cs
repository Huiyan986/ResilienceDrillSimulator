using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Cluster catalog backed by an offline Kusto JSON fixture. Used by default so
    /// the import feature is fully exercisable without Kusto access.
    /// </summary>
    public class OfflineClusterCatalogSource : IClusterCatalogSource
    {
        private readonly OfflineKustoDataLocator _locator;
        private readonly ClusterImportOptions _options;

        public OfflineClusterCatalogSource(
            OfflineKustoDataLocator locator,
            IOptions<ClusterImportOptions> options)
        {
            _locator = locator ?? throw new ArgumentNullException(nameof(locator));
            _options = options?.Value ?? new ClusterImportOptions();
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<ClusterSummary>> ListClustersAsync(
            CancellationToken cancellationToken = default)
        {
            var path = _locator.ResolveFile(_options.CatalogFileName);
            if (path is null)
            {
                return Array.Empty<ClusterSummary>();
            }

            var json = await ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            var resultSet = KustoResultSet.Parse(json);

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

        private static Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
            File.ReadAllTextAsync(path, cancellationToken);
    }
}
