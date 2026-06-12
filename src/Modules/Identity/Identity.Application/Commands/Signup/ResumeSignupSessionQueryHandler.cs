using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Returns the plan snapshot for a still-active signup session so the
/// frontend can restore the plan-picker UI without re-registering.
/// Returns null when the ref is unknown, consumed, failed, or abandoned
/// (hard-deleted rows also return null — the repository returns null for missing rows).
/// </summary>
public sealed class ResumeSignupSessionQueryHandler
    : IRequestHandler<ResumeSignupSessionQuery, ResumeSessionResult?>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly IIdEncryptionService _idEncryption;

    public ResumeSignupSessionQueryHandler(
        ISignupSessionRepository sessions,
        IIdEncryptionService idEncryption)
    {
        _sessions = sessions;
        _idEncryption = idEncryption;
    }

    public async Task<ResumeSessionResult?> Handle(
        ResumeSignupSessionQuery request, CancellationToken ct)
    {
        var session = await _sessions.GetByRefAsync(request.SignupRef, ct);
        if (session == null)
            return null;

        // Map status enum to the canonical lowercase strings the frontend expects
        var statusStr = session.Status switch
        {
            SignupSessionStatus.Pending         => "pending",
            SignupSessionStatus.AwaitingPayment => "awaiting_payment",
            SignupSessionStatus.Active          => "active",
            SignupSessionStatus.Consumed        => "consumed",
            SignupSessionStatus.Failed          => "failed",
            SignupSessionStatus.Abandoned       => "abandoned",
            _                                  => "unknown",
        };

        // BillingCycle stored as opaque int: 2 = Yearly, anything else = Monthly
        var billingCycle = session.BillingCycle == 2 ? "yearly" : "monthly";

        // Currency stored as the int value of Core.Domain.Enums.Currency
        string? currencyStr = null;
        if (Enum.IsDefined(typeof(Currency), session.Currency))
            currencyStr = ((Currency)session.Currency).ToString();

        return new ResumeSessionResult(
            Status: statusStr,
            EditionId: session.EditionId != Guid.Empty
                ? _idEncryption.Encrypt(session.EditionId)
                : null,
            BillingCycle: billingCycle,
            Currency: currencyStr,
            ExpiresAt: session.ExpiresAt
        );
    }
}
