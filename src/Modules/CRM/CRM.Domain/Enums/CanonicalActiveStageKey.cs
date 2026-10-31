namespace CRM.Domain.Enums;

/// <summary>
/// Canonical active pipeline stages for SCRIPE CRM opportunities.
/// Terminal outcomes (Won, Lost) are represented as opportunity status/closure outcomes, not configurable stages.
/// </summary>
public enum CanonicalActiveStageKey
{
    Discovery = 10,
    Qualification = 20,
    SolutionFit = 30,
    Proposal = 40,
    Negotiation = 50
}

/// <summary>
/// Well-known stage key string constants for the default commercial pipeline.
/// </summary>
public static class DefaultStageKeys
{
    public const string Discovery = "default.discovery";
    public const string Qualification = "default.qualification";
    public const string SolutionFit = "default.solution_fit";
    public const string Proposal = "default.proposal";
    public const string Negotiation = "default.negotiation";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Discovery,
        Qualification,
        SolutionFit,
        Proposal,
        Negotiation
    };
}
