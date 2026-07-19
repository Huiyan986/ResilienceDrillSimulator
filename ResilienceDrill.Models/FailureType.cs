namespace ResilienceDrill.Models
{
    /// <summary>
    /// Types of failure scenarios that can be simulated
    /// </summary>
    public enum FailureType
    {
        /// <summary>
        /// Availability Zone failure
        /// </summary>
        AZ,

        /// <summary>
        /// Colocation failure
        /// </summary>
        Colo,

        /// <summary>
        /// Row failure
        /// </summary>
        Row,

        /// <summary>
        /// Specific nodes failure
        /// </summary>
        Nodes
    }
}
