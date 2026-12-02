using Core.Application.Abstractions;
using Identity.Application.Behaviors;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Test command protected by strict step-up Sudo verification.
/// </summary>
/// <param name="StepUpToken">Optional step-up verification token.</param>
public sealed record StrictSudoTestCommand(string? StepUpToken)
    : ICommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets a value indicating whether strict step-up verification is enforced.</summary>
    public bool EnforceStrictStepUp => true;
}
