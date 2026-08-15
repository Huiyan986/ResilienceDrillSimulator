using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Services
{
    /// <summary>
    /// Reads the application's Service Fabric upgrade progress for observability.
    /// </summary>
    public interface IUpgradeStatusProvider
    {
        /// <summary>
        /// Gets a snapshot of upgrade progress. Returns a status with
        /// <see cref="UpgradeStatus.Available"/> = false when the cluster cannot be
        /// queried (e.g. tests / local non-SF hosting).
        /// </summary>
        Task<UpgradeStatus> GetUpgradeStatusAsync();
    }
}
