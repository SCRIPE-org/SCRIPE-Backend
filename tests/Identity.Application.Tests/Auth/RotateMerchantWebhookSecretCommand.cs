using Core.Application.Abstractions;
using Identity.Application.Behaviors;

namespace ExternalModule.Billing.Commands;

/// <summary>
/// Representative non-Identity command implementing <see cref="ISovereignSudoProtectedCommand"/>
/// used to verify <see cref="SovereignAccountSecurityBehavior{TRequest, TResponse}"/> never
/// bypasses step-up enforcement outside the Identity.Application namespace.
/// </summary>
public sealed record RotateMerchantWebhookSecretCommand(string? StepUpToken = null)
    : ICommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;
}
