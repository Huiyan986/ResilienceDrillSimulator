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
    }
}
