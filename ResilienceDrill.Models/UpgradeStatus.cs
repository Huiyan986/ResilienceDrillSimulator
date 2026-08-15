using System;
using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Snapshot of the application's Service Fabric upgrade progress, exposed for
    /// observability. When the app is not running inside a cluster (e.g. tests or
    /// local non-SF hosting), <see cref="Available"/> is <c>false</c>.
    /// </summary>
    public class UpgradeStatus
    {
        /// <summary>
        /// True when upgrade progress could be queried from the cluster.
        /// </summary>
        public bool Available { get; set; }

        /// <summary>
        /// True when an upgrade is currently rolling out.
        /// </summary>
        public bool InProgress { get; set; }

        /// <summary>
        /// SF upgrade state (e.g. RollingForwardInProgress, RollingForwardCompleted,
        /// RollingBackInProgress, Failed).
        /// </summary>
        public string? UpgradeState { get; set; }

        /// <summary>
        /// Target application type version of the (last) upgrade.
        /// </summary>
        public string? TargetAppTypeVersion { get; set; }

        /// <summary>
        /// The upgrade domain currently being processed, if any.
        /// </summary>
        public string? CurrentUpgradeDomain { get; set; }

        /// <summary>
        /// Upgrade domains already completed.
        /// </summary>
        public List<string> CompletedUpgradeDomains { get; set; } = new();

        /// <summary>
        /// Upgrade domains still pending.
        /// </summary>
        public List<string> PendingUpgradeDomains { get; set; } = new();

        /// <summary>
        /// When the upgrade started (UTC), if an upgrade is/was in progress.
        /// </summary>
        public DateTime? StartTimestampUtc { get; set; }

        /// <summary>
        /// Failure reason when the upgrade failed or was rolled back.
        /// </summary>
        public string? FailureReason { get; set; }
    }
}
