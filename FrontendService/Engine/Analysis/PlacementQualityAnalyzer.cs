using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Engine.Analysis
{
    /// <summary>
    /// Inspects the cluster layout itself (independent of the drill that was run)
    /// and reports structural problems: single points of failure, replica or primary
    /// concentration, weak replica set sizing and node imbalance.
    /// </summary>
    public class PlacementQualityAnalyzer
    {
        private const int MaxEvidenceItems = 10;

        /// <summary>
        /// Produces layout findings, most severe first.
        /// </summary>
        /// <param name="baseline">A healthy topology (no IsLost flags applied).</param>
        /// <param name="domainImpacts">Blast radius results for the same topology.</param>
        public List<LayoutFinding> Analyze(Cluster baseline, IReadOnlyList<DomainImpact> domainImpacts)
        {
            var findings = new List<LayoutFinding>();

            foreach (var dimension in new[] { FaultDimension.AZ, FaultDimension.Colo, FaultDimension.Row })
            {
                AddDimensionFindings(findings, baseline, domainImpacts, dimension);
            }

            AddReplicaConcentrationFinding(findings, baseline);
            AddPrimaryConcentrationFindings(findings, baseline);
            AddReplicaSetSizingFindings(findings, baseline);
            AddNodeBalanceFinding(findings, baseline);
            AddIdleNodeFinding(findings, baseline);

            return findings
                .OrderByDescending(f => f.Severity)
                .ThenBy(f => f.Code, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Layout score in 0-100: each critical finding costs 25 points, each warning 10.
        /// </summary>
        public int ComputeScore(IReadOnlyList<LayoutFinding> findings)
        {
            var penalty = findings.Sum(f => f.Severity switch
            {
                FindingSeverity.Critical => 25,
                FindingSeverity.Warning => 10,
                _ => 0
            });

            return Math.Max(0, 100 - penalty);
        }

        private static void AddDimensionFindings(
            List<LayoutFinding> findings,
            Cluster baseline,
            IReadOnlyList<DomainImpact> domainImpacts,
            FaultDimension dimension)
        {
            var values = BlastRadiusAnalyzer.DistinctValues(baseline, dimension).ToList();

            if (values.Count <= 1 && baseline.Nodes.Count > 0)
            {
                findings.Add(new LayoutFinding
                {
                    Code = $"SINGLE_{dimension.ToString().ToUpperInvariant()}",
                    Severity = FindingSeverity.Warning,
                    Title = $"All nodes share a single {dimension}",
                    Detail = $"The topology defines only {values.Count} distinct {dimension} value(s), so there is no fault isolation at the {dimension} level.",
                    Evidence = values,
                    Recommendation = $"Spread nodes across at least 3 {dimension}s so a quorum survives the loss of any one of them."
                });
            }

            var spofs = domainImpacts
                .Where(i => i.Dimension == dimension && i.IsSinglePointOfFailure)
                .OrderBy(i => i.ReadinessAfterPercent)
                .ToList();

            if (spofs.Count == 0)
            {
                return;
            }

            var hasQuorumLoss = spofs.Any(i => i.PartitionsQuorumLost > 0);

            findings.Add(new LayoutFinding
            {
                Code = $"SPOF_{dimension.ToString().ToUpperInvariant()}",
                Severity = hasQuorumLoss ? FindingSeverity.Critical : FindingSeverity.Warning,
                Title = $"Losing a single {dimension} degrades the cluster",
                Detail = hasQuorumLoss
                    ? $"{spofs.Count} {dimension}(s) are single points of failure; at least one causes write quorum loss."
                    : $"{spofs.Count} {dimension}(s) are single points of failure, causing primary loss (failover) but no quorum loss.",
                Evidence = spofs
                    .Take(MaxEvidenceItems)
                    .Select(i => $"{i.Value}: readiness {i.ReadinessAfterPercent:F1}%, {i.PartitionsNoPrimary} no-primary, {i.PartitionsQuorumLost} quorum-lost")
                    .ToList(),
                Recommendation = $"Rebalance replicas so no {dimension} holds more than (TargetReplicaSetSize - quorum) replicas of any partition."
            });
        }

        private static void AddReplicaConcentrationFinding(List<LayoutFinding> findings, Cluster baseline)
        {
            var evidence = new List<string>();

            foreach (var partition in baseline.Partitions)
            {
                var quorum = (partition.TargetReplicaSetSize / 2) + 1;
                var tolerance = partition.Replicas.Count - quorum;

                foreach (var dimension in new[] { FaultDimension.AZ, FaultDimension.Colo, FaultDimension.Row })
                {
                    var worst = partition.Replicas
                        .GroupBy(r => BlastRadiusAnalyzer.Select(r.Node, dimension), StringComparer.Ordinal)
                        .Where(g => !string.IsNullOrEmpty(g.Key))
                        .OrderByDescending(g => g.Count())
                        .FirstOrDefault();

                    if (worst != null && worst.Count() > tolerance)
                    {
                        evidence.Add($"{partition.Id}: {worst.Count()}/{partition.Replicas.Count} replicas in {dimension} '{worst.Key}' (quorum {quorum})");
                        break;
                    }
                }
            }

            if (evidence.Count == 0)
            {
                return;
            }

            findings.Add(new LayoutFinding
            {
                Code = "REPLICA_CONCENTRATION",
                Severity = FindingSeverity.Critical,
                Title = "Partitions concentrate a quorum-breaking share of replicas in one fault domain",
                Detail = $"{evidence.Count} partition(s) place enough replicas inside a single AZ/Colo/Row that losing that domain alone breaks write quorum.",
                Evidence = evidence.Take(MaxEvidenceItems).ToList(),
                Recommendation = "Re-place these partitions with the MaxAZSpread strategy, or raise TargetReplicaSetSize so a single domain never holds a quorum-critical share."
            });
        }

        private static void AddPrimaryConcentrationFindings(List<LayoutFinding> findings, Cluster baseline)
        {
            var primaries = baseline.Partitions
                .SelectMany(p => p.Replicas)
                .Where(r => r.IsPrimary)
                .ToList();

            if (primaries.Count == 0)
            {
                return;
            }

            foreach (var dimension in new[] { FaultDimension.AZ, FaultDimension.Colo })
            {
                var worst = primaries
                    .GroupBy(r => BlastRadiusAnalyzer.Select(r.Node, dimension), StringComparer.Ordinal)
                    .Where(g => !string.IsNullOrEmpty(g.Key))
                    .OrderByDescending(g => g.Count())
                    .FirstOrDefault();

                if (worst == null)
                {
                    continue;
                }

                var share = (double)worst.Count() / primaries.Count;
                if (share <= 0.5)
                {
                    continue;
                }

                findings.Add(new LayoutFinding
                {
                    Code = $"PRIMARY_CONCENTRATION_{dimension.ToString().ToUpperInvariant()}",
                    Severity = FindingSeverity.Warning,
                    Title = $"Primary replicas are concentrated in one {dimension}",
                    Detail = $"{worst.Count()} of {primaries.Count} primaries ({share:P0}) live in {dimension} '{worst.Key}', so losing it triggers a mass failover and a write-latency spike.",
                    Evidence = new List<string> { $"{dimension} '{worst.Key}' hosts {worst.Count()}/{primaries.Count} primaries" },
                    Recommendation = $"Distribute primaries evenly across {dimension}s so no single domain owns more than half of the write traffic."
                });
            }
        }

        private static void AddReplicaSetSizingFindings(List<LayoutFinding> findings, Cluster baseline)
        {
            var underReplicated = baseline.Partitions
                .Where(p => p.Replicas.Count < p.TargetReplicaSetSize)
                .Select(p => $"{p.Id}: {p.Replicas.Count}/{p.TargetReplicaSetSize} replicas placed")
                .ToList();

            if (underReplicated.Count > 0)
            {
                findings.Add(new LayoutFinding
                {
                    Code = "UNDER_REPLICATED",
                    Severity = FindingSeverity.Critical,
                    Title = "Partitions have fewer replicas than their target replica set size",
                    Detail = $"{underReplicated.Count} partition(s) are below target, so they start the drill with reduced quorum headroom.",
                    Evidence = underReplicated.Take(MaxEvidenceItems).ToList(),
                    Recommendation = "Add nodes or relax placement constraints so every partition can place its full replica set."
                });
            }

            var tooSmall = baseline.Partitions
                .Where(p => p.TargetReplicaSetSize < 3)
                .Select(p => $"{p.Id}: TargetReplicaSetSize={p.TargetReplicaSetSize}")
                .ToList();

            if (tooSmall.Count > 0)
            {
                findings.Add(new LayoutFinding
                {
                    Code = "REPLICA_SET_TOO_SMALL",
                    Severity = FindingSeverity.Warning,
                    Title = "Replica set size below 3",
                    Detail = $"{tooSmall.Count} partition(s) target fewer than 3 replicas and therefore cannot tolerate any replica loss without risking quorum.",
                    Evidence = tooSmall.Take(MaxEvidenceItems).ToList(),
                    Recommendation = "Use a TargetReplicaSetSize of at least 3 (5 for critical services)."
                });
            }

            var evenSized = baseline.Partitions
                .Where(p => p.TargetReplicaSetSize >= 3 && p.TargetReplicaSetSize % 2 == 0)
                .Select(p => $"{p.Id}: TargetReplicaSetSize={p.TargetReplicaSetSize}")
                .ToList();

            if (evenSized.Count > 0)
            {
                findings.Add(new LayoutFinding
                {
                    Code = "EVEN_REPLICA_SET_SIZE",
                    Severity = FindingSeverity.Info,
                    Title = "Even replica set size wastes a replica",
                    Detail = $"{evenSized.Count} partition(s) use an even TargetReplicaSetSize; an even set tolerates the same number of failures as the odd size below it.",
                    Evidence = evenSized.Take(MaxEvidenceItems).ToList(),
                    Recommendation = "Prefer odd replica set sizes (3, 5, 7) for the best failure tolerance per replica."
                });
            }
        }

        private static void AddNodeBalanceFinding(List<LayoutFinding> findings, Cluster baseline)
        {
            var counts = baseline.Nodes
                .Where(n => !string.IsNullOrEmpty(n.AZ))
                .GroupBy(n => n.AZ, StringComparer.Ordinal)
                .Select(g => new { AZ = g.Key, Count = g.Count() })
                .ToList();

            if (counts.Count < 2)
            {
                return;
            }

            var max = counts.Max(c => c.Count);
            var min = counts.Min(c => c.Count);

            if (max <= min * 2)
            {
                return;
            }

            findings.Add(new LayoutFinding
            {
                Code = "AZ_NODE_IMBALANCE",
                Severity = FindingSeverity.Warning,
                Title = "Node capacity is unevenly distributed across AZs",
                Detail = $"The largest AZ has {max} nodes while the smallest has {min}; losing the largest AZ removes a disproportionate share of capacity.",
                Evidence = counts
                    .OrderByDescending(c => c.Count)
                    .Take(MaxEvidenceItems)
                    .Select(c => $"{c.AZ}: {c.Count} nodes")
                    .ToList(),
                Recommendation = "Even out node counts per AZ so remaining capacity after an AZ loss stays predictable."
            });
        }

        private static void AddIdleNodeFinding(List<LayoutFinding> findings, Cluster baseline)
        {
            var used = baseline.Partitions
                .SelectMany(p => p.Replicas)
                .Select(r => r.Node.Name)
                .ToHashSet(StringComparer.Ordinal);

            var idle = baseline.Nodes
                .Where(n => !used.Contains(n.Name))
                .Select(n => n.Name)
                .ToList();

            if (idle.Count == 0)
            {
                return;
            }

            findings.Add(new LayoutFinding
            {
                Code = "IDLE_NODES",
                Severity = FindingSeverity.Info,
                Title = "Nodes host no replicas",
                Detail = $"{idle.Count} of {baseline.Nodes.Count} nodes host no replicas — spare capacity that could absorb failover or improve spread.",
                Evidence = idle.Take(MaxEvidenceItems).ToList(),
                Recommendation = "Re-run placement to use the idle nodes, or scale the cluster down to reduce cost."
            });
        }
    }
}
