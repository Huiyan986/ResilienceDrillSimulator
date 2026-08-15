namespace ResilienceDrill.Models
{
    /// <summary>
    /// Strategy used to place a partition's replicas onto cluster nodes when
    /// building a topology from a <see cref="ClusterSpec"/>.
    /// </summary>
    public enum PlacementStrategy
    {
        /// <summary>
        /// Spread replicas across as many distinct AZs as possible (primary first),
        /// using round-robin balancing. Maximizes AZ-level resilience.
        /// </summary>
        MaxAZSpread,

        /// <summary>
        /// Pack a partition's replicas into as few Colos as possible.
        /// Lower cross-Colo latency but weaker Colo-level resilience.
        /// </summary>
        PackByColo,

        /// <summary>
        /// Place replicas on randomly selected nodes.
        /// </summary>
        Random,

        /// <summary>
        /// Use the explicit per-partition node assignment supplied via
        /// <see cref="ManualPlacement"/>.
        /// </summary>
        Manual
    }
}
