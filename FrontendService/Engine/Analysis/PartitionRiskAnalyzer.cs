using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Engine.Analysis
{
    /// <summary>
    /// Assesses each partition in the post-failure cluster: how much quorum headroom
    /// is left, and which single remaining fault domain would finish it off.
    /// </summary>
    public class PartitionRiskAnalyzer
    {
        /// <summary>
        /// Evaluates every partition of <paramref name="postFailureCluster"/>
        /// (a topology that already has the drill's IsLost flags applied).
        /// Results are ordered most-at-risk first.
        /// </summary>
        public List<PartitionRisk> Analyze(Cluster postFailureCluster)
        {
            var risks = postFailureCluster.Partitions
                .Select(Evaluate)
                .OrderByDescending(r => r.RiskLevel)
                .ThenBy(r => r.QuorumMargin)
                .ThenBy(r => r.PartitionId, StringComparer.Ordinal)
                .ToList();

            return risks;
        }

        private static PartitionRisk Evaluate(Partition partition)
        {
            var placed = partition.Replicas.Count;
            var surviving = partition.Replicas.Where(r => !r.IsLost).ToList();
            var alive = surviving.Count;
            var quorum = (partition.TargetReplicaSetSize / 2) + 1;
            var margin = alive - quorum;
            var hasPrimary = surviving.Any(r => r.IsPrimary);

            PartitionHealthStatus status;
            if (hasPrimary && alive >= quorum)
            {
                status = PartitionHealthStatus.Healthy;
            }
            else if (!hasPrimary && alive > 0)
            {
                status = PartitionHealthStatus.NoPrimary;
            }
            else
            {
                status = PartitionHealthStatus.QuorumLost;
            }

            var (weakestDimension, weakestDomain, weakestCount, maxConcentration) = FindWeakestDomain(surviving, margin);

            var risk = new PartitionRisk
            {
                PartitionId = partition.Id,
                ServiceName = partition.ServiceName,
                Status = status,
                TargetReplicaSetSize = partition.TargetReplicaSetSize,
                PlacedReplicas = placed,
                AliveReplicas = alive,
                QuorumSize = quorum,
                QuorumMargin = margin,
                HasPrimary = hasPrimary,
                NextWeakestDimension = weakestDimension,
                NextWeakestDomain = weakestDomain,
                MaxSurvivingConcentration = maxConcentration
            };

            AssignRiskLevel(risk, weakestCount);
            return risk;
        }

        /// <summary>
        /// Finds the surviving fault domain with the most replicas whose loss would
        /// push the partition below quorum. Returns the highest-count such domain.
        /// </summary>
        private static (FaultDimension? dimension, string? domain, int weakestCount, int maxConcentration) FindWeakestDomain(
            List<Replica> surviving,
            int margin)
        {
            FaultDimension? weakestDimension = null;
            string? weakestDomain = null;
            var weakestCount = 0;
            var maxConcentration = 0;

            foreach (var dimension in new[] { FaultDimension.AZ, FaultDimension.Colo, FaultDimension.Row })
            {
                var groups = surviving
                    .GroupBy(r => BlastRadiusAnalyzer.Select(r.Node, dimension), StringComparer.Ordinal)
                    .Where(g => !string.IsNullOrEmpty(g.Key));

                foreach (var group in groups)
                {
                    var count = group.Count();
                    if (count > maxConcentration)
                    {
                        maxConcentration = count;
                    }

                    // Losing this domain removes `count` replicas; quorum is lost when
                    // that exceeds the current headroom.
                    if (margin >= 0 && count > margin && count > weakestCount)
                    {
                        weakestCount = count;
                        weakestDimension = dimension;
                        weakestDomain = group.Key;
                    }
                }
            }

            return (weakestDimension, weakestDomain, weakestCount, maxConcentration);
        }

        private static void AssignRiskLevel(PartitionRisk risk, int weakestCount)
        {
            if (risk.Status == PartitionHealthStatus.QuorumLost)
            {
                risk.RiskLevel = RiskLevel.Critical;
                risk.Reason = risk.AliveReplicas == 0
                    ? "All replicas are lost; the partition is unavailable and needs data recovery."
                    : $"Only {risk.AliveReplicas} of {risk.QuorumSize} required replicas survive; write quorum is lost.";
                return;
            }

            if (risk.Status == PartitionHealthStatus.NoPrimary)
            {
                risk.RiskLevel = RiskLevel.High;
                risk.Reason = "The primary replica was lost; the partition is read-degraded until a secondary is promoted.";
                return;
            }

            if (risk.PlacedReplicas < risk.TargetReplicaSetSize)
            {
                risk.RiskLevel = RiskLevel.High;
                risk.Reason = $"Under-replicated: {risk.PlacedReplicas} replicas placed for a target set size of {risk.TargetReplicaSetSize}.";
                return;
            }

            if (risk.QuorumMargin == 0)
            {
                risk.RiskLevel = RiskLevel.High;
                risk.Reason = "At the quorum boundary — losing one more replica takes the partition down.";
                return;
            }

            if (risk.NextWeakestDomain != null)
            {
                risk.RiskLevel = RiskLevel.Medium;
                risk.Reason = $"Healthy now, but losing {risk.NextWeakestDimension} '{risk.NextWeakestDomain}' next would remove {weakestCount} replica(s) and break quorum.";
                return;
            }

            risk.RiskLevel = RiskLevel.Low;
            risk.Reason = $"Healthy with {risk.QuorumMargin} replica(s) of quorum headroom and no single-domain concentration.";
        }
    }
}
