using Microsoft.AspNetCore.Mvc;
using FrontendService.Data;
using ResilienceDrill.Models;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Cluster topology endpoint
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class ClusterController : ControllerBase
    {
        private readonly SampleClusterProvider _clusterProvider;

        public ClusterController(SampleClusterProvider clusterProvider)
        {
            _clusterProvider = clusterProvider;
        }

        /// <summary>
        /// GET /api/v1/cluster
        /// Returns the current cluster topology with nodes and partitions
        /// </summary>
        [HttpGet]
        public ActionResult<Cluster> GetCluster()
        {
            var cluster = _clusterProvider.GetCluster();
            return Ok(cluster);
        }
    }
}
