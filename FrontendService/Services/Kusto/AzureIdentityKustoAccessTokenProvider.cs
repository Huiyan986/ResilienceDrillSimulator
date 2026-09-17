using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Options;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// How the service obtains an Azure AD token for Kusto.
    /// </summary>
    public enum KustoAuthMode
    {
        /// <summary>
        /// Managed identity or environment-configured service principal. This is the
        /// only mode that works unattended, and is the right choice in Azure.
        /// </summary>
        Default = 0,

        /// <summary>
        /// Device code flow: the service logs a code, a human completes sign-in in
        /// any browser. Works from a non-interactive service account, and the
        /// resulting token is cached on disk so it survives restarts.
        /// </summary>
        DeviceCode,

        /// <summary>
        /// A bearer token supplied out of band. Fastest way to unblock local
        /// development, but the token expires after roughly one hour.
        /// </summary>
        AccessToken
    }

    /// <summary>
    /// Acquires Kusto access tokens according to <see cref="ClusterImportOptions.AuthMode"/>.
    /// <para>
    /// Interactive browser sign-in is deliberately never used: under Service Fabric
    /// this process runs as a machine account with no desktop and no writable user
    /// profile, so a browser prompt fails rather than authenticating. For the same
    /// reason the developer-tool credentials (Azure CLI, Visual Studio) are excluded,
    /// since their token caches live in the interactive user's profile.
    /// </para>
    /// </summary>
    public class AzureIdentityKustoAccessTokenProvider : IKustoAccessTokenProvider
    {
        private readonly ClusterImportOptions _options;
        private readonly SemaphoreSlim _lock = new(1, 1);

        private TokenCredential? _credential;
        private AccessToken _cachedToken;
        private string? _cachedScope;

        public AzureIdentityKustoAccessTokenProvider(IOptions<ClusterImportOptions> options)
        {
            _options = options?.Value ?? new ClusterImportOptions();
        }

        /// <inheritdoc />
        public async Task<string> GetAccessTokenAsync(
            string clusterUri,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(clusterUri))
            {
                throw new InvalidOperationException(
                    "ClusterImport:KustoClusterUri must be set before requesting a token.");
            }

            if (_options.AuthMode == KustoAuthMode.AccessToken)
            {
                return ReadSuppliedToken(clusterUri);
            }

            // Kusto expects a resource-scoped token for the cluster itself.
            var scope = $"{clusterUri.TrimEnd('/')}/.default";

            if (IsCachedTokenUsable(scope))
            {
                return _cachedToken.Token;
            }

            await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (IsCachedTokenUsable(scope))
                {
                    return _cachedToken.Token;
                }

                _credential ??= CreateCredential();

                try
                {
                    _cachedToken = await _credential
                        .GetTokenAsync(new TokenRequestContext(new[] { scope }), cancellationToken)
                        .ConfigureAwait(false);
                    _cachedScope = scope;
                    return _cachedToken.Token;
                }
                catch (Exception ex) when (
                    ex is CredentialUnavailableException or AuthenticationFailedException)
                {
                    throw new InvalidOperationException(BuildGuidance(clusterUri, ex), ex);
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        // Refresh slightly ahead of expiry so a long-running query cannot begin with
        // a token that expires mid-flight.
        private bool IsCachedTokenUsable(string scope) =>
            string.Equals(_cachedScope, scope, StringComparison.OrdinalIgnoreCase) &&
            _cachedToken.ExpiresOn > DateTimeOffset.UtcNow.AddMinutes(5);

        private string ReadSuppliedToken(string clusterUri)
        {
            // Config first, then environment, then the token file. The file is read
            // on every call, so refreshing the token does not require restarting the
            // service - which matters because it expires after about an hour.
            if (!string.IsNullOrWhiteSpace(_options.AccessToken))
            {
                return _options.AccessToken;
            }

            var fromEnvironment = Environment.GetEnvironmentVariable("KUSTO_ACCESS_TOKEN");
            if (!string.IsNullOrWhiteSpace(fromEnvironment))
            {
                return fromEnvironment!;
            }

            var tokenFile = ResolveTokenFilePath();
            if (File.Exists(tokenFile))
            {
                var fromFile = File.ReadAllText(tokenFile).Trim();
                if (!string.IsNullOrWhiteSpace(fromFile))
                {
                    return fromFile;
                }
            }

            throw new InvalidOperationException(
                "ClusterImport:AuthMode is 'AccessToken' but no token was supplied.\r\n" +
                "Run this in PowerShell as your own user (no admin needed), then retry:\r\n" +
                $"  New-Item -ItemType Directory -Force -Path '{Path.GetDirectoryName(tokenFile)}' | Out-Null\r\n" +
                $"  az account get-access-token --resource {clusterUri} --query accessToken -o tsv | " +
                $"Set-Content -NoNewline '{tokenFile}'\r\n" +
                "The file is re-read on every request, so refreshing it needs no restart.");
        }

        /// <summary>
        /// Location of the bearer token file. Chosen under ProgramData so both the
        /// interactive user (writing) and the service account (reading) can reach it.
        /// </summary>
        public string ResolveTokenFilePath()
        {
            if (!string.IsNullOrWhiteSpace(_options.AccessTokenFilePath))
            {
                return _options.AccessTokenFilePath;
            }

            var root = Environment.GetEnvironmentVariable("ProgramData");
            return string.IsNullOrWhiteSpace(root)
                ? Path.Combine(AppContext.BaseDirectory, "kusto-token.txt")
                : Path.Combine(root!, "ResilienceDrillSimulator", "kusto-token.txt");
        }

        private TokenCredential CreateCredential()
        {
            if (_options.AuthMode == KustoAuthMode.DeviceCode)
            {
                // Persist the cache so sign-in is needed once rather than per restart.
                // The path must be writable by the service account, which rules out
                // the default per-user location.
                var cacheDirectory = ResolveTokenCacheDirectory();

                return new DeviceCodeCredential(new DeviceCodeCredentialOptions
                {
                    TenantId = string.IsNullOrWhiteSpace(_options.TenantId) ? null : _options.TenantId,
                    TokenCachePersistenceOptions = new TokenCachePersistenceOptions
                    {
                        Name = "ResilienceDrillSimulator.Kusto",
                        UnsafeAllowUnencryptedStorage = true
                    },
                    DeviceCodeCallback = (code, _) =>
                    {
                        // Surfaced through the service log because there is no console.
                        LastDeviceCodeMessage = code.Message;
                        ServiceEventSource.Current.Message(
                            "Kusto sign-in required ({0}): {1}", cacheDirectory, code.Message);
                        return Task.CompletedTask;
                    }
                });
            }

            // Unattended chain only. Interactive and developer-tool credentials are
            // excluded because they cannot succeed from a machine service account.
            return new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ExcludeInteractiveBrowserCredential = true,
                ExcludeVisualStudioCredential = true,
                ExcludeAzureCliCredential = true,
                ExcludeAzurePowerShellCredential = true,
                ExcludeSharedTokenCacheCredential = true,
                TenantId = string.IsNullOrWhiteSpace(_options.TenantId) ? null : _options.TenantId
            });
        }

        /// <summary>
        /// Most recent device code instruction, surfaced in error responses so the
        /// operator does not have to dig through logs to find it.
        /// </summary>
        public string? LastDeviceCodeMessage { get; private set; }

        private static string ResolveTokenCacheDirectory()
        {
            var root = Environment.GetEnvironmentVariable("ProgramData");
            var directory = string.IsNullOrWhiteSpace(root)
                ? Path.Combine(AppContext.BaseDirectory, "tokencache")
                : Path.Combine(root!, "ResilienceDrillSimulator", "tokencache");

            Directory.CreateDirectory(directory);
            return directory;
        }

        private string BuildGuidance(string clusterUri, Exception ex)
        {
            var howTo = _options.AuthMode switch
            {
                KustoAuthMode.DeviceCode =>
                    "Device code sign-in did not complete. " +
                    (string.IsNullOrEmpty(LastDeviceCodeMessage)
                        ? "Check the service log for the sign-in code."
                        : LastDeviceCodeMessage!),

                _ =>
                    "This process runs as a machine account under Service Fabric, so it " +
                    "cannot reuse your 'az login' session or open a browser. Choose one:\r\n" +
                    "  (a) Fastest: set ClusterImport:AuthMode to 'AccessToken' and set a " +
                    "machine-wide KUSTO_ACCESS_TOKEN variable from\r\n" +
                    $"      az account get-access-token --resource {clusterUri} --query accessToken -o tsv\r\n" +
                    "  (b) Set ClusterImport:AuthMode to 'DeviceCode' and complete sign-in once.\r\n" +
                    "  (c) Supply a service principal via AZURE_CLIENT_ID / AZURE_TENANT_ID / " +
                    "AZURE_CLIENT_SECRET, granted read access to the database."
            };

            return $"Azure authentication failed for {clusterUri} using " +
                   $"AuthMode '{_options.AuthMode}'. {howTo}\r\nUnderlying error: {ex.Message}";
        }
    }
}
