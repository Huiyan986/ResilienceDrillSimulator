using System.Text;

namespace FrontendService.Services
{
    /// <summary>
    /// Maps a report id to a stable Service Fabric partition key.
    /// Uses a 64-bit FNV-1a hash over the UTF-8 bytes of the id, reinterpreted as a
    /// signed <see cref="long"/>. Because the ReportStoreService partitions span the
    /// full Int64 range uniformly, the resulting key deterministically routes a given
    /// report id to the same partition regardless of the partition count — so the
    /// client stays partition-count agnostic.
    /// </summary>
    public static class ReportPartitionKeyResolver
    {
        private const ulong FnvOffsetBasis = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        /// <summary>
        /// Computes the stable partition key for a report id.
        /// </summary>
        public static long ResolveKey(string reportId)
        {
            var bytes = Encoding.UTF8.GetBytes(reportId ?? string.Empty);

            ulong hash = FnvOffsetBasis;
            foreach (var b in bytes)
            {
                hash ^= b;
                hash *= FnvPrime;
            }

            // Reinterpret the unsigned hash as a signed long (full Int64 range).
            return unchecked((long)hash);
        }
    }
}
