using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Partition snapshot source backed by offline Kusto JSON fixtures named
    /// <c>partitions-{clusterName}.json</c>.
    /// </summary>
    public class OfflinePartitionSnapshotSource : IPartitionSnapshotSource
    {
        private readonly OfflineKustoDataLocator _locator;

        public OfflinePartitionSnapshotSource(OfflineKustoDataLocator locator)
        {
            _locator = locator ?? throw new ArgumentNullException(nameof(locator));
        }

        /// <summary>
        /// Builds the fixture file name for a cluster. Exposed so callers and tests
        /// share one naming convention.
        /// </summary>
        public static string FileNameFor(string clusterName) => $"partitions-{clusterName}.json";

        /// <inheritdoc />
        public async Task<KustoResultSet?> LoadPartitionsAsync(
            string clusterName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(clusterName))
            {
                return null;
            }

            var path = _locator.ResolveFile(FileNameFor(clusterName));
            if (path is null)
            {
                return null;
            }

            var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return KustoResultSet.Parse(json);
        }
    }
}
