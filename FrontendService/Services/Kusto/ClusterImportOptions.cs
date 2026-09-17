namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Configuration for the real-cluster import feature, bound from the
    /// "ClusterImport" configuration section.
    /// </summary>
    public class ClusterImportOptions
    {
        /// <summary>Configuration section name.</summary>
        public const string SectionName = "ClusterImport";

        /// <summary>
        /// When true, query Kusto directly. When false (the default), read the
        /// offline JSON fixtures from <see cref="OfflineDataPath"/> so the feature
        /// works with no Kusto access.
        /// </summary>
        public bool UseKusto { get; set; }

        /// <summary>
        /// Directory holding the offline Kusto JSON fixtures. Relative paths are
        /// resolved against the content root and then against the repository root.
        /// </summary>
        public string OfflineDataPath { get; set; } = "TestData/Kusto";

        /// <summary>File name of the cluster catalog fixture.</summary>
        public string CatalogFileName { get; set; } = "cluster-catalog.json";

        /// <summary>
        /// Maximum number of partitions accepted from a single import. Guards
        /// against pulling an unbounded snapshot from a very large cluster.
        /// </summary>
        public int MaxPartitions { get; set; } = 20000;

        /// <summary>
        /// How long a cached catalog stays fresh before it is re-fetched, in minutes.
        /// </summary>
        public int CatalogCacheMinutes { get; set; } = 15;

        /// <summary>
        /// Age beyond which a cluster snapshot is flagged as stale in the catalog,
        /// in minutes. Mirrors the upstream dashboard's 1 hour threshold.
        /// </summary>
        public int StaleAfterMinutes { get; set; } = 60;

        /// <summary>Kusto cluster URI, used only when <see cref="UseKusto"/> is true.</summary>
        public string KustoClusterUri { get; set; } = string.Empty;

        /// <summary>Kusto database name, used only when <see cref="UseKusto"/> is true.</summary>
        public string KustoDatabase { get; set; } = string.Empty;

        /// <summary>
        /// How to authenticate to Kusto. Defaults to the unattended credential chain,
        /// which is correct in Azure but cannot work for a local developer sign-in;
        /// see <see cref="KustoAuthMode"/> for the alternatives.
        /// </summary>
        public KustoAuthMode AuthMode { get; set; } = KustoAuthMode.Default;

        /// <summary>
        /// Bearer token used when <see cref="AuthMode"/> is
        /// <see cref="KustoAuthMode.AccessToken"/>. Prefer the KUSTO_ACCESS_TOKEN
        /// environment variable so the token never lands in source control.
        /// </summary>
        public string AccessToken { get; set; } = string.Empty;

        /// <summary>
        /// File holding the bearer token when <see cref="AuthMode"/> is
        /// <see cref="KustoAuthMode.AccessToken"/>. Defaults to
        /// <c>%ProgramData%\ResilienceDrillSimulator\kusto-token.txt</c>, which both
        /// the interactive user and the service account can reach. Re-read on every
        /// request so refreshing the token needs no restart.
        /// </summary>
        public string AccessTokenFilePath { get; set; } = string.Empty;

        /// <summary>
        /// Optional Azure AD tenant to authenticate against. Leave empty to use the
        /// credential's default tenant.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;
    }
}
