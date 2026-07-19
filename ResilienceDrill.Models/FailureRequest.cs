using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Request model for simulating a failure scenario
    /// </summary>
    public class FailureRequest
    {
        /// <summary>
        /// Type of failure to simulate
        /// </summary>
        public FailureType FailureType { get; set; }

        /// <summary>
        /// The value to match against (e.g., "AZ1" for AZ failure, "Colo-West" for Colo failure)
        /// Used for AZ, Colo, and Row failure types
        /// </summary>
        public string? Failure { get; set; }

        /// <summary>
        /// List of specific node names to fail (used for Nodes failure type)
        /// </summary>
        public List<string>? NodeNames { get; set; }
    }
}
