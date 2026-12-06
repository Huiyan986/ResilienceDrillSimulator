using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Calculates cluster readiness based on partition health
    /// </summary>
    public class ReadinessCalculator
    {
        /// <summary>
        /// Calculates the overall readiness of the cluster
        /// </summary>
        /// <param name="cluster">The cluster to assess</param>
        /// <returns>Readiness result with partition-level and overall health metrics</returns>
        public ReadinessResult CalculateReadiness(Cluster cluster)
        {
            var result = new ReadinessResult();

            foreach (var partition in cluster.Partitions)
            {
                // Partitions that were already unavailable or being deleted in
                // production are excluded so that pre-existing damage is never
                // attributed to the injected failure. Synthetic partitions always
                // participate, so this is a no-op for generated topologies.
                if (!partition.ParticipatesInDrill)
                {
                    result.ExcludedPartitions++;
                    continue;
                }

                result.TotalPartitions++;

                var health = AssessPartitionHealth(partition);
                result.PartitionHealthDetails.Add(health);

                // Categorize by status
                switch (health.Status)
                {
                    case PartitionHealthStatus.Healthy:
                        result.HealthyPartitions++;
                        break;
                    case PartitionHealthStatus.NoPrimary:
                        result.NoPrimaryPartitions++;
                        break;
                    case PartitionHealthStatus.QuorumLost:
                        result.QuorumLostPartitions++;
                        break;
                    case PartitionHealthStatus.WriteQuorumAtRisk:
                        result.WriteQuorumAtRiskPartitions++;
                        break;
                }
            }

            // Calculate overall readiness percentage
            if (result.TotalPartitions > 0)
            {
                result.ReadinessPercent = (double)result.HealthyPartitions / result.TotalPartitions * 100.0;
            }
            else
            {
                result.ReadinessPercent = 100.0;
            }

            return result;
        }

        /// <summary>
        /// Assesses the health of a single partition
        /// </summary>
        private PartitionHealth AssessPartitionHealth(Partition partition)
        {
            var totalReplicas = partition.Replicas.Count;

            // A replica counts toward quorum only when it was ready at baseline and
            // has not been killed by the drill. For synthetic topologies every
            // replica is baseline-ready, so this reduces to the previous !IsLost rule.
            var aliveReplicas = partition.Replicas.Count(r => r.IsContributing);
            var lostReplicas = totalReplicas - aliveReplicas;
            var hasPrimary = partition.Replicas.Any(r => r.IsPrimary && r.IsContributing);

            // Prefer the authoritative quorum size from the source snapshot; fall
            // back to the majority of the target replica set for synthetic topologies.
            var quorum = partition.EffectiveQuorumSize;
            var hasQuorum = aliveReplicas >= quorum;

            // Service Fabric stops accepting writes once the active replica set drops
            // below MinReplicaSetSize, even while a primary and read quorum survive.
            // Only imported partitions carry an authoritative value; zero means the
            // source did not supply one and the check is skipped entirely, which keeps
            // synthetic topologies on exactly the previous two-outcome behaviour.
            var hasWriteQuorum =
                partition.MinReplicaSetSize <= 0 || aliveReplicas >= partition.MinReplicaSetSize;

            PartitionHealthStatus status;
            if (hasPrimary && hasQuorum && hasWriteQuorum)
            {
                status = PartitionHealthStatus.Healthy;
            }
            else if (hasPrimary && hasQuorum)
            {
                // Reads still work, writes do not. Reported separately rather than as
                // healthy so the readiness percentage reflects the real impact.
                status = PartitionHealthStatus.WriteQuorumAtRisk;
            }
            else if (!hasPrimary && aliveReplicas > 0)
            {
                status = PartitionHealthStatus.NoPrimary;
            }
            else
            {
                // Quorum lost (not enough replicas) or all replicas lost
                status = PartitionHealthStatus.QuorumLost;
            }

            return new PartitionHealth
            {
                PartitionId = partition.Id,
                ServiceName = partition.ServiceName,
                Status = status,
                TotalReplicas = totalReplicas,
                LostReplicas = lostReplicas,
                HasPrimary = hasPrimary,
                AliveReplicas = aliveReplicas,
                EffectiveQuorumSize = quorum,
                MinReplicaSetSize = partition.MinReplicaSetSize
            };
        }
    }
}
