namespace Core.Application.Documents;

/// <summary>
/// Artifact storage categories mapped to distinct retention windows.
/// </summary>
public enum ArtifactStorageCategory
{
    Staging = 1,
    Export = 2,
    Report = 3,
    Dsr = 4,
    RejectedWorkbook = 5,
}
