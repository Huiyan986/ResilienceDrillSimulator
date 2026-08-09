using System;
using System.Collections.Generic;
using System.Fabric;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.ServiceFabric.Data.Collections;
using Microsoft.ServiceFabric.Services.Communication.Runtime;
using Microsoft.ServiceFabric.Services.Remoting.Runtime;
using Microsoft.ServiceFabric.Services.Runtime;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace ClusterStoreService
{
    /// <summary>
    /// Stateful service that persists the cluster topology in a Reliable Collection
    /// and exposes it over Service Remoting via <see cref="IClusterStore"/>.
    /// </summary>
    internal sealed class ClusterStoreService : StatefulService, IClusterStore
    {
        private const string DictionaryName = "clusterTopology";
        private const string ClusterKey = "current";

        public ClusterStoreService(StatefulServiceContext context)
            : base(context)
        { }

        /// <summary>
        /// Exposes a Service Remoting listener so <c>FrontendService</c> can call
        /// <see cref="IClusterStore"/> methods through a proxy.
        /// </summary>
        protected override IEnumerable<ServiceReplicaListener> CreateServiceReplicaListeners()
        {
            return this.CreateServiceRemotingReplicaListeners();
        }

        /// <summary>
        /// Seeds the topology on first run so the store has data even before any writes.
        /// </summary>
        protected override async Task RunAsync(CancellationToken cancellationToken)
        {
            await LoadClusterTopology(cancellationToken);
        }

        /// <summary>
        /// Seeds the Reliable Dictionary with the sample topology when empty.
        /// </summary>
        private async Task LoadClusterTopology(CancellationToken cancellationToken)
        {
            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, Cluster>>(DictionaryName);

            using var tx = StateManager.CreateTransaction();
            var existing = await dictionary.TryGetValueAsync(tx, ClusterKey);
            if (!existing.HasValue)
            {
                var seed = SampleClusterFactory.BuildSampleCluster();
                await dictionary.AddAsync(tx, ClusterKey, seed);
                await tx.CommitAsync();
                ServiceEventSource.Current.ServiceMessage(Context, "Seeded cluster topology '{0}'.", seed.ClusterId);
            }
            else
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        /// <inheritdoc />
        public async Task<Cluster> GetClusterAsync()
        {
            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, Cluster>>(DictionaryName);

            using var tx = StateManager.CreateTransaction();
            var result = await dictionary.TryGetValueAsync(tx, ClusterKey);
            if (result.HasValue)
            {
                return result.Value;
            }

            // Defensive: seed on demand if RunAsync has not completed yet.
            var seed = SampleClusterFactory.BuildSampleCluster();
            await dictionary.SetAsync(tx, ClusterKey, seed);
            await tx.CommitAsync();
            return seed;
        }

        /// <inheritdoc />
        public async Task SaveClusterAsync(Cluster cluster)
        {
            if (cluster is null)
            {
                throw new ArgumentNullException(nameof(cluster));
            }

            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, Cluster>>(DictionaryName);

            using var tx = StateManager.CreateTransaction();
            await dictionary.SetAsync(tx, ClusterKey, cluster);
            await tx.CommitAsync();
        }
    }
}
