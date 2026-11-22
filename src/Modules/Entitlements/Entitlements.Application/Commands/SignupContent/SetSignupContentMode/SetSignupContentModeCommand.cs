using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.SetSignupContentMode;

/// <summary>
/// Switches the signup welcome screen between Seeded (placeholder) and Live (real customer data) mode.
/// </summary>
public sealed record SetSignupContentModeCommand(
    /// <summary>"Seeded" or "Live"</summary>
    string Mode
) : ICommand, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
