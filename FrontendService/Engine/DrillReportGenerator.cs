using System;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Generates comprehensive drill reports from simulation results
    /// </summary>
    public class DrillReportGenerator
    {
        /// <summary>
        /// Generates a drill report from a simulation
        /// </summary>
        /// <param name="failureScenario">The failure scenario that was simulated</param>
        /// <param name="beforeReadiness">Readiness before the failure</param>
        /// <param name="afterReadiness">Readiness after the failure</param>
        /// <param name="affectedResources">Nodes and replicas affected by the failure</param>
        /// <param name="resilienceAnalysis">Optional resilience scope analysis</param>
        /// <returns>A comprehensive drill report</returns>
        public DrillReport GenerateReport(
            FailureRequest failureScenario,
            ReadinessResult beforeReadiness,
            ReadinessResult afterReadiness,
            AffectedResult affectedResources,
            ResilienceScope? resilienceAnalysis = null)
        {
            var report = new DrillReport
            {
                Id = Guid.NewGuid().ToString(),
                Timestamp = DateTime.UtcNow,
                FailureScenario = failureScenario,
                BeforeReadinessPercent = beforeReadiness.ReadinessPercent,
                AfterReadinessPercent = afterReadiness.ReadinessPercent,
                AfterReadiness = afterReadiness,
                AffectedResources = affectedResources,
                ImpactedPartitions = CalculateImpactedPartitions(afterReadiness),
                ResilienceAnalysis = resilienceAnalysis
            };

            return report;
        }

        /// <summary>
        /// Calculates the number of partitions impacted (not healthy)
        /// </summary>
        private int CalculateImpactedPartitions(ReadinessResult readiness)
        {
            return readiness.PartitionHealthDetails
                .Count(p => p.Status != PartitionHealthStatus.Healthy);
        }
    }
}
