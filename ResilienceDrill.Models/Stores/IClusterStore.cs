using System.Threading.Tasks;
using Microsoft.ServiceFabric.Services.Remoting;

namespace ResilienceDrill.Models.Stores
{
    /// <summary>
    /// Service Remoting contract for the stateful cluster topology store.
    /// Implemented by <c>ClusterStoreService</c> (backed by Reliable Collections)
    /// and consumed from <c>FrontendService</c> via a remoting proxy.
    /// </summary>
    public interface IClusterStore : IService
    {
        /// <summary>
        /// Gets the current cluster topology.
        /// </summary>
        Task<Cluster> GetClusterAsync();

        /// <summary>
        /// Persists (overwrites) the cluster topology.
        /// </summary>
        Task SaveClusterAsync(Cluster cluster);
    }
}
