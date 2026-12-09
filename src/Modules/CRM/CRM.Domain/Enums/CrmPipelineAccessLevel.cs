namespace CRM.Domain.Enums;

/// <summary>
/// Access level granted to a user or team principal on a specific CRM pipeline.
/// </summary>
public enum CrmPipelineAccessLevel
{
    /// <summary>
    /// No access on this pipeline.
    /// </summary>
    None = 0,

    /// <summary>
    /// Read-only visibility into records inside this pipeline.
    /// </summary>
    Viewer = 1,

    /// <summary>
    /// Active deal/lead participant (can work assigned records and participate in pipeline workflows).
    /// </summary>
    Participant = 2,

    /// <summary>
    /// Pipeline manager (can view all records inside this pipeline and manage local pipeline ACLs).
    /// </summary>
    Manager = 3,
}
