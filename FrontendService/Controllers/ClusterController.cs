using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using FrontendService.Engine;
using FrontendService.Services;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Cluster topology endpoints: active topology, build/preview from a spec,
    /// and CRUD over named topologies.
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class ClusterController : ControllerBase
    {
        private readonly IClusterStore _clusterStore;
        private readonly ClusterBuilder _builder;
        private readonly ClusterSpecValidator _validator;
        private readonly IUpgradeStatusProvider _upgradeStatusProvider;
        private readonly ClusterManifestImporter _manifestImporter;

        public ClusterController(
            IClusterStore clusterStore,
            ClusterBuilder builder,
            ClusterSpecValidator validator,
            IUpgradeStatusProvider upgradeStatusProvider,
            ClusterManifestImporter manifestImporter)
        {
            _clusterStore = clusterStore;
            _builder = builder;
            _validator = validator;
            _upgradeStatusProvider = upgradeStatusProvider;
            _manifestImporter = manifestImporter;
        }

        /// <summary>
        /// GET /api/v1/cluster
        /// Returns the current (active) cluster topology with nodes and partitions.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<Cluster>> GetCluster()
        {
            var cluster = await _clusterStore.GetClusterAsync();
            return Ok(cluster);
        }

        /// <summary>
        /// POST /api/v1/cluster/build
        /// Validates a ClusterSpec and returns the built topology WITHOUT persisting it.
        /// </summary>
        [HttpPost("build")]
        public ActionResult<Cluster> BuildPreview([FromBody] ClusterSpec spec)
        {
            if (spec == null)
            {
                return BadRequest(new { error = "ClusterSpec body is required" });
            }

            var validation = _validator.Validate(spec);
            if (!validation.IsValid)
            {
                return BadRequest(new { errors = validation.Errors });
            }

            var cluster = _builder.Build(spec);
            return Ok(cluster);
        }

        /// <summary>
        /// GET /api/v1/cluster/topologies
        /// Lists the names of all saved named topologies.
        /// </summary>
        [HttpGet("topologies")]
        public async Task<ActionResult<IReadOnlyList<string>>> ListTopologies()
        {
            var names = await _clusterStore.ListTopologyNamesAsync();
            return Ok(names);
        }

        /// <summary>
        /// GET /api/v1/cluster/topologies/{name}
        /// Gets a saved named topology.
        /// </summary>
        [HttpGet("topologies/{name}")]
        public async Task<ActionResult<Cluster>> GetTopology(string name)
        {
            var cluster = await _clusterStore.GetTopologyAsync(name);
            if (cluster == null)
            {
                return NotFound(new { error = $"Topology '{name}' not found" });
            }
            return Ok(cluster);
        }

        /// <summary>
        /// POST /api/v1/cluster/topologies
        /// Validates + builds a ClusterSpec and saves it as a named topology.
        /// </summary>
        [HttpPost("topologies")]
        public async Task<ActionResult<Cluster>> SaveTopology([FromBody] ClusterSpec spec)
        {
            if (spec == null)
            {
                return BadRequest(new { error = "ClusterSpec body is required" });
            }

            var validation = _validator.Validate(spec);
            if (!validation.IsValid)
            {
                return BadRequest(new { errors = validation.Errors });
            }

            var cluster = _builder.Build(spec);
            await _clusterStore.SaveTopologyAsync(spec.Name, cluster);
            return Ok(cluster);
        }

        /// <summary>
        /// DELETE /api/v1/cluster/topologies/{name}
        /// Deletes a named topology.
        /// </summary>
        [HttpDelete("topologies/{name}")]
        public async Task<IActionResult> DeleteTopology(string name)
        {
            await _clusterStore.DeleteTopologyAsync(name);
            return NoContent();
        }

        /// <summary>
        /// PUT /api/v1/cluster/active/{name}
        /// Makes the named topology the active one used by simulations.
        /// </summary>
        [HttpPut("active/{name}")]
        public async Task<IActionResult> SetActive(string name)
        {
            try
            {
                await _clusterStore.SetActiveTopologyAsync(name);
                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { error = $"Topology '{name}' not found" });
            }
        }

        /// <summary>
        /// GET /api/v1/cluster/upgrade-status
        /// Returns the current SF application upgrade progress (read-only).
        /// Degrades to Available=false when not running inside a cluster.
        /// </summary>
        [HttpGet("upgrade-status")]
        public async Task<ActionResult<UpgradeStatus>> GetUpgradeStatus()
        {
            var status = await _upgradeStatusProvider.GetUpgradeStatusAsync();
            return Ok(status);
        }

        /// <summary>
        /// POST /api/v1/cluster/import/preview
        /// Parses a real SF ClusterManifest.xml (raw XML body) into a drill topology
        /// WITHOUT persisting it. Node FaultDomains map to AZ/Colo/Row and a sample
        /// application is auto-generated so drills can run.
        /// </summary>
        [HttpPost("import/preview")]
        public ActionResult<Cluster> ImportPreview([FromBody] ManifestImportRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.ManifestXml))
            {
                return BadRequest(new { error = "manifestXml is required" });
            }

            try
            {
                var parsed = _manifestImporter.ParseNodes(request.ManifestXml);
                var cluster = _manifestImporter.BuildCluster(
                    parsed, request.Name, request.PartitionCount, request.ReplicaSetSize);
                return Ok(cluster);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/v1/cluster/import
        /// Parses a ClusterManifest.xml and saves it as a named topology.
        /// </summary>
        [HttpPost("import")]
        public async Task<ActionResult<Cluster>> Import([FromBody] ManifestImportRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.ManifestXml))
            {
                return BadRequest(new { error = "manifestXml is required" });
            }

            try
            {
                var parsed = _manifestImporter.ParseNodes(request.ManifestXml);
                var cluster = _manifestImporter.BuildCluster(
                    parsed, request.Name, request.PartitionCount, request.ReplicaSetSize);
                var name = string.IsNullOrWhiteSpace(request.Name) ? parsed.ClusterName : request.Name!;
                await _clusterStore.SaveTopologyAsync(name, cluster);
                return Ok(cluster);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/v1/cluster/import/folder
        /// Recursively scans a local folder (e.g. a clone of the winfab-WARP config)
        /// for ClusterManifest.xml files and imports each as a named topology.
        /// Returns the names of the imported topologies.
        /// </summary>
        [HttpPost("import/folder")]
        public async Task<ActionResult<IReadOnlyList<string>>> ImportFolder([FromBody] FolderImportRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Path))
            {
                return BadRequest(new { error = "path is required" });
            }
            if (!System.IO.Directory.Exists(request.Path))
            {
                return BadRequest(new { error = $"Directory not found: {request.Path}" });
            }

            var files = System.IO.Directory.EnumerateFiles(
                request.Path, "ClusterManifest.xml", System.IO.SearchOption.AllDirectories);

            var imported = new List<string>();
            var errors = new List<string>();
            foreach (var file in files)
            {
                try
                {
                    var xml = await System.IO.File.ReadAllTextAsync(file);
                    var parsed = _manifestImporter.ParseNodes(xml);
                    if (parsed.Nodes.Count == 0)
                    {
                        continue;
                    }
                    var cluster = _manifestImporter.BuildCluster(
                        parsed, null, request.PartitionCount, request.ReplicaSetSize);
                    await _clusterStore.SaveTopologyAsync(parsed.ClusterName, cluster);
                    imported.Add(parsed.ClusterName);
                }
                catch (Exception ex)
                {
                    errors.Add($"{file}: {ex.Message}");
                }
            }

            return Ok(new { imported, errors });
        }
    }

    /// <summary>Request body for importing a single ClusterManifest.xml.</summary>
    public sealed class ManifestImportRequest
    {
        public string ManifestXml { get; set; } = string.Empty;
        public string? Name { get; set; }
        public int PartitionCount { get; set; } = 8;
        public int ReplicaSetSize { get; set; } = 3;
    }

    /// <summary>Request body for importing all manifests under a folder.</summary>
    public sealed class FolderImportRequest
    {
        public string Path { get; set; } = string.Empty;
        public int PartitionCount { get; set; } = 8;
        public int ReplicaSetSize { get; set; } = 3;
    }
}
