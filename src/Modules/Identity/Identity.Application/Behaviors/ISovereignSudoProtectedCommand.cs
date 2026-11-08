namespace Identity.Application.Behaviors;

/// <summary>
/// Marker interface for B2B account commands that require an active 15-minute Sudo elevation
/// or an inline step-up verification token when EnforceStrictStepUp is enabled.
/// </summary>
public interface ISovereignSudoProtectedCommand
{
    string? StepUpToken { get; }
    bool EnforceStrictStepUp => false;
}
