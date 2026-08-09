using System;
using System.Collections.Generic;
using System.Fabric;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.ServiceFabric.Data;
using Microsoft.ServiceFabric.Data.Collections;
using Microsoft.ServiceFabric.Services.Communication.Runtime;
using Microsoft.ServiceFabric.Services.Remoting.Runtime;
using Microsoft.ServiceFabric.Services.Runtime;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace ReportStoreService
{
    /// <summary>
    /// Stateful service that persists drill reports in a Reliable Collection
    /// and exposes them over Service Remoting via <see cref="IReportStore"/>.
    /// </summary>
    internal sealed class ReportStoreService : StatefulService, IReportStore
    {
        private const string DictionaryName = "drillReports";

        public ReportStoreService(StatefulServiceContext context)
            : base(context)
        { }

        /// <summary>
        /// Exposes a Service Remoting listener so <c>FrontendService</c> can call
        /// <see cref="IReportStore"/> methods through a proxy.
        /// </summary>
        protected override IEnumerable<ServiceReplicaListener> CreateServiceReplicaListeners()
        {
            return this.CreateServiceRemotingReplicaListeners();
        }

        /// <inheritdoc />
        public async Task SaveReportAsync(DrillReport report)
        {
            if (report is null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, DrillReport>>(DictionaryName);

            using var tx = StateManager.CreateTransaction();
            await dictionary.SetAsync(tx, report.Id, report);
            await tx.CommitAsync();
        }

        /// <inheritdoc />
        public async Task<DrillReport?> GetReportAsync(string id)
        {
            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, DrillReport>>(DictionaryName);

            using var tx = StateManager.CreateTransaction();
            var result = await dictionary.TryGetValueAsync(tx, id);
            return result.HasValue ? result.Value : null;
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<DrillReport>> ListAsync()
        {
            var dictionary = await StateManager.GetOrAddAsync<IReliableDictionary<string, DrillReport>>(DictionaryName);

            var reports = new List<DrillReport>();
            using var tx = StateManager.CreateTransaction();
            var enumerable = await dictionary.CreateEnumerableAsync(tx);
            using var enumerator = enumerable.GetAsyncEnumerator();
            while (await enumerator.MoveNextAsync(CancellationToken.None))
            {
                reports.Add(enumerator.Current.Value);
            }

            return reports;
        }
    }
}
