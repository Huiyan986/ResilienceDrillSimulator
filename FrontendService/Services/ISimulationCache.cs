using System;
using System.Threading.Tasks;

namespace FrontendService
{
    /// <summary>
    /// Interface for simulation data caching with TTL support
    /// </summary>
    public interface ISimulationCache
    {
        /// <summary>
        /// Get a value from cache
        /// </summary>
        Task<T?> GetAsync<T>(string key);

        /// <summary>
        /// Set a value in cache with optional expiration
        /// </summary>
        Task SetAsync<T>(string key, T value, TimeSpan? expiration = null);

        /// <summary>
        /// Remove a value from cache
        /// </summary>
        Task RemoveAsync(string key);

        /// <summary>
        /// Check if a key exists in cache
        /// </summary>
        Task<bool> ExistsAsync(string key);
    }
}
