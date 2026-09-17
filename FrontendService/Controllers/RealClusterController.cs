using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FrontendService.Engine;
using FrontendService.Services.Kusto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Endpoints for browsing real clusters and importing their live topology
    /// snapshot so a drill can be run against production placement rather than a
    /// synthetic one.
    /// </summary>
    [Route("api/v1/realclusters")]
    [ApiController]
    public class RealClusterController : ControllerBase
    {
        private readonly ClusterCatalogService _catalog;
        private readonly IPartitionSnapshotSource _snapshots;
        private readonly KustoClusterImporter _importer;
        private readonly IClusterStore _clusterStore;
        private readonly ClusterImportOptions _options;
        private readonly IKustoAccessTokenProvider? _tokenProvider;

        public RealClusterController(
            ClusterCatalogService catalog,
            IPartitionSnapshotSource snapshots,
            KustoClusterImporter importer,
            IClusterStore clusterStore,
            IOptions<ClusterImportOptions> options,
            IKustoAccessTokenProvider? tokenProvider = null)
        {
            _catalog = catalog;
            _snapshots = snapshots;
            _importer = importer;
            _clusterStore = clusterStore;
            _options = options?.Value ?? new ClusterImportOptions();
            _tokenProvider = tokenProvider;
        }

        /// <summary>
        /// GET /api/v1/realclusters
        /// Lists clusters available for import, optionally filtered by fleet or name.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ClusterSummary>>> GetCatalog(
            [FromQuery] string? fleet = null,
            [FromQuery] string? search = null,
            [FromQuery] bool refresh = false,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<ClusterSummary> clusters;
            try
            {
                clusters = await _catalog.SearchAsync(fleet, search, refresh, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException or HttpRequestException)
            {
                // Misconfiguration and auth failures are expected operator errors, so
                // report them plainly instead of surfacing an opaque 500. The device
                // code instruction, when present, is the actionable part.
                return StatusCode(502, new
                {
                    error = $"Could not load the cluster catalog: {ex.Message}",
                    signInInstruction = (_tokenProvider as AzureIdentityKustoAccessTokenProvider)
                        ?.LastDeviceCodeMessage
                });
            }

            // A restricted source (offline fixtures) can only serve some clusters.
            // Mark the rest so the UI never offers an import that must 404.
            var available = await _snapshots.ListAvailableClustersAsync(cancellationToken);
            if (available is not null)
            {
                foreach (var cluster in clusters)
                {
                    cluster.SnapshotAvailable = available.Contains(cluster.ClusterName);
                }
            }

            return Ok(clusters);
        }

        /// <summary>
        /// POST /api/v1/realclusters/import
        /// Imports the latest topology snapshot for a cluster and saves it as a named
        /// topology. Set <c>preview</c> to inspect the result without persisting.
        /// </summary>
        [HttpPost("import")]
        public async Task<ActionResult<RealClusterImportResponse>> Import(
            [FromBody] RealClusterImportRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request is null || string.IsNullOrWhiteSpace(request.ClusterName))
            {
                return BadRequest(new { error = "clusterName is required" });
            }

            ResilienceDrill.Models.Kusto.KustoResultSet? resultSet;
            try
            {
                resultSet = await _snapshots.LoadPartitionsAsync(request.ClusterName, cancellationToken);
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException)
            {
                return BadRequest(new { error = $"Failed to read snapshot: {ex.Message}" });
            }

            if (resultSet is null)
            {
                var available = await _snapshots.ListAvailableClustersAsync(cancellationToken);
                var hint = available is null
                    ? "The cluster may have no snapshot in the last 7 days."
                    : $"Offline mode can only import clusters that have a " +
                      $"TestData/Kusto/partitions-<cluster>.json fixture " +
                      $"({available.Count} available). Export one for this cluster, " +
                      $"or set ClusterImport:UseKusto=true to query Kusto directly.";

                return NotFound(new
                {
                    error = $"No partition snapshot is available for cluster '{request.ClusterName}'. {hint}"
                });
            }

            var result = _importer.Import(
                request.ClusterName, resultSet, _options.MaxPartitions);

            if (result.TotalPartitions == 0)
            {
                return BadRequest(new
                {
                    error = $"Snapshot for '{request.ClusterName}' contained no usable partitions."
                });
            }

            var summary = await _catalog.FindAsync(request.ClusterName, cancellationToken);

            var name = string.IsNullOrWhiteSpace(request.Name)
                ? request.ClusterName
                : request.Name!;

            if (!request.Preview)
            {
                await _clusterStore.SaveTopologyAsync(name, result.Cluster);

                if (request.Activate)
                {
                    await _clusterStore.SetActiveTopologyAsync(name);
                }
            }

            return Ok(new RealClusterImportResponse
            {
                TopologyName = name,
                Persisted = !request.Preview,
                Activated = !request.Preview && request.Activate,
                Cluster = result.Cluster,
                Summary = summary,
                Stats = new RealClusterImportStats
                {
                    TotalPartitions = result.TotalPartitions,
                    TotalNodes = result.TotalNodes,
                    TotalReplicas = result.TotalReplicas,
                    ExcludedPartitions = result.ExcludedPartitions,
                    NotReadyReplicas = result.NotReadyReplicas,
                    DistinctAZs = result.DistinctAZs,
                    DistinctColos = result.DistinctColos,
                    DistinctRows = result.DistinctRows,
                    SnapshotTime = result.SnapshotTime
                },
                Warnings = result.Warnings
            });
        }
    }

    /// <summary>Request body for importing a real cluster snapshot.</summary>
    public sealed class RealClusterImportRequest
    {
        /// <summary>Cluster to import, as listed by the catalog.</summary>
        public string ClusterName { get; set; } = string.Empty;

        /// <summary>Optional topology name; defaults to the cluster name.</summary>
        public string? Name { get; set; }

        /// <summary>When true, return the mapped topology without persisting it.</summary>
        public bool Preview { get; set; }

        /// <summary>When true, make the imported topology the active one.</summary>
        public bool Activate { get; set; }
    }

    /// <summary>Counters describing what an import produced.</summary>
    public sealed class RealClusterImportStats
    {
        public int TotalPartitions { get; set; }
        public int TotalNodes { get; set; }
        public int TotalReplicas { get; set; }

        /// <summary>Partitions excluded from drill scoring due to baseline damage.</summary>
        public int ExcludedPartitions { get; set; }

        /// <summary>Replicas that were not ready at baseline.</summary>
        public int NotReadyReplicas { get; set; }

        public int DistinctAZs { get; set; }
        public int DistinctColos { get; set; }
        public int DistinctRows { get; set; }

        /// <summary>Newest source timestamp in the imported snapshot.</summary>
        public DateTime? SnapshotTime { get; set; }
    }

    /// <summary>Response for a real cluster import.</summary>
    public sealed class RealClusterImportResponse
    {
        public string TopologyName { get; set; } = string.Empty;
        public bool Persisted { get; set; }
        public bool Activated { get; set; }
        public Cluster Cluster { get; set; } = new();

        /// <summary>
        /// Catalog metadata for the cluster, including whether the snapshot is stale
        /// and which scopes are expected to be resilient.
        /// </summary>
        public ClusterSummary? Summary { get; set; }

        public RealClusterImportStats Stats { get; set; } = new();
        public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();
    }
}
