using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Engine.Analysis
{
    /// <summary>
    /// Computes the blast radius of losing each individual AZ / Colo / Row.
    /// Purely deterministic: every scenario is evaluated by cloning the baseline
    /// topology, injecting the domain failure and re-running the readiness rules,
    /// so the numbers always agree with the drill engine itself.
    /// </summary>
    public class BlastRadiusAnalyzer
    {
        private readonly FailureInjectionEngine _injectionEngine;
        private readonly ReadinessCalculator _readinessCalculator;

        public BlastRadiusAnalyzer(
            FailureInjectionEngine injectionEngine,
            ReadinessCalculator readinessCalculator)
        {
            _injectionEngine = injectionEngine;
            _readinessCalculator = readinessCalculator;
        }

        /// <summary>
        /// Evaluates every AZ, Colo and Row of the (healthy) baseline topology.
        /// Results are ordered most-impactful first.
        /// </summary>
        public List<DomainImpact> Analyze(Cluster baseline)
        {
            var impacts = new List<DomainImpact>();

            foreach (var dimension in new[] { FaultDimension.AZ, FaultDimension.Colo, FaultDimension.Row })
            {
                foreach (var value in DistinctValues(baseline, dimension))
                {
                    impacts.Add(Evaluate(baseline, dimension, value));
                }
            }

            return impacts
                .OrderBy(i => i.ReadinessAfterPercent)
                .ThenByDescending(i => i.PartitionsQuorumLost)
                .ThenByDescending(i => i.ReplicasInDomain)
                .ThenBy(i => i.Dimension)
                .ThenBy(i => i.Value, StringComparer.Ordinal)
                .ToList();
        }

        internal static IEnumerable<string> DistinctValues(Cluster cluster, FaultDimension dimension) =>
            cluster.Nodes
                .Select(n => Select(n, dimension))
                .Where(v => !string.IsNullOrEmpty(v))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(v => v, StringComparer.Ordinal);

        internal static string Select(Node node, FaultDimension dimension) => dimension switch
        {
            FaultDimension.AZ => node.AZ,
            FaultDimension.Colo => node.Colo,
            FaultDimension.Row => node.Row,
            _ => string.Empty
        };

        internal static FailureType ToFailureType(FaultDimension dimension) => dimension switch
        {
            FaultDimension.AZ => FailureType.AZ,
            FaultDimension.Colo => FailureType.Colo,
            _ => FailureType.Row
        };

        private DomainImpact Evaluate(Cluster baseline, FaultDimension dimension, string value)
        {
            // Start from a pristine copy so pre-existing IsLost flags from an earlier
            // drill never leak into the "what if we lose exactly this domain" answer.
            var test = SampleClusterFactory.CloneCluster(baseline);

            var nodesInDomain = test.Nodes
                .Where(n => string.Equals(Select(n, dimension), value, StringComparison.Ordinal))
                .Select(n => n.Name)
                .ToHashSet(StringComparer.Ordinal);

            var replicasInDomain = 0;
            var primariesInDomain = 0;
            var partitionsTouched = 0;

            foreach (var partition in test.Partitions)
            {
                var hit = partition.Replicas.Where(r => nodesInDomain.Contains(r.Node.Name)).ToList();
                if (hit.Count == 0)
                {
                    continue;
                }

                partitionsTouched++;
                replicasInDomain += hit.Count;
                primariesInDomain += hit.Count(r => r.IsPrimary);
            }

            _injectionEngine.InjectFailure(test, new FailureRequest
            {
                FailureType = ToFailureType(dimension),
                Failure = value
            });

            var readiness = _readinessCalculator.CalculateReadiness(test);

            return new DomainImpact
            {
                Dimension = dimension,
                Value = value,
                NodesInDomain = nodesInDomain.Count,
                ReplicasInDomain = replicasInDomain,
                PrimariesInDomain = primariesInDomain,
                PartitionsTouched = partitionsTouched,
                PartitionsNoPrimary = readiness.NoPrimaryPartitions,
                PartitionsQuorumLost = readiness.QuorumLostPartitions,
                PartitionsWriteQuorumAtRisk = readiness.WriteQuorumAtRiskPartitions,
                ReadinessAfterPercent = readiness.ReadinessPercent,
                IsSinglePointOfFailure = readiness.ReadinessPercent < 100.0
            };
        }
    }
}
