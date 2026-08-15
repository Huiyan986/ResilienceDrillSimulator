using System;
using System.Collections.Generic;
using System.Fabric;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.ServiceFabric.Services.Client;
using Microsoft.ServiceFabric.Services.Remoting.Client;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Services
{
    /// <summary>
    /// Consumes the stateful <see cref="IReportStore"/> over Service Remoting.
    /// The store is partitioned (UniformInt64); a given report id is routed to a
    /// stable partition via <see cref="ReportPartitionKeyResolver"/>, and
    /// <see cref="ListAsync"/> fans out across all partitions and aggregates.
    /// Used when the FrontendService runs inside a Service Fabric cluster.
    /// </summary>
    public sealed class RemotingReportStore : IReportStore
    {
        private static readonly Uri ServiceUri =
            new("fabric:/ResilienceDrillSimulator/ReportStoreService");

        private IReportStore CreateProxy(long partitionKey) =>
            ServiceProxy.Create<IReportStore>(ServiceUri, new ServicePartitionKey(partitionKey));

        public Task SaveReportAsync(DrillReport report)
        {
            var key = ReportPartitionKeyResolver.ResolveKey(report.Id);
            return CreateProxy(key).SaveReportAsync(report);
        }

        public Task<DrillReport?> GetReportAsync(string id)
        {
            var key = ReportPartitionKeyResolver.ResolveKey(id);
            return CreateProxy(key).GetReportAsync(id);
        }

        public async Task<IReadOnlyList<DrillReport>> ListAsync()
        {
            // Fan out across every partition and aggregate. Partition keys are
            // discovered dynamically so the client stays partition-count agnostic.
            using var fabricClient = new FabricClient();
            var partitions = await fabricClient.QueryManager.GetPartitionListAsync(ServiceUri);

            var all = new List<DrillReport>();
            foreach (var partition in partitions)
            {
                if (partition.PartitionInformation is Int64RangePartitionInformation range)
                {
                    var proxy = CreateProxy(range.LowKey);
                    var reports = await proxy.ListAsync();
                    all.AddRange(reports);
                }
            }

            return all;
        }
    }
}
