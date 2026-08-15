// FrontendService.Tests/Unit/ReportPartitionKeyResolverTests.cs
using System;
using System.Collections.Generic;
using System.Linq;
using FrontendService.Services;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ReportPartitionKeyResolverTests
{
    [TestMethod]
    public void ResolveKey_IsStableForSameId()
    {
        var id = Guid.NewGuid().ToString();
        Assert.AreEqual(ReportPartitionKeyResolver.ResolveKey(id),
                        ReportPartitionKeyResolver.ResolveKey(id));
    }

    [TestMethod]
    public void ResolveKey_DiffersForDifferentIds()
    {
        var a = ReportPartitionKeyResolver.ResolveKey("report-A");
        var b = ReportPartitionKeyResolver.ResolveKey("report-B");
        Assert.AreNotEqual(a, b);
    }

    [TestMethod]
    public void ResolveKey_EmptyOrNull_DoesNotThrow()
    {
        // Null and empty both hash to the FNV offset basis reinterpreted as long.
        var fromNull = ReportPartitionKeyResolver.ResolveKey(null!);
        var fromEmpty = ReportPartitionKeyResolver.ResolveKey(string.Empty);
        Assert.AreEqual(fromNull, fromEmpty);
    }

    [TestMethod]
    public void ResolveKey_DistributesAcrossPartitions()
    {
        // Map many ids into 3 partitions (full Int64 range split into 3 equal bands)
        // and assert every partition receives at least one id.
        const int partitionCount = 3;
        var buckets = new HashSet<int>();

        for (int i = 0; i < 300; i++)
        {
            var key = ReportPartitionKeyResolver.ResolveKey(Guid.NewGuid().ToString());
            // Shift into unsigned space to bucket evenly across [0, 3).
            var normalized = unchecked((ulong)key) - unchecked((ulong)long.MinValue);
            var bucket = (int)(normalized / (ulong.MaxValue / (ulong)partitionCount + 1));
            buckets.Add(Math.Min(bucket, partitionCount - 1));
        }

        Assert.AreEqual(partitionCount, buckets.Count,
            "Keys should distribute across all partitions");
    }
}
