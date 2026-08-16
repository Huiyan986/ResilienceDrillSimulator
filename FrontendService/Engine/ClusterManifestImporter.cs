using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Result of parsing a Service Fabric ClusterManifest.xml: the discovered nodes
    /// plus the cluster name.
    /// </summary>
    public sealed class ParsedManifest
    {
        public string ClusterName { get; set; } = string.Empty;
        public List<Node> Nodes { get; set; } = new();
    }

    /// <summary>
    /// Imports a real Service Fabric <c>ClusterManifest.xml</c> into the drill domain
    /// model. Parses the node list (mapping each node's <c>FaultDomain</c> segments
    /// <c>fd:/AZ/Colo/Row</c> onto <see cref="Node.AZ"/>/<see cref="Node.Colo"/>/<see cref="Node.Row"/>),
    /// then auto-generates a sample application so drills can compute readiness against
    /// the real node distribution.
    /// </summary>
    public class ClusterManifestImporter
    {
        private readonly ClusterBuilder _builder;

        public ClusterManifestImporter(ClusterBuilder builder)
        {
            _builder = builder;
        }

        /// <summary>
        /// Parses the node list from a ClusterManifest.xml document. Namespace-agnostic
        /// (matches by local element/attribute name) so it tolerates the various
        /// Infrastructure shapes (WindowsServer/Linux/PaaS).
        /// </summary>
        public ParsedManifest ParseNodes(string manifestXml)
        {
            if (string.IsNullOrWhiteSpace(manifestXml))
            {
                throw new ArgumentException("Manifest XML is empty.", nameof(manifestXml));
            }

            XDocument doc;
            try
            {
                doc = XDocument.Parse(manifestXml);
            }
            catch (Exception ex)
            {
                throw new ArgumentException($"Invalid ClusterManifest XML: {ex.Message}", nameof(manifestXml));
            }

            var result = new ParsedManifest
            {
                ClusterName = AttrByLocalName(doc.Root, "Name") ?? "ImportedCluster"
            };

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var nodeEl in doc.Descendants().Where(e => e.Name.LocalName == "Node"))
            {
                var name = AttrByLocalName(nodeEl, "NodeName");
                if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
                {
                    // Skip elements named "Node" that are not infrastructure nodes,
                    // or duplicates.
                    continue;
                }

                var fd = AttrByLocalName(nodeEl, "FaultDomain") ?? string.Empty;
                var ud = AttrByLocalName(nodeEl, "UpgradeDomain") ?? string.Empty;
                var (az, colo, row) = MapFaultDomain(fd, ud);

                result.Nodes.Add(new Node
                {
                    Name = name!,
                    AZ = az,
                    Colo = colo,
                    Row = row,
                    IsLost = false
                });
            }

            return result;
        }

        /// <summary>
        /// Builds a drill <see cref="Cluster"/> from parsed manifest nodes plus an
        /// auto-generated sample application, reusing <see cref="ClusterBuilder"/>.
        /// </summary>
        public Cluster BuildCluster(
            ParsedManifest parsed,
            string? topologyName = null,
            int partitionCount = 8,
            int replicaSetSize = 3,
            string serviceName = "SampleService")
        {
            if (parsed.Nodes.Count == 0)
            {
                throw new InvalidOperationException("Manifest contains no nodes to import.");
            }

            // Cap replica set size to available nodes; scale the partition count up to
            // at least the node count (capped) so — combined with per-partition rotated
            // placement — replicas cover the whole cluster and failing ANY AZ/Colo/Row
            // shows real impact (otherwise replicas concentrate on a few nodes).
            var rss = Math.Max(1, Math.Min(replicaSetSize, parsed.Nodes.Count));
            var pc = Math.Min(60, Math.Max(partitionCount, parsed.Nodes.Count));

            var spec = new ClusterSpec
            {
                Name = string.IsNullOrWhiteSpace(topologyName) ? parsed.ClusterName : topologyName!,
                ClusterId = parsed.ClusterName,
                NodeGroups = new(),
                ExplicitNodes = parsed.Nodes,
                DefaultStrategy = PlacementStrategy.MaxAZSpread,
                Applications = new()
                {
                    new AppSpec
                    {
                        ServiceName = serviceName,
                        PartitionCount = pc,
                        TargetReplicaSetSize = rss
                    }
                }
            };

            return _builder.Build(spec);
        }

        /// <summary>
        /// Maps a FaultDomain string (e.g. <c>fd:/AZ1/Colo-East/Row-A</c>) onto
        /// AZ/Colo/Row. Falls back gracefully when fewer than three segments exist
        /// (AZ = 1st segment, Colo = 2nd, Row = 3rd; UpgradeDomain used as a Row
        /// fallback when Row is absent).
        /// </summary>
        public static (string az, string colo, string row) MapFaultDomain(string faultDomain, string upgradeDomain)
        {
            var trimmed = (faultDomain ?? string.Empty).Trim();
            // Strip a leading "fd:/" or "fd:" prefix.
            if (trimmed.StartsWith("fd:/", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(4);
            }
            else if (trimmed.StartsWith("fd:", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(3);
            }

            var segments = trimmed
                .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var az = segments.Length > 0 ? segments[0] : "AZ-Unknown";
            var colo = segments.Length > 1 ? segments[1] : "Colo-Unknown";
            var row = segments.Length > 2
                ? segments[2]
                : (string.IsNullOrWhiteSpace(upgradeDomain) ? "Row-Unknown" : upgradeDomain);

            return (az, colo, row);
        }

        private static string? AttrByLocalName(XElement? el, string localName)
        {
            if (el == null)
            {
                return null;
            }
            var attr = el.Attributes().FirstOrDefault(a => a.Name.LocalName == localName);
            return attr?.Value;
        }
    }
}
