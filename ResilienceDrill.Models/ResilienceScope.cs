namespace ResilienceDrill.Models
{
    /// <summary>
    /// Readiness impact of losing a single instance within a scope (one AZ / Colo / Row).
    /// </summary>
    public class ScopeInstanceResult
    {
        /// <summary>The instance that was failed (e.g. "AZ1").</summary>
        public string Instance { get; set; } = string.Empty;

        /// <summary>Cluster readiness (%) remaining after this single instance fails.</summary>
        public double ReadinessPercent { get; set; }

        /// <summary>Total partitions in the cluster.</summary>
        public int TotalPartitions { get; set; }

        /// <summary>Partitions that became unhealthy (NoPrimary or QuorumLost) after the failure.</summary>
        public int ImpactedPartitions { get; set; }
    }

    /// <summary>
    /// Assessment of cluster resilience across different failure scopes
    /// </summary>
    public class ResilienceScope
    {
        /// <summary>
        /// Can the cluster tolerate loss of any single AZ?
        /// </summary>
        public bool AZResilient { get; set; }

        /// <summary>
        /// Can the cluster tolerate loss of any single Colo?
        /// </summary>
        public bool ColoResilient { get; set; }

        /// <summary>
        /// Can the cluster tolerate loss of any single Row?
        /// </summary>
        public bool RowResilient { get; set; }

        /// <summary>
        /// List of AZ names tested
        /// </summary>
        public string[]? TestedAZs { get; set; }

        /// <summary>
        /// List of Colo names tested
        /// </summary>
        public string[]? TestedColos { get; set; }

        /// <summary>
        /// List of Row names tested
        /// </summary>
        public string[]? TestedRows { get; set; }

        /// <summary>
        /// Per-instance remaining readiness when each single AZ is failed.
        /// </summary>
        public List<ScopeInstanceResult> AZResults { get; set; } = new();

        /// <summary>
        /// Per-instance remaining readiness when each single Colo is failed.
        /// </summary>
        public List<ScopeInstanceResult> ColoResults { get; set; } = new();

        /// <summary>
        /// Per-instance remaining readiness when each single Row is failed.
        /// </summary>
        public List<ScopeInstanceResult> RowResults { get; set; } = new();
    }
}
