namespace CRM.Domain.Enums;

/// <summary>
/// Canonical active pipeline stages for SCRIPE CRM opportunities.
/// Terminal outcomes (Won, Lost) are represented as opportunity status/closure outcomes, not configurable stages.
/// </summary>
public enum CanonicalActiveStageKey
{
    /// <summary>
    /// Initial discovery and prospect engagement stage.
    /// </summary>
    Discovery = 10,

    /// <summary>
    /// Commercial and budgetary qualification stage.
    /// </summary>
    Qualification = 20,

    /// <summary>
    /// Technical demonstration and solution alignment stage.
    /// </summary>
    SolutionFit = 30,

    /// <summary>
    /// Formal commercial proposal presented to prospective client.
    /// </summary>
    Proposal = 40,

    /// <summary>
    /// Final terms and commercial contract negotiation stage.
    /// </summary>
    Negotiation = 50
}

/// <summary>
/// Well-known stage key string constants for the default commercial pipeline.
/// </summary>
public static class DefaultStageKeys
{
    /// <summary>Discovery stage key identifier.</summary>
    public const string Discovery = "default.discovery";

    /// <summary>Qualification stage key identifier.</summary>
    public const string Qualification = "default.qualification";

    /// <summary>Solution Fit stage key identifier.</summary>
    public const string SolutionFit = "default.solution_fit";

    /// <summary>Proposal stage key identifier.</summary>
    public const string Proposal = "default.proposal";

    /// <summary>Negotiation stage key identifier.</summary>
    public const string Negotiation = "default.negotiation";

    /// <summary>
    /// Complete ordered collection of all 5 default stage keys.
    /// </summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Discovery,
        Qualification,
        SolutionFit,
        Proposal,
        Negotiation
    };
}
