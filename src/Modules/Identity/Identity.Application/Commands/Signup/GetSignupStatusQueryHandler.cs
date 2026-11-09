using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles GetSignupStatusQuery — returns the current status of a SignupSession by Ref.
/// Safe for public polling (no PII leaked — status only).
/// </summary>
public sealed class GetSignupStatusQueryHandler
    : IRequestHandler<GetSignupStatusQuery, SignupStatusResult>
{
    private readonly ISignupSessionRepository _sessions;

    public GetSignupStatusQueryHandler(ISignupSessionRepository sessions)
    {
        _sessions = sessions;
    }

    public async Task<SignupStatusResult> Handle(GetSignupStatusQuery request, CancellationToken ct)
    {
        var session = await _sessions.GetByRefAsync(request.Ref, ct);

        if (session == null)
        {
            return new SignupStatusResult(
                Status: "unknown",
                StatusMessage: "This link has expired or was never valid.",
                ExpiresAt: null
            );
        }

        var (statusKey, message) = session.Status switch
        {
            SignupSessionStatus.Pending => ("pending", "Your workspace is being prepared."),
            SignupSessionStatus.AwaitingPayment => (
                "awaiting_payment",
                "Waiting for payment confirmation."
            ),
            SignupSessionStatus.Active => (
                "active",
                "Payment confirmed! Completing your workspace setup."
            ),
            SignupSessionStatus.Consumed => ("consumed", "Signup complete. Please log in."),
            SignupSessionStatus.Failed => (
                "failed",
                "Signup did not complete. Your card was not charged."
            ),
            SignupSessionStatus.Abandoned => ("abandoned", "Signup was abandoned."),
            _ => ("unknown", null),
        };

        return new SignupStatusResult(
            Status: statusKey,
            StatusMessage: message,
            ExpiresAt: session.ExpiresAt
        );
    }
}
