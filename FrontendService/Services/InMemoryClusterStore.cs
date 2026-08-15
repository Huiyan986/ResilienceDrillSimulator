using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FrontendService.Data;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Services
{
    /// <summary>
    /// In-memory <see cref="IClusterStore"/> backed by <see cref="SampleClusterProvider"/>.
    /// Used for local hosting and tests where no Service Fabric cluster is available.
    /// </summary>
    public sealed class InMemoryClusterStore : IClusterStore
    {
        private readonly SampleClusterProvider _provider;
        private Cluster? _override;
        private readonly ConcurrentDictionary<string, Cluster> _topologies = new();

        public InMemoryClusterStore(SampleClusterProvider provider)
        {
            _provider = provider;
        }

        public Task<Cluster> GetClusterAsync()
        {
            var cluster = _override is null
                ? _provider.GetCluster()
                : SampleClusterFactory.CloneCluster(_override);
            return Task.FromResult(cluster);
        }

        public Task SaveClusterAsync(Cluster cluster)
        {
            _override = cluster;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> ListTopologyNamesAsync()
        {
            IReadOnlyList<string> names = _topologies.Keys.OrderBy(k => k).ToList();
            return Task.FromResult(names);
        }

        public Task<Cluster?> GetTopologyAsync(string name)
        {
            _topologies.TryGetValue(name, out var cluster);
            return Task.FromResult(cluster is null ? null : SampleClusterFactory.CloneCluster(cluster));
        }

        public Task SaveTopologyAsync(string name, Cluster cluster)
        {
            _topologies[name] = cluster;
            return Task.CompletedTask;
        }

        public Task DeleteTopologyAsync(string name)
        {
            _topologies.TryRemove(name, out _);
            return Task.CompletedTask;
        }

        public Task SetActiveTopologyAsync(string name)
        {
            if (!_topologies.TryGetValue(name, out var cluster))
            {
                throw new KeyNotFoundException($"Topology '{name}' not found.");
            }
            _override = SampleClusterFactory.CloneCluster(cluster);
            return Task.CompletedTask;
        }
    }
}
