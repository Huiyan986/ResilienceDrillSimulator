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
    /// Consumes the stateful <see cref="IReportStore"/> over Service Remoting.
    /// Used when the FrontendService runs inside a Service Fabric cluster.
    /// </summary>
    public sealed class RemotingReportStore : IReportStore
    {
        private static readonly Uri ServiceUri =
            new("fabric:/ResilienceDrillSimulator/ReportStoreService");

        // The store uses a single UniformInt64 partition, so any key in range resolves to it.
        private static readonly ServicePartitionKey PartitionKey = new(0L);

        private IReportStore CreateProxy() =>
            ServiceProxy.Create<IReportStore>(ServiceUri, PartitionKey);

        public Task SaveReportAsync(DrillReport report) => CreateProxy().SaveReportAsync(report);

        public Task<DrillReport?> GetReportAsync(string id) => CreateProxy().GetReportAsync(id);

        public Task<IReadOnlyList<DrillReport>> ListAsync() => CreateProxy().ListAsync();
    }
}
