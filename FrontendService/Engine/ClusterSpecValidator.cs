using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Result of validating a <see cref="ClusterSpec"/>.
    /// </summary>
    public sealed class ClusterSpecValidationResult
    {
        public bool IsValid => Errors.Count == 0;
        public List<string> Errors { get; } = new();
    }

    /// <summary>
    /// Validates a <see cref="ClusterSpec"/> before it is handed to
    /// <see cref="ClusterBuilder"/>. Guards against empty dimensions, duplicate or
    /// dangling node references, non-positive counts, and infeasible manual placements.
    /// </summary>
    public class ClusterSpecValidator
    {
        /// <summary>
        /// Validates the spec and returns all detected errors.
        /// </summary>
        public ClusterSpecValidationResult Validate(ClusterSpec spec)
        {
            var result = new ClusterSpecValidationResult();

            if (spec == null)
            {
                result.Errors.Add("ClusterSpec is null.");
                return result;
            }

            if (string.IsNullOrWhiteSpace(spec.Name))
            {
                result.Errors.Add("Topology Name is required.");
            }

            // Must produce at least one node.
            var generatedCount = spec.NodeGroups?.Sum(g => g.Count) ?? 0;
            var explicitCount = spec.ExplicitNodes?.Count ?? 0;
            if (generatedCount + explicitCount == 0)
            {
                result.Errors.Add("At least one node is required (NodeGroups or ExplicitNodes).");
            }

            // Node group validation.
            if (spec.NodeGroups != null)
            {
                for (int i = 0; i < spec.NodeGroups.Count; i++)
                {
                    var g = spec.NodeGroups[i];
                    if (string.IsNullOrWhiteSpace(g.AZ) ||
                        string.IsNullOrWhiteSpace(g.Colo) ||
                        string.IsNullOrWhiteSpace(g.Row))
                    {
                        result.Errors.Add($"NodeGroup[{i}] must specify AZ, Colo and Row.");
                    }
                    if (g.Count <= 0)
                    {
                        result.Errors.Add($"NodeGroup[{i}] Count must be greater than 0.");
                    }
                }
            }

            // Compute the effective set of node names the builder will produce.
            var nodeNames = ComputeNodeNames(spec);

            // Duplicate node names.
            var duplicates = nodeNames
                .GroupBy(n => n)
                .Where(grp => grp.Count() > 1)
                .Select(grp => grp.Key)
                .ToList();
            foreach (var dup in duplicates)
            {
                result.Errors.Add($"Duplicate node name '{dup}'.");
            }

            var nodeNameSet = new HashSet<string>(nodeNames);

            // Explicit node field validation.
            if (spec.ExplicitNodes != null)
            {
                foreach (var n in spec.ExplicitNodes)
                {
                    if (string.IsNullOrWhiteSpace(n.Name))
                    {
                        result.Errors.Add("ExplicitNode with empty Name.");
                    }
                    if (string.IsNullOrWhiteSpace(n.AZ) ||
                        string.IsNullOrWhiteSpace(n.Colo) ||
                        string.IsNullOrWhiteSpace(n.Row))
                    {
                        result.Errors.Add($"ExplicitNode '{n.Name}' must specify AZ, Colo and Row.");
                    }
                }
            }

            // Application validation.
            if (spec.Applications == null || spec.Applications.Count == 0)
            {
                result.Errors.Add("At least one application is required.");
            }
            else
            {
                var serviceNames = new HashSet<string>();
                foreach (var app in spec.Applications)
                {
                    if (string.IsNullOrWhiteSpace(app.ServiceName))
                    {
                        result.Errors.Add("Application with empty ServiceName.");
                        continue;
                    }
                    if (!serviceNames.Add(app.ServiceName))
                    {
                        result.Errors.Add($"Duplicate application ServiceName '{app.ServiceName}'.");
                    }
                    if (app.PartitionCount <= 0)
                    {
                        result.Errors.Add($"Application '{app.ServiceName}' PartitionCount must be greater than 0.");
                    }
                    if (app.TargetReplicaSetSize <= 0)
                    {
                        result.Errors.Add($"Application '{app.ServiceName}' TargetReplicaSetSize must be greater than 0.");
                    }

                    // Manual placement references must point at real nodes.
                    var effective = app.Strategy ?? spec.DefaultStrategy;
                    if (effective == PlacementStrategy.Manual)
                    {
                        if (app.ManualPlacements.Count == 0)
                        {
                            result.Errors.Add($"Application '{app.ServiceName}' uses Manual placement but has no ManualPlacements.");
                        }
                        foreach (var mp in app.ManualPlacements)
                        {
                            if (mp.NodeNames.Count == 0)
                            {
                                result.Errors.Add($"ManualPlacement for '{mp.PartitionId}' has no node names.");
                            }
                            foreach (var name in mp.NodeNames)
                            {
                                if (!nodeNameSet.Contains(name))
                                {
                                    result.Errors.Add($"ManualPlacement for '{mp.PartitionId}' references unknown node '{name}'.");
                                }
                            }
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Mirrors the node-name generation in <see cref="ClusterBuilder"/> so manual
        /// references and duplicates can be validated ahead of the build.
        /// </summary>
        private static List<string> ComputeNodeNames(ClusterSpec spec)
        {
            var names = new List<string>();
            var prefixCounters = new Dictionary<string, int>();

            if (spec.NodeGroups != null)
            {
                foreach (var group in spec.NodeGroups)
                {
                    var prefix = string.IsNullOrWhiteSpace(group.NamePrefix)
                        ? $"{group.AZ}-{group.Colo}-{group.Row}"
                        : group.NamePrefix!;

                    for (int i = 0; i < group.Count; i++)
                    {
                        prefixCounters.TryGetValue(prefix, out var seq);
                        seq++;
                        prefixCounters[prefix] = seq;
                        names.Add($"{prefix}-{seq:D2}");
                    }
                }
            }

            if (spec.ExplicitNodes != null)
            {
                foreach (var n in spec.ExplicitNodes)
                {
                    if (!names.Contains(n.Name) && !string.IsNullOrWhiteSpace(n.Name))
                    {
                        names.Add(n.Name);
                    }
                }
            }

            return names;
        }
    }
}
