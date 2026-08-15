using System;
using System.Fabric;
using System.Linq;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Services
{
    /// <summary>
    /// Reads upgrade progress via <see cref="FabricClient"/>. Degrades gracefully to
    /// <c>Available=false</c> when no SF cluster is reachable (tests / local hosting).
    /// </summary>
    public sealed class UpgradeStatusProvider : IUpgradeStatusProvider
    {
        private static readonly Uri ApplicationUri =
            new("fabric:/ResilienceDrillSimulator");

        public async Task<UpgradeStatus> GetUpgradeStatusAsync()
        {
            try
            {
                using var fabricClient = new FabricClient();
                var progress = await fabricClient.ApplicationManager
                    .GetApplicationUpgradeProgressAsync(ApplicationUri);

                var state = progress.UpgradeState;
                var status = new UpgradeStatus
                {
                    Available = true,
                    InProgress =
                        state == ApplicationUpgradeState.RollingForwardInProgress ||
                        state == ApplicationUpgradeState.RollingForwardPending ||
                        state == ApplicationUpgradeState.RollingBackInProgress,
                    UpgradeState = state.ToString(),
                    TargetAppTypeVersion = progress.TargetApplicationTypeVersion,
                    CurrentUpgradeDomain = progress.CurrentUpgradeDomainProgress?.UpgradeDomainName,
                    StartTimestampUtc = progress.StartTimestampUtc,
                    FailureReason = progress.FailureReason?.ToString()
                };

                if (progress.UpgradeDomains != null)
                {
                    foreach (var ud in progress.UpgradeDomains)
                    {
                        if (ud.State == UpgradeDomainState.Completed)
                        {
                            status.CompletedUpgradeDomains.Add(ud.Name);
                        }
                        else
                        {
                            status.PendingUpgradeDomains.Add(ud.Name);
                        }
                    }
                }

                return status;
            }
            catch (Exception)
            {
                // No cluster reachable (tests / local non-SF hosting), or no upgrade info.
                return new UpgradeStatus { Available = false, InProgress = false };
            }
        }
    }
}
