using ResilienceDrill.Models;

namespace FrontendService.Data
{
    /// <summary>
    /// Provides an in-memory sample cluster for demonstration and testing.
    /// Delegates topology construction to the shared <see cref="SampleClusterFactory"/>.
    /// </summary>
    public class SampleClusterProvider
    {
        private readonly Cluster _sampleCluster;

        public SampleClusterProvider()
        {
            _sampleCluster = SampleClusterFactory.BuildSampleCluster();
        }

        /// <summary>
        /// Gets a fresh copy of the sample cluster (with all nodes healthy)
        /// </summary>
        public Cluster GetCluster()
        {
            // Return a deep copy so each simulation starts fresh
            return SampleClusterFactory.CloneCluster(_sampleCluster);
        }
    }
}
