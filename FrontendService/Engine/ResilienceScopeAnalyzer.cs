using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Analyzes cluster resilience by testing failure scenarios across different scopes
    /// </summary>
    public class ResilienceScopeAnalyzer
    {
        private readonly FailureInjectionEngine _injectionEngine;
        private readonly ReadinessCalculator _readinessCalculator;

        public ResilienceScopeAnalyzer(
            FailureInjectionEngine injectionEngine,
            ReadinessCalculator readinessCalculator)
        {
            _injectionEngine = injectionEngine;
            _readinessCalculator = readinessCalculator;
        }

        /// <summary>
        /// Analyzes resilience by simulating loss of each AZ, Colo, and Row
        /// Returns true for a scope if losing ANY single instance keeps readiness at 100%
        /// </summary>
        public ResilienceScope AnalyzeResilience(Cluster baselineCluster)
        {
            var scope = new ResilienceScope();

            // Test AZ resilience
            var azNames = baselineCluster.Nodes.Select(n => n.AZ).Distinct().ToArray();
            scope.TestedAZs = azNames;
            scope.AZResults = TestScopeResilience(baselineCluster, FailureType.AZ, azNames);
            scope.AZResilient = scope.AZResults.All(r => r.ReadinessPercent >= 100.0);

            // Test Colo resilience
            var coloNames = baselineCluster.Nodes.Select(n => n.Colo).Distinct().ToArray();
            scope.TestedColos = coloNames;
            scope.ColoResults = TestScopeResilience(baselineCluster, FailureType.Colo, coloNames);
            scope.ColoResilient = scope.ColoResults.All(r => r.ReadinessPercent >= 100.0);

            // Test Row resilience
            var rowNames = baselineCluster.Nodes.Select(n => n.Row).Distinct().ToArray();
            scope.TestedRows = rowNames;
            scope.RowResults = TestScopeResilience(baselineCluster, FailureType.Row, rowNames);
            scope.RowResilient = scope.RowResults.All(r => r.ReadinessPercent >= 100.0);

            return scope;
        }

        /// <summary>
        /// For each instance in a scope, fails that single instance and records the
        /// remaining cluster readiness and how many partitions were impacted.
        /// </summary>
        private List<ScopeInstanceResult> TestScopeResilience(Cluster baselineCluster, FailureType failureType, string[] instances)
        {
            var results = new List<ScopeInstanceResult>();

            foreach (var instance in instances)
            {
                // Clone the base cluster for this test
                var testCluster = CloneCluster(baselineCluster);

                // Inject the failure
                var request = new FailureRequest
                {
                    FailureType = failureType,
                    Failure = instance
                };
                _injectionEngine.InjectFailure(testCluster, request);

                // Calculate readiness after failing this single instance
                var readiness = _readinessCalculator.CalculateReadiness(testCluster);

                results.Add(new ScopeInstanceResult
                {
                    Instance = instance,
                    ReadinessPercent = readiness.ReadinessPercent,
                    TotalPartitions = readiness.TotalPartitions,
                    ImpactedPartitions = readiness.TotalPartitions - readiness.HealthyPartitions
                });
            }

            return results;
        }

        /// <summary>
        /// Creates a lightweight clone of the cluster for testing
        /// (Reuses SampleClusterProvider's clone logic inline)
        /// </summary>
        private Cluster CloneCluster(Cluster source)
        {
            var clone = new Cluster
            {
                ClusterId = source.ClusterId
            };

            // Clone nodes
            var nodeMap = source.Nodes.ToDictionary(
                n => n.Name,
                n => new Node
                {
                    Name = n.Name,
                    AZ = n.AZ,
                    Colo = n.Colo,
                    Row = n.Row,
                    IsLost = n.IsLost
                });

            clone.Nodes.AddRange(nodeMap.Values);

            // Clone partitions and replicas
            foreach (var partition in source.Partitions)
            {
                var clonedPartition = new Partition
                {
                    Id = partition.Id,
                    ServiceName = partition.ServiceName,
                    TargetReplicaSetSize = partition.TargetReplicaSetSize,
                    // Quorum metadata must survive the clone, otherwise every scope
                    // probe silently falls back to the synthetic majority rule and the
                    // resilience verdict disagrees with the drill result for imported
                    // clusters.
                    MinReplicaSetSize = partition.MinReplicaSetSize,
                    QuorumSize = partition.QuorumSize,
                    Status = partition.Status,
                    IsBaselineAvailable = partition.IsBaselineAvailable
                };

                foreach (var replica in partition.Replicas)
                {
                    clonedPartition.Replicas.Add(new Replica
                    {
                        PartitionId = replica.PartitionId,
                        Node = nodeMap[replica.Node.Name],
                        Role = replica.Role
                    });
                }

                clone.Partitions.Add(clonedPartition);
            }

            return clone;
        }
    }
}
