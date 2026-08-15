using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.ServiceFabric.Services.Client;
using Microsoft.ServiceFabric.Services.Remoting.Client;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Services
{
    /// <summary>
    /// Consumes the stateful <see cref="IClusterStore"/> over Service Remoting.
    /// Used when the FrontendService runs inside a Service Fabric cluster.
    /// </summary>
    public sealed class RemotingClusterStore : IClusterStore
    {
        private static readonly Uri ServiceUri =
            new("fabric:/ResilienceDrillSimulator/ClusterStoreService");

        // The store uses a single UniformInt64 partition, so any key in range resolves to it.
        private static readonly ServicePartitionKey PartitionKey = new(0L);

        private IClusterStore CreateProxy() =>
            ServiceProxy.Create<IClusterStore>(ServiceUri, PartitionKey);

        public Task<Cluster> GetClusterAsync() => CreateProxy().GetClusterAsync();

        public Task SaveClusterAsync(Cluster cluster) => CreateProxy().SaveClusterAsync(cluster);

        public Task<IReadOnlyList<string>> ListTopologyNamesAsync() =>
            CreateProxy().ListTopologyNamesAsync();

        public Task<Cluster?> GetTopologyAsync(string name) =>
            CreateProxy().GetTopologyAsync(name);

        public Task SaveTopologyAsync(string name, Cluster cluster) =>
            CreateProxy().SaveTopologyAsync(name, cluster);

        public Task DeleteTopologyAsync(string name) =>
            CreateProxy().DeleteTopologyAsync(name);

        public Task SetActiveTopologyAsync(string name) =>
            CreateProxy().SetActiveTopologyAsync(name);
    }
}
