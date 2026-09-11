namespace ResilienceDrill.Models
{
    /// <summary>
    /// Resilience verdicts carried over verbatim from the source snapshot for an
    /// imported partition. These values are never used to drive the simulation;
    /// they exist so the engine's own computation can be cross-checked against the
    /// upstream ground truth.
    /// </summary>
    public class ImportedResilience
    {
        /// <summary>Upstream verdict: is the partition AZ-resilient?</summary>
        public bool IsAZResilient { get; set; }

        /// <summary>Upstream verdict: is the partition colo-resilient?</summary>
        public bool IsColoResilient { get; set; }

        /// <summary>Upstream verdict: is the partition row-resilient?</summary>
        public bool IsRowResilient { get; set; }

        /// <summary>Maximum ready replicas concentrated in any single AZ.</summary>
        public int MaxInAnyAZ { get; set; }

        /// <summary>Maximum ready replicas concentrated in any single colo.</summary>
        public int MaxInAnyColo { get; set; }

        /// <summary>Maximum ready replicas concentrated in any single row.</summary>
        public int MaxInAnyRow { get; set; }

        /// <summary>Ready replica count reported upstream.</summary>
        public int TotalReadyReplicas { get; set; }

        /// <summary>Returns the upstream verdict for the given scope.</summary>
        public bool IsResilientFor(FailureType scope) => scope switch
        {
            FailureType.AZ => IsAZResilient,
            FailureType.Colo => IsColoResilient,
            FailureType.Row => IsRowResilient,
            _ => false
        };

        /// <summary>Returns the upstream max-in-unit concentration for the given scope.</summary>
        public int MaxInAnyUnitFor(FailureType scope) => scope switch
        {
            FailureType.AZ => MaxInAnyAZ,
            FailureType.Colo => MaxInAnyColo,
            FailureType.Row => MaxInAnyRow,
            _ => 0
        };
    }
}
