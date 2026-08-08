using System;

namespace FrontendService.Services
{
    /// <summary>
    /// Provides the service start time and elapsed uptime.
    /// </summary>
    public interface IAppUptime
    {
        /// <summary>
        /// UTC time the service was started.
        /// </summary>
        DateTime StartedAtUtc { get; }

        /// <summary>
        /// Elapsed time since the service started.
        /// </summary>
        TimeSpan Uptime { get; }
    }

    /// <summary>
    /// Default uptime source. Captures the start time when constructed
    /// (registered as a singleton so the value is stable for the process lifetime).
    /// </summary>
    public class AppUptime : IAppUptime
    {
        public DateTime StartedAtUtc { get; } = DateTime.UtcNow;

        public TimeSpan Uptime => DateTime.UtcNow - StartedAtUtc;
    }
}
