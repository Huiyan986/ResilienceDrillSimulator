using System.Collections.Generic;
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
        /// Gets the current (active) cluster topology.
        /// </summary>
        Task<Cluster> GetClusterAsync();

        /// <summary>
        /// Persists (overwrites) the current (active) cluster topology.
        /// </summary>
        Task SaveClusterAsync(Cluster cluster);

        // --- Named topologies (multiple saved topologies) ---

        /// <summary>
        /// Lists the names of all saved named topologies.
        /// </summary>
        Task<IReadOnlyList<string>> ListTopologyNamesAsync();

        /// <summary>
        /// Gets a saved named topology, or <c>null</c> when it does not exist.
        /// </summary>
        Task<Cluster?> GetTopologyAsync(string name);

        /// <summary>
        /// Saves (creates or overwrites) a named topology.
        /// </summary>
        Task SaveTopologyAsync(string name, Cluster cluster);

        /// <summary>
        /// Deletes a named topology. No-op when it does not exist.
        /// </summary>
        Task DeleteTopologyAsync(string name);

        /// <summary>
        /// Makes the named topology the active one (copied into the current slot
        /// returned by <see cref="GetClusterAsync"/>). Throws when it does not exist.
        /// </summary>
        Task SetActiveTopologyAsync(string name);
    }
}
