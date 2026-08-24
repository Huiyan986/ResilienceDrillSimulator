using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Services.Ai
{
    /// <summary>
    /// Everything an analyst needs to reason about a drill. Note that all numeric
    /// facts already live in <see cref="Insight"/> — an analyst must never compute
    /// its own numbers, only interpret these.
    /// </summary>
    public sealed class DrillAnalysisContext
    {
        public DrillAnalysisContext(DrillReport report, DrillInsight insight)
        {
            Report = report;
            Insight = insight;
        }

        public DrillReport Report { get; }

        /// <summary>Deterministic facts (narrative section not yet filled).</summary>
        public DrillInsight Insight { get; }
    }

    /// <summary>
    /// Produces the narrative half of a drill insight: diagnosis, recovery runbook
    /// and optimization advice.
    /// Implementations: <see cref="RuleBasedDrillAnalyst"/> (deterministic, always
    /// available) and — once configured — an LLM-backed analyst.
    /// </summary>
    public interface IDrillAnalyst
    {
        Task<AiAnalysis> AnalyzeAsync(DrillAnalysisContext context, CancellationToken cancellationToken = default);
    }
}
