namespace Identity.Application.Behaviors;

/// <summary>
/// Marker interface for B2B account commands that require an active 15-minute Sudo elevation
/// or an inline step-up verification token when EnforceStrictStepUp is enabled.
/// </summary>
public interface ISovereignSudoProtectedCommand
{
    /// <summary>Optional inline step-up verification token supplied with the request.</summary>
    string? StepUpToken { get; }

    /// <summary>Indicates whether strict Sudo elevation enforcement is enabled for the command.</summary>
    bool EnforceStrictStepUp => false;
}
