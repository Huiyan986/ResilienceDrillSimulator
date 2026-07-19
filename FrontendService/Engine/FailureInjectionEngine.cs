using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Injects failures into the cluster by marking nodes and replicas as lost
    /// </summary>
    public class FailureInjectionEngine
    {
        /// <summary>
        /// Injects a failure into the cluster based on the failure request
        /// </summary>
        /// <param name="cluster">The cluster to inject failure into</param>
        /// <param name="request">The failure request specifying type and target</param>
        /// <returns>Result showing affected nodes and replicas</returns>
        public AffectedResult InjectFailure(Cluster cluster, FailureRequest request)
        {
            var affectedNodes = ResolveAffectedNodes(cluster, request);

            // Mark nodes as lost
            foreach (var node in affectedNodes)
            {
                node.IsLost = true;
            }

            // Collect affected replicas (replicas on lost nodes)
            var affectedReplicas = cluster.Partitions
                .SelectMany(p => p.Replicas)
                .Where(r => r.IsLost)
                .ToList();

            return new AffectedResult
            {
                AffectedNodes = affectedNodes.Select(n => n.Name).ToList(),
                AffectedReplicas = affectedReplicas
                    .Select(r => $"{r.PartitionId}/{r.Node.Name}/{r.Role}")
                    .ToList()
            };
        }

        /// <summary>
        /// Resolves which nodes are affected by the failure scenario
        /// </summary>
        private List<Node> ResolveAffectedNodes(Cluster cluster, FailureRequest request)
        {
            return request.FailureType switch
            {
                FailureType.AZ => cluster.Nodes
                    .Where(n => n.AZ == request.Failure)
                    .ToList(),

                FailureType.Colo => cluster.Nodes
                    .Where(n => n.Colo == request.Failure)
                    .ToList(),

                FailureType.Row => cluster.Nodes
                    .Where(n => n.Row == request.Failure)
                    .ToList(),

                FailureType.Nodes => cluster.Nodes
                    .Where(n => request.NodeNames != null && request.NodeNames.Contains(n.Name))
                    .ToList(),

                _ => new List<Node>()
            };
        }
    }
}
