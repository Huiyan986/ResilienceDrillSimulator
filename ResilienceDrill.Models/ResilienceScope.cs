namespace ResilienceDrill.Models
{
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
    }
}
