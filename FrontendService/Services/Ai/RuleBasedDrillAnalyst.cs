using System.Text;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Services.Ai
{
    /// <summary>
    /// Deterministic analyst used when no LLM provider is configured (and as the
    /// failure fallback for one). It only restates and prioritises the facts that
    /// the analysis engine already computed, so its output is reproducible and
    /// safe to assert on in tests.
    /// </summary>
    public class RuleBasedDrillAnalyst : IDrillAnalyst
    {
        public const string ProviderName = "rule-based";

        private const int MaxListedPartitions = 5;

        public Task<AiAnalysis> AnalyzeAsync(DrillAnalysisContext context, CancellationToken cancellationToken = default)
        {
            var analysis = new AiAnalysis
            {
                Provider = ProviderName,
                Model = null,
                IsFallback = true,
                FallbackReason = "No LLM analyst is configured; using the built-in deterministic analyst.",
                GeneratedAtUtc = DateTime.UtcNow,
                Summary = BuildSummary(context),
                RootCause = BuildRootCause(context),
                RecoverySteps = BuildRecoverySteps(context),
                Optimizations = BuildOptimizations(context)
            };

            return Task.FromResult(analysis);
        }

        /// <summary>Human-readable description of the simulated failure.</summary>
        public static string DescribeScenario(FailureRequest request)
        {
            if (request == null)
            {
                return "an unspecified failure";
            }

            if (request.FailureType == FailureType.Nodes)
            {
                var names = request.NodeNames ?? new List<string>();
                return names.Count == 0
                    ? "loss of an unspecified set of nodes"
                    : $"loss of {names.Count} node(s) ({string.Join(", ", names)})";
            }

            return $"loss of {request.FailureType} '{request.Failure}'";
        }

        private static string BuildSummary(DrillAnalysisContext context)
        {
            var report = context.Report;
            var insight = context.Insight;
            var after = report.AfterReadiness;

            var sb = new StringBuilder();
            sb.Append($"Simulating {DescribeScenario(report.FailureScenario)} took {insight.ClusterId} from ")
              .Append($"{report.BeforeReadinessPercent:F1}% to {report.AfterReadinessPercent:F1}% readiness, ")
              .Append($"removing {report.AffectedResources?.AffectedNodes.Count ?? 0} node(s) and ")
              .Append($"{report.AffectedResources?.AffectedReplicas.Count ?? 0} replica(s). ");

            if (after != null)
            {
                sb.Append($"{after.HealthyPartitions}/{after.TotalPartitions} partitions stayed healthy");
                if (after.NoPrimaryPartitions > 0 || after.QuorumLostPartitions > 0)
                {
                    sb.Append($", {after.NoPrimaryPartitions} lost their primary and {after.QuorumLostPartitions} lost quorum");
                }

                if (after.WriteQuorumAtRiskPartitions > 0)
                {
                    sb.Append($", and {after.WriteQuorumAtRiskPartitions} dropped below their minimum replica set size ")
                      .Append("so they still serve reads but reject writes");
                }

                sb.Append(". ");
            }

            var worst = insight.DomainImpacts.FirstOrDefault();
            if (worst != null)
            {
                sb.Append(worst.IsSinglePointOfFailure
                    ? $"The most damaging single domain in this topology is {worst.Dimension} '{worst.Value}' — losing it alone leaves only {worst.ReadinessAfterPercent:F1}% readiness. "
                    : "No single AZ, Colo or Row can take this topology below 100% readiness. ");
            }

            sb.Append($"Layout score: {insight.LayoutScore}/100.");
            return sb.ToString();
        }

        private static string BuildRootCause(DrillAnalysisContext context)
        {
            var insight = context.Insight;

            var broken = insight.PartitionRisks
                .Where(r => r.Status != PartitionHealthStatus.Healthy)
                .ToList();

            if (broken.Count == 0)
            {
                var atRisk = insight.PartitionRisks.Count(r => r.RiskLevel >= RiskLevel.Medium);
                return atRisk == 0
                    ? "No partition was degraded: every replica set kept a primary and a write quorum outside the failed domain."
                    : $"No partition was degraded, but {atRisk} partition(s) are now one fault domain away from quorum loss because their surviving replicas share a domain.";
            }

            var sb = new StringBuilder();
            var quorumLost = broken.Where(r => r.Status == PartitionHealthStatus.QuorumLost).ToList();
            var noPrimary = broken.Where(r => r.Status == PartitionHealthStatus.NoPrimary).ToList();

            if (quorumLost.Count > 0)
            {
                sb.Append($"{quorumLost.Count} partition(s) lost write quorum because the failed domain held at least ")
                  .Append("(TargetReplicaSetSize - quorum + 1) of their replicas: ")
                  .Append(string.Join(", ", quorumLost.Take(MaxListedPartitions).Select(r => $"{r.PartitionId} ({r.AliveReplicas}/{r.QuorumSize} alive)")))
                  .Append(quorumLost.Count > MaxListedPartitions ? ", … " : ". ");
            }

            if (noPrimary.Count > 0)
            {
                sb.Append($"{noPrimary.Count} partition(s) kept quorum but lost their primary, so writes stall until Service Fabric promotes a secondary: ")
                  .Append(string.Join(", ", noPrimary.Take(MaxListedPartitions).Select(r => r.PartitionId)))
                  .Append(noPrimary.Count > MaxListedPartitions ? ", … " : ". ");
            }

            var concentration = insight.Findings.FirstOrDefault(f => f.Code == "REPLICA_CONCENTRATION");
            if (concentration != null)
            {
                sb.Append("The underlying cause is replica concentration: ").Append(concentration.Detail);
            }

            return sb.ToString().TrimEnd();
        }

        private static List<AnalystAction> BuildRecoverySteps(DrillAnalysisContext context)
        {
            var insight = context.Insight;
            var steps = new List<AnalystAction>();
            var order = 1;

            var quorumLost = insight.PartitionRisks.Where(r => r.Status == PartitionHealthStatus.QuorumLost).ToList();
            var noPrimary = insight.PartitionRisks.Where(r => r.Status == PartitionHealthStatus.NoPrimary).ToList();
            var atBoundary = insight.PartitionRisks.Where(r => r.Status == PartitionHealthStatus.Healthy && r.QuorumMargin == 0).ToList();

            steps.Add(new AnalystAction
            {
                Order = order++,
                Title = "Confirm the blast radius",
                Detail = $"Verify that exactly the expected {context.Report.AffectedResources?.AffectedNodes.Count ?? 0} node(s) are down and that no additional fault domain is degraded. " +
                         "Check cluster health in Service Fabric Explorer before taking any repair action."
            });

            if (quorumLost.Count > 0)
            {
                steps.Add(new AnalystAction
                {
                    Order = order++,
                    Title = $"Restore quorum for {quorumLost.Count} partition(s)",
                    Detail = "These partitions cannot accept writes. Bring the failed nodes back first — that is the only lossless path. " +
                             "If the nodes are unrecoverable, use Repair-ServiceFabricPartition / RecoverServicePartitionsAsync to force quorum, " +
                             "accepting possible data loss, then validate application state. Affected: " +
                             string.Join(", ", quorumLost.Take(MaxListedPartitions).Select(r => r.PartitionId)) + ".",
                    RelatedFindingCodes = insight.Findings
                        .Where(f => f.Code == "REPLICA_CONCENTRATION" || f.Code.StartsWith("SPOF_", StringComparison.Ordinal))
                        .Select(f => f.Code)
                        .ToList()
                });
            }

            if (noPrimary.Count > 0)
            {
                steps.Add(new AnalystAction
                {
                    Order = order++,
                    Title = $"Wait for primary promotion on {noPrimary.Count} partition(s)",
                    Detail = "Quorum is intact, so Service Fabric promotes a surviving secondary automatically. " +
                             "Confirm the new primaries settle and that write latency returns to baseline; no manual action should be needed. Affected: " +
                             string.Join(", ", noPrimary.Take(MaxListedPartitions).Select(r => r.PartitionId)) + "."
                });
            }

            if (atBoundary.Count > 0)
            {
                steps.Add(new AnalystAction
                {
                    Order = order++,
                    Title = $"Rebuild replicas for {atBoundary.Count} partition(s) sitting exactly at quorum",
                    Detail = "These partitions survived but have zero headroom — one more replica loss takes them down. " +
                             "Add capacity or let the cluster rebuild the missing replicas on healthy nodes before starting any other maintenance."
                });
            }

            steps.Add(new AnalystAction
            {
                Order = order++,
                Title = "Hold off on upgrades and further drills",
                Detail = "Do not start a rolling upgrade while replicas are rebuilding: an upgrade domain walk on top of the current degradation " +
                         "can push at-risk partitions below quorum. Resume once readiness is back at 100%."
            });

            steps.Add(new AnalystAction
            {
                Order = order,
                Title = "Re-run the drill to verify recovery",
                Detail = "After the topology is healthy, re-run this same scenario. Readiness should return to the pre-failure baseline of " +
                         $"{context.Report.BeforeReadinessPercent:F1}%."
            });

            return steps;
        }

        private static List<AnalystAction> BuildOptimizations(DrillAnalysisContext context)
        {
            var insight = context.Insight;
            var actions = new List<AnalystAction>();
            var order = 1;

            foreach (var finding in insight.Findings.Where(f => f.Severity != FindingSeverity.Info))
            {
                actions.Add(new AnalystAction
                {
                    Order = order++,
                    Title = finding.Title,
                    Detail = string.IsNullOrWhiteSpace(finding.Recommendation) ? finding.Detail : finding.Recommendation,
                    RelatedFindingCodes = new List<string> { finding.Code }
                });
            }

            var spofDimensions = insight.DomainImpacts
                .Where(i => i.IsSinglePointOfFailure)
                .Select(i => i.Dimension)
                .Distinct()
                .ToList();

            if (spofDimensions.Count == 0)
            {
                actions.Add(new AnalystAction
                {
                    Order = order++,
                    Title = "Raise the bar: test multi-domain failures",
                    Detail = "The topology survives any single AZ/Colo/Row. Extend the drill to correlated failures " +
                             "(for example one AZ plus one row elsewhere) to find the real breaking point."
                });
            }

            if (insight.Findings.Any(f => f.Code == "IDLE_NODES"))
            {
                actions.Add(new AnalystAction
                {
                    Order = order++,
                    Title = "Use the idle capacity",
                    Detail = "Idle nodes are free failure tolerance. Re-run placement with the MaxAZSpread strategy so replicas " +
                             "spread onto them, or scale down to cut cost.",
                    RelatedFindingCodes = new List<string> { "IDLE_NODES" }
                });
            }

            actions.Add(new AnalystAction
            {
                Order = order,
                Title = "Make this scenario a regression check",
                Detail = "Save the current topology as a named topology and re-run this drill after every placement or capacity change, " +
                         "so readiness regressions are caught before production does."
            });

            return actions;
        }
    }
}
