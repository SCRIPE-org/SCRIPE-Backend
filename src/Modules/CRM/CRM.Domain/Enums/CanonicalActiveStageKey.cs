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

