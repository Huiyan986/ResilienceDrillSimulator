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
            var result = new ReadinessResult
            {
                TotalPartitions = cluster.Partitions.Count
            };

            foreach (var partition in cluster.Partitions)
            {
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
            var lostReplicas = partition.Replicas.Count(r => r.IsLost);
            var aliveReplicas = totalReplicas - lostReplicas;
            var hasPrimary = partition.Replicas.Any(r => r.IsPrimary && !r.IsLost);

            // Determine quorum: majority of target replica set
            var quorum = (partition.TargetReplicaSetSize / 2) + 1;
            var hasQuorum = aliveReplicas >= quorum;

            PartitionHealthStatus status;
            if (hasPrimary && hasQuorum)
            {
                status = PartitionHealthStatus.Healthy;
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
                HasPrimary = hasPrimary
            };
        }
    }
}
