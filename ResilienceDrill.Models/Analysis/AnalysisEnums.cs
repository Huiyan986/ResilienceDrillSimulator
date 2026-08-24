namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// The physical placement dimension a finding or impact relates to.
    /// </summary>
    public enum FaultDimension
    {
        AZ = 0,
        Colo = 1,
        Row = 2
    }

    /// <summary>
    /// Risk classification for a single partition.
    /// </summary>
    public enum RiskLevel
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Critical = 3
    }

    /// <summary>
    /// Severity of a cluster layout finding.
    /// </summary>
    public enum FindingSeverity
    {
        Info = 0,
        Warning = 1,
        Critical = 2
    }
}
