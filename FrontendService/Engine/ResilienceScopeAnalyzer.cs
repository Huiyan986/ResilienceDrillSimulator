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
            scope.AZResilient = TestScopeResilience(baselineCluster, FailureType.AZ, azNames);

            // Test Colo resilience
            var coloNames = baselineCluster.Nodes.Select(n => n.Colo).Distinct().ToArray();
            scope.TestedColos = coloNames;
            scope.ColoResilient = TestScopeResilience(baselineCluster, FailureType.Colo, coloNames);

            // Test Row resilience
            var rowNames = baselineCluster.Nodes.Select(n => n.Row).Distinct().ToArray();
            scope.TestedRows = rowNames;
            scope.RowResilient = TestScopeResilience(baselineCluster, FailureType.Row, rowNames);

            return scope;
        }

        /// <summary>
        /// Tests if the cluster can tolerate loss of any single instance in a scope
        /// Returns true if ALL instances can be lost individually while maintaining 100% readiness
        /// </summary>
        private bool TestScopeResilience(Cluster baselineCluster, FailureType failureType, string[] instances)
        {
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

                // Calculate readiness after failure
                var readiness = _readinessCalculator.CalculateReadiness(testCluster);

                // If readiness drops below 100%, this scope is NOT resilient
                if (readiness.ReadinessPercent < 100.0)
                {
                    return false;
                }
            }

            // All instances passed — resilient
            return true;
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
                    TargetReplicaSetSize = partition.TargetReplicaSetSize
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
