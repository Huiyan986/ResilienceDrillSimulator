using System.Text.Json;
using System.Text.Json.Serialization;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Services.Ai
{
    /// <summary>
    /// Builds the prompt payload for an LLM-backed analyst.
    /// Two deliberate design rules are enforced here:
    /// 1. Only aggregated facts are sent (never the raw topology), which keeps the
    ///    token count bounded even for large imported clusters.
    /// 2. The system prompt forbids the model from inventing or recomputing numbers,
    ///    so every figure in the answer traces back to the deterministic engine.
    /// </summary>
    public class DrillAnalysisPromptBuilder
    {
        /// <summary>Caps applied so a 1000-node import cannot blow up the context window.</summary>
        public const int MaxDomains = 15;
        public const int MaxPartitions = 20;
        public const int MaxFindings = 15;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false,
            Converters = { new JsonStringEnumConverter() }
        };

        public string BuildSystemPrompt() =>
            "You are a Service Fabric resilience analyst. You are given the results of a failure drill on a virtual cluster. " +
            "Rules you MUST follow: " +
            "(1) Every number you state must come verbatim from the supplied facts — never compute, estimate or invent a value. " +
            "(2) If a fact is missing, say it is unknown instead of guessing. " +
            "(3) Reference partitions and fault domains by the exact identifiers given. " +
            "(4) Respond only with JSON matching the requested schema: " +
            "{\"summary\":string,\"rootCause\":string,\"recoverySteps\":[{\"order\":int,\"title\":string,\"detail\":string,\"relatedFindingCodes\":[string]}]," +
            "\"optimizations\":[{\"order\":int,\"title\":string,\"detail\":string,\"relatedFindingCodes\":[string]}]}. " +
            "Answer as an on-call SRE would: what broke, why, how to recover now, and how to stop it recurring.";

        /// <summary>
        /// Serializes the drill facts into a compact, truncated JSON document.
        /// </summary>
        public string BuildFactsJson(DrillAnalysisContext context)
        {
            var report = context.Report;
            var insight = context.Insight;

            var payload = new
            {
                scenario = RuleBasedDrillAnalyst.DescribeScenario(report.FailureScenario),
                clusterId = insight.ClusterId,
                totalNodes = insight.TotalNodes,
                totalPartitions = insight.TotalPartitions,
                readinessBeforePercent = Math.Round(report.BeforeReadinessPercent, 2),
                readinessAfterPercent = Math.Round(report.AfterReadinessPercent, 2),
                nodesLost = report.AffectedResources?.AffectedNodes.Count ?? 0,
                replicasLost = report.AffectedResources?.AffectedReplicas.Count ?? 0,
                partitionsHealthy = report.AfterReadiness?.HealthyPartitions ?? 0,
                partitionsNoPrimary = report.AfterReadiness?.NoPrimaryPartitions ?? 0,
                partitionsQuorumLost = report.AfterReadiness?.QuorumLostPartitions ?? 0,
                partitionsWriteQuorumAtRisk = report.AfterReadiness?.WriteQuorumAtRiskPartitions ?? 0,
                layoutScore = insight.LayoutScore,
                truncated = insight.DomainImpacts.Count > MaxDomains
                    || insight.PartitionRisks.Count > MaxPartitions
                    || insight.Findings.Count > MaxFindings,
                domainImpacts = insight.DomainImpacts.Take(MaxDomains).Select(d => new
                {
                    dimension = d.Dimension.ToString(),
                    d.Value,
                    d.NodesInDomain,
                    d.ReplicasInDomain,
                    d.PrimariesInDomain,
                    d.PartitionsNoPrimary,
                    d.PartitionsQuorumLost,
                    readinessAfterPercent = Math.Round(d.ReadinessAfterPercent, 2),
                    d.IsSinglePointOfFailure
                }),
                partitionRisks = insight.PartitionRisks.Take(MaxPartitions).Select(p => new
                {
                    p.PartitionId,
                    p.ServiceName,
                    status = p.Status.ToString(),
                    riskLevel = p.RiskLevel.ToString(),
                    p.AliveReplicas,
                    p.QuorumSize,
                    p.QuorumMargin,
                    p.HasPrimary,
                    nextWeakestDomain = p.NextWeakestDomain,
                    p.Reason
                }),
                findings = insight.Findings.Take(MaxFindings).Select(f => new
                {
                    f.Code,
                    severity = f.Severity.ToString(),
                    f.Title,
                    f.Detail,
                    f.Evidence,
                    f.Recommendation
                })
            };

            return JsonSerializer.Serialize(payload, SerializerOptions);
        }

        /// <summary>The user message handed to the model.</summary>
        public string BuildUserPrompt(DrillAnalysisContext context) =>
            "Analyze this resilience drill and respond with the required JSON only.\n\nFACTS:\n" + BuildFactsJson(context);
    }
}
