using System;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Service Fabric replica status, parsed from the first token of the composite
    /// state string reported by the resiliency snapshot (for example "Ready Up").
    /// </summary>
    public enum ReplicaStatus
    {
        /// <summary>State could not be determined.</summary>
        Unknown = 0,
        Ready,
        InBuild,
        Standby,
        Down,
        Dropped
    }

    /// <summary>
    /// Service Fabric node status, parsed from the second token of the composite
    /// state string reported by the resiliency snapshot (for example "Ready Up").
    /// </summary>
    public enum NodeStatus
    {
        /// <summary>State could not be determined.</summary>
        Unknown = 0,
        Up,
        Down,
        Enabling,
        Disabling,
        Disabled,
        Removed
    }

    /// <summary>
    /// Service Fabric partition status as reported by the resiliency snapshot.
    /// </summary>
    public enum PartitionStatus
    {
        /// <summary>State could not be determined.</summary>
        Unknown = 0,
        Ready,
        NotReady,
        InQuorumLoss,
        Reconfiguring,
        Deleting
    }

    /// <summary>
    /// Lenient parsers for the snapshot status strings. Unrecognized values map to
    /// <c>Unknown</c> rather than throwing, because the upstream telemetry may emit
    /// values not yet observed in sample data.
    /// </summary>
    public static class SnapshotStatusParser
    {
        /// <summary>
        /// Splits a composite state string such as "Ready Up" or "Dropped Down" into
        /// its replica and node status parts. Missing or unrecognized parts yield
        /// <see cref="ReplicaStatus.Unknown"/> / <see cref="NodeStatus.Unknown"/>.
        /// </summary>
        public static (ReplicaStatus Replica, NodeStatus Node) ParseCompositeState(string? state)
        {
            if (string.IsNullOrWhiteSpace(state))
            {
                return (ReplicaStatus.Unknown, NodeStatus.Unknown);
            }

            var parts = state.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var replica = parts.Length > 0 ? ParseReplicaStatus(parts[0]) : ReplicaStatus.Unknown;
            var node = parts.Length > 1 ? ParseNodeStatus(parts[1]) : NodeStatus.Unknown;
            return (replica, node);
        }

        /// <summary>Parses a replica status token, returning Unknown when unrecognized.</summary>
        public static ReplicaStatus ParseReplicaStatus(string? value) =>
            Enum.TryParse<ReplicaStatus>(value, ignoreCase: true, out var parsed)
                ? parsed
                : ReplicaStatus.Unknown;

        /// <summary>Parses a node status token, returning Unknown when unrecognized.</summary>
        public static NodeStatus ParseNodeStatus(string? value) =>
            Enum.TryParse<NodeStatus>(value, ignoreCase: true, out var parsed)
                ? parsed
                : NodeStatus.Unknown;

        /// <summary>Parses a partition status, returning Unknown when unrecognized.</summary>
        public static PartitionStatus ParsePartitionStatus(string? value) =>
            Enum.TryParse<PartitionStatus>(value, ignoreCase: true, out var parsed)
                ? parsed
                : PartitionStatus.Unknown;

        /// <summary>
        /// Parses a replica role. The snapshot reports only "Primary" / "Secondary";
        /// anything else falls back to <see cref="ReplicaRole.Secondary"/>.
        /// </summary>
        public static ReplicaRole ParseReplicaRole(string? value) =>
            string.Equals(value, "Primary", StringComparison.OrdinalIgnoreCase)
                ? ReplicaRole.Primary
                : ReplicaRole.Secondary;
    }
}
