using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Cluster topology endpoint
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class ClusterController : ControllerBase
    {
        private readonly IClusterStore _clusterStore;

        public ClusterController(IClusterStore clusterStore)
        {
            _clusterStore = clusterStore;
        }

        /// <summary>
        /// GET /api/v1/cluster
        /// Returns the current cluster topology with nodes and partitions
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<Cluster>> GetCluster()
        {
            var cluster = await _clusterStore.GetClusterAsync();
            return Ok(cluster);
        }
    }
}
