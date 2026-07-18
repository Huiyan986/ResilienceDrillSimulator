using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;

namespace FrontendService
{
    /// <summary>
    /// In-memory cache implementation for simulation data with TTL support
    /// </summary>
    public class SimulationMemoryCache : ISimulationCache
    {
        private readonly IMemoryCache _memoryCache;

        public SimulationMemoryCache(IMemoryCache memoryCache)
        {
            _memoryCache = memoryCache;
        }

        /// <summary>
        /// Get a value from cache
        /// </summary>
        public Task<T?> GetAsync<T>(string key)
        {
            _memoryCache.TryGetValue(key, out T? value);
            return Task.FromResult(value);
        }

        /// <summary>
        /// Set a value in cache with optional expiration (default: 10 minutes)
        /// </summary>
        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
        {
            var options = new MemoryCacheEntryOptions();

            if (expiration.HasValue)
            {
                options.AbsoluteExpirationRelativeToNow = expiration.Value;
            }
            else
            {
                // Default: 10 minutes
                options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            }

            _memoryCache.Set(key, value, options);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Remove a value from cache
        /// </summary>
        public Task RemoveAsync(string key)
        {
            _memoryCache.Remove(key);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Check if a key exists in cache
        /// </summary>
        public Task<bool> ExistsAsync(string key)
        {
            return Task.FromResult(_memoryCache.TryGetValue(key, out _));
        }
    }
}
