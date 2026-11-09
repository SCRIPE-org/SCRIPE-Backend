using CRM.Domain.Constants;

namespace CRM.Domain.Constants;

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
        Negotiation,
    };
}
