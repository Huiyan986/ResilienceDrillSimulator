using System;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// A catalog entry describing a real cluster available for import, sourced from
    /// the cluster-level resiliency snapshot. This is metadata only; it carries no
    /// topology and is used to populate the cluster picker.
    /// </summary>
    public class ClusterSummary
    {
        /// <summary>Cluster name, used as the import key.</summary>
        public string ClusterName { get; set; } = string.Empty;

        /// <summary>Fleet the cluster belongs to (for example WARP or PilotFish).</summary>
        public string Fleet { get; set; } = string.Empty;

        /// <summary>Total partitions reported for the cluster.</summary>
        public int TotalPartitions { get; set; }

        /// <summary>Number of distinct availability zones spanned by the cluster.</summary>
        public int DistinctAZs { get; set; }

        /// <summary>Number of distinct colos spanned by the cluster.</summary>
        public int DistinctColos { get; set; }

        /// <summary>Number of distinct rows spanned by the cluster.</summary>
        public int DistinctRows { get; set; }

        /// <summary>
        /// Whether AZ resilience is expected for this cluster. Null when no
        /// expectation has been configured upstream.
        /// </summary>
        public bool? ExpectedAZResilience { get; set; }

        /// <summary>Whether colo resilience is expected. Null when not configured.</summary>
        public bool? ExpectedColoResilience { get; set; }

        /// <summary>Whether row resilience is expected. Null when not configured.</summary>
        public bool? ExpectedRowResilience { get; set; }

        /// <summary>Partitions currently not AZ-resilient.</summary>
        public int AZNonResilientPartitions { get; set; }

        /// <summary>Partitions currently not colo-resilient.</summary>
        public int ColoNonResilientPartitions { get; set; }

        /// <summary>Partitions currently not row-resilient.</summary>
        public int RowNonResilientPartitions { get; set; }

        /// <summary>Partitions currently unavailable.</summary>
        public int UnavailablePartitions { get; set; }

        /// <summary>Partitions currently in quorum loss.</summary>
        public int InQuorumLossPartitions { get; set; }

        /// <summary>When the aggregate snapshot was produced.</summary>
        public DateTime? SnapshotTime { get; set; }

        /// <summary>Timestamp of the newest underlying source data.</summary>
        public DateTime? LatestSourceData { get; set; }

        /// <summary>
        /// Whether the underlying data is considered stale. Drills run against stale
        /// snapshots may not reflect the current state of the cluster.
        /// </summary>
        public bool IsStale { get; set; }

        /// <summary>
        /// Whether a partition snapshot is actually obtainable for this cluster.
        /// Always true against live Kusto; offline this is true only for clusters
        /// that have a fixture on disk, so the UI can avoid offering an import that
        /// is guaranteed to fail.
        /// </summary>
        public bool SnapshotAvailable { get; set; } = true;

        /// <summary>
        /// Returns whether resilience is expected at the given scope, or null when
        /// no expectation is configured.
        /// </summary>
        public bool? ExpectedResilienceFor(FailureType scope) => scope switch
        {
            FailureType.AZ => ExpectedAZResilience,
            FailureType.Colo => ExpectedColoResilience,
            FailureType.Row => ExpectedRowResilience,
            _ => null
        };
    }
}
