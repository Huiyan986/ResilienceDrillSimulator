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

        public ClusterController(
            IClusterStore clusterStore,
            ClusterBuilder builder,
            ClusterSpecValidator validator,
            IUpgradeStatusProvider upgradeStatusProvider)
        {
            _clusterStore = clusterStore;
            _builder = builder;
            _validator = validator;
            _upgradeStatusProvider = upgradeStatusProvider;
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
    }
}
