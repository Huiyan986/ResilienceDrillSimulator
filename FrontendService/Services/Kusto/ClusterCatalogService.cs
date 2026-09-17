using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Serves the importable cluster catalog with a short-lived cache.
    /// <para>
    /// The catalog is derived, read-only data owned by an external system, so it is
    /// deliberately cached in process rather than persisted in the stateful store:
    /// it must not outlive the source of truth, and it carries no application state
    /// worth replicating.
    /// </para>
    /// </summary>
    public class ClusterCatalogService
    {
        private const string CacheKey = "cluster-import-catalog";

        private readonly IClusterCatalogSource _source;
        private readonly IMemoryCache _cache;
        private readonly ClusterImportOptions _options;
        private readonly SemaphoreSlim _refreshLock = new(1, 1);

        public ClusterCatalogService(
            IClusterCatalogSource source,
            IMemoryCache cache,
            IOptions<ClusterImportOptions> options)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _options = options?.Value ?? new ClusterImportOptions();
        }

        /// <summary>
        /// Returns the cluster catalog, served from cache when fresh.
        /// </summary>
        /// <param name="forceRefresh">Bypass the cache and re-query the source.</param>
        public async Task<IReadOnlyList<ClusterSummary>> GetCatalogAsync(
            bool forceRefresh = false,
            CancellationToken cancellationToken = default)
        {
            if (!forceRefresh &&
                _cache.TryGetValue(CacheKey, out IReadOnlyList<ClusterSummary>? cached) &&
                cached is not null)
            {
                return cached;
            }

            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Another caller may have populated the cache while we waited.
                if (!forceRefresh &&
                    _cache.TryGetValue(CacheKey, out cached) &&
                    cached is not null)
                {
                    return cached;
                }

                var clusters = await _source.ListClustersAsync(cancellationToken).ConfigureAwait(false);
                _cache.Set(
                    CacheKey,
                    clusters,
                    TimeSpan.FromMinutes(Math.Max(1, _options.CatalogCacheMinutes)));

                return clusters;
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        /// <summary>
        /// Returns catalog entries matching an optional fleet and free-text name
        /// filter, so the picker can narrow a large fleet list.
        /// </summary>
        public async Task<IReadOnlyList<ClusterSummary>> SearchAsync(
            string? fleet = null,
            string? nameContains = null,
            bool forceRefresh = false,
            CancellationToken cancellationToken = default)
        {
            var catalog = await GetCatalogAsync(forceRefresh, cancellationToken).ConfigureAwait(false);
            IEnumerable<ClusterSummary> query = catalog;

            if (!string.IsNullOrWhiteSpace(fleet))
            {
                query = query.Where(c =>
                    string.Equals(c.Fleet, fleet, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(nameContains))
            {
                query = query.Where(c =>
                    c.ClusterName.Contains(nameContains, StringComparison.OrdinalIgnoreCase));
            }

            return query.ToList();
        }

        /// <summary>
        /// Finds a single catalog entry by cluster name, or <c>null</c> when absent.
        /// </summary>
        public async Task<ClusterSummary?> FindAsync(
            string clusterName,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(clusterName))
            {
                return null;
            }

            var catalog = await GetCatalogAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return catalog.FirstOrDefault(c =>
                string.Equals(c.ClusterName, clusterName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
