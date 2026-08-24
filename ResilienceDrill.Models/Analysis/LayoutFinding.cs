namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// A structural problem detected in the cluster layout (placement quality),
    /// independent of the specific failure that was simulated.
    /// </summary>
    public class LayoutFinding
    {
        /// <summary>Stable machine-readable code, e.g. "SPOF_AZ", "REPLICA_CONCENTRATION".</summary>
        public string Code { get; set; } = string.Empty;

        public FindingSeverity Severity { get; set; }

        public string Title { get; set; } = string.Empty;

        /// <summary>Explanation of why this is a problem.</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>Concrete evidence (node / partition / domain names) backing the finding.</summary>
        public List<string> Evidence { get; set; } = new();

        /// <summary>Suggested remediation for this specific finding.</summary>
        public string Recommendation { get; set; } = string.Empty;
    }
}
