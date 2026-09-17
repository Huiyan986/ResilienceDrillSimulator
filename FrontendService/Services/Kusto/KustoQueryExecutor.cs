using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Supplies a bearer token for Kusto queries. Implemented by
    /// <see cref="AzureIdentityKustoAccessTokenProvider"/>, which selects a strategy
    /// based on <see cref="ClusterImportOptions.AuthMode"/>.
    /// </summary>
    public interface IKustoAccessTokenProvider
    {
        /// <summary>Returns a bearer token for the given Kusto cluster URI.</summary>
        Task<string> GetAccessTokenAsync(string clusterUri, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Executes Kusto queries against the REST v1 query endpoint.
    /// <para>
    /// The v1 response body is the same column/row envelope consumed by
    /// <see cref="KustoResultSet"/>, so the offline fixtures and live results flow
    /// through identical parsing and mapping code.
    /// </para>
    /// </summary>
    public class KustoQueryExecutor : IDisposable
    {
        private readonly ClusterImportOptions _options;
        private readonly IKustoAccessTokenProvider _tokenProvider;
        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;

        public KustoQueryExecutor(
            IOptions<ClusterImportOptions> options,
            IKustoAccessTokenProvider tokenProvider)
            : this(options?.Value ?? new ClusterImportOptions(), tokenProvider, httpClient: null)
        {
        }

        public KustoQueryExecutor(
            ClusterImportOptions options,
            IKustoAccessTokenProvider tokenProvider,
            HttpClient? httpClient)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
            _ownsHttpClient = httpClient is null;
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromMinutes(4) };
        }

        /// <summary>
        /// Runs a query and returns the first table of the response.
        /// </summary>
        /// <param name="query">The KQL query text.</param>
        /// <param name="parameters">
        /// Values bound as query parameters. The query must declare them with a
        /// <c>declare query_parameters(...)</c> prologue so values are never
        /// concatenated into the query text.
        /// </param>
        public async Task<KustoResultSet> ExecuteAsync(
            string query,
            IReadOnlyDictionary<string, string>? parameters = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options.KustoClusterUri))
            {
                throw new InvalidOperationException(
                    "ClusterImport:KustoClusterUri is not configured.");
            }
            if (string.IsNullOrWhiteSpace(_options.KustoDatabase))
            {
                throw new InvalidOperationException(
                    "ClusterImport:KustoDatabase is not configured.");
            }

            var endpoint = new Uri(
                new Uri(_options.KustoClusterUri.TrimEnd('/') + "/"), "v1/rest/query");

            var payload = new Dictionary<string, object>
            {
                ["db"] = _options.KustoDatabase,
                ["csl"] = query
            };

            if (parameters is { Count: > 0 })
            {
                // Parameters travel in the request properties so values are bound by
                // the service rather than interpolated into the query text.
                payload["properties"] = new Dictionary<string, object>
                {
                    ["Parameters"] = parameters
                };
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };

            var token = await _tokenProvider
                .GetAccessTokenAsync(_options.KustoClusterUri, cancellationToken)
                .ConfigureAwait(false);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            var body = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Kusto query failed with {(int)response.StatusCode} {response.ReasonPhrase}: {Truncate(body)}");
            }

            return ParsePrimaryTable(body);
        }

        /// <summary>
        /// Extracts the primary result table from a v1 response. The v1 envelope
        /// returns several tables (results plus diagnostics); the first one holding
        /// the query results is the one we want.
        /// </summary>
        private static KustoResultSet ParsePrimaryTable(string body)
        {
            using (var document = JsonDocument.Parse(body))
            {
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    document.RootElement.TryGetProperty("Tables", out var tables) &&
                    tables.ValueKind == JsonValueKind.Array &&
                    tables.GetArrayLength() > 0)
                {
                    // Tables[0] is the query result; later tables carry query metadata.
                    return KustoResultSet.Parse(tables[0].GetRawText());
                }
            }

            return KustoResultSet.Parse(body);
        }

        private static string Truncate(string value) =>
            value.Length <= 2000 ? value : value.Substring(0, 2000) + "...";

        /// <inheritdoc />
        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }

            GC.SuppressFinalize(this);
        }
    }
}
