using System;
using System.IO;
using Microsoft.Extensions.Options;

namespace FrontendService.Services.Kusto
{
    /// <summary>
    /// Resolves the on-disk location of the offline Kusto JSON fixtures. The
    /// configured path may be absolute, relative to the content root, or relative to
    /// the repository root when running from a build output directory.
    /// </summary>
    public class OfflineKustoDataLocator
    {
        private readonly ClusterImportOptions _options;
        private readonly string _contentRoot;

        public OfflineKustoDataLocator(IOptions<ClusterImportOptions> options)
            : this(options?.Value ?? new ClusterImportOptions(), AppContext.BaseDirectory)
        {
        }

        public OfflineKustoDataLocator(ClusterImportOptions options, string contentRoot)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _contentRoot = contentRoot ?? AppContext.BaseDirectory;
        }

        /// <summary>
        /// Returns the full path to a fixture file, or <c>null</c> when it cannot be
        /// found in any candidate location.
        /// </summary>
        public string? ResolveFile(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            foreach (var directory in CandidateDirectories())
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// Returns the first existing fixture directory, or <c>null</c> when none of
        /// the candidates exist.
        /// </summary>
        public string? ResolveDirectory()
        {
            foreach (var directory in CandidateDirectories())
            {
                if (Directory.Exists(directory))
                {
                    return directory;
                }
            }

            return null;
        }

        private System.Collections.Generic.IEnumerable<string> CandidateDirectories()
        {
            var configured = _options.OfflineDataPath;
            if (string.IsNullOrWhiteSpace(configured))
            {
                yield break;
            }

            if (Path.IsPathRooted(configured))
            {
                yield return configured;
                yield break;
            }

            // Walk up from the content root so the fixtures are found both when
            // running from the project directory and from bin/<config>/<tfm>.
            var current = new DirectoryInfo(_contentRoot);
            for (var depth = 0; current is not null && depth < 8; depth++)
            {
                yield return Path.Combine(current.FullName, configured);
                current = current.Parent;
            }
        }
    }
}
