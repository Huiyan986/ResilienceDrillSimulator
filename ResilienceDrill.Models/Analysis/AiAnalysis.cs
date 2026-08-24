namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// A single actionable step produced by the analyst.
    /// </summary>
    public class AnalystAction
    {
        /// <summary>Ordering hint (1 = do first).</summary>
        public int Order { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Detail { get; set; } = string.Empty;

        /// <summary>Codes of the layout findings that motivated this action.</summary>
        public List<string> RelatedFindingCodes { get; set; } = new();
    }

    /// <summary>
    /// The narrative half of a drill insight: diagnosis, recovery runbook and
    /// optimization advice. Produced either by an LLM analyst or by the built-in
    /// deterministic rule-based analyst (<see cref="IsFallback"/> = true).
    /// </summary>
    public class AiAnalysis
    {
        /// <summary>Identifier of the analyst that produced this, e.g. "rule-based".</summary>
        public string Provider { get; set; } = string.Empty;

        /// <summary>Model name when an LLM produced the analysis; null otherwise.</summary>
        public string? Model { get; set; }

        /// <summary>True when produced without an LLM (no AI provider configured, or it failed).</summary>
        public bool IsFallback { get; set; }

        /// <summary>Reason the fallback analyst was used (null when an LLM answered).</summary>
        public string? FallbackReason { get; set; }

        public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>One-paragraph executive summary of the drill outcome.</summary>
        public string Summary { get; set; } = string.Empty;

        /// <summary>Why the impact happened, referencing the observed facts.</summary>
        public string RootCause { get; set; } = string.Empty;

        /// <summary>Ordered steps to restore the cluster after this failure.</summary>
        public List<AnalystAction> RecoverySteps { get; set; } = new();

        /// <summary>Layout / configuration changes that would reduce future impact.</summary>
        public List<AnalystAction> Optimizations { get; set; } = new();
    }
}
