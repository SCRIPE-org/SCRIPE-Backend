using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Handles GetSignupStatusQuery — returns the current status of a SignupSession by Ref.
/// Safe for public polling (no PII leaked — status only).
/// </summary>
public sealed class GetSignupStatusQueryHandler
    : IRequestHandler<GetSignupStatusQuery, SignupStatusResult>
{
    private readonly ISignupSessionRepository _sessions;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSignupStatusQueryHandler"/>.
    /// </summary>
    /// <param name="sessions">Repository for querying pending self-service signup sessions.</param>
    public GetSignupStatusQueryHandler(ISignupSessionRepository sessions)
    {
        _sessions = sessions;
    }

    /// <summary>
    /// Handles <see cref="GetSignupStatusQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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

