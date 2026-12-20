using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetSignupCheckoutStatus;

/// <summary>
/// Executes read operations to resolve the <see cref="GetSignupCheckoutStatus"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSignupCheckoutStatusQueryHandler
    : IRequestHandler<GetSignupCheckoutStatusQuery, Result<SignupCheckoutStatusResponse>>
{
    private readonly IPendingSignupSessionRepository _pendingSessions;
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _rlsElevation;

    public GetSignupCheckoutStatusQueryHandler(
        IPendingSignupSessionRepository pendingSessions,
        ICurrentUser? currentUser = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _pendingSessions = pendingSessions;
        _currentUser = currentUser;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<SignupCheckoutStatusResponse>> Handle(
        GetSignupCheckoutStatusQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.SessionId) || request.SessionId.Length > 200)
            return Error.Validation(
                "checkout.invalidSession",
                "Invalid checkout session reference."
            );

        // PendingSignupSession is PlatformOnly under DB-RLS; elevate strictly for anonymous
        // checkout status polling keyed by opaque gateway SessionId.
        using var rlsScope =
            _currentUser?.IsAuthenticated == true
                ? null
                : _rlsElevation?.Begin(
                    RlsElevationReason.PreAuthLookup,
                    "GetSignupCheckoutStatusQueryHandler.Handle"
                );

        var session = await _pendingSessions.GetBySessionIdAsync(request.SessionId.Trim(), ct);
        if (session is null)
            return Error.NotFound("checkout.notFound", "Checkout session was not found.");

        var status = NormalizeStatus(session.Status);
        return new SignupCheckoutStatusResponse(
            status,
            BuildSupportReference(session.SessionId),
            BuildMessage(status)
        );
    }

    private static string NormalizeStatus(string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            "pending" or "checkoutcreated" or "checkout_created" => "pending",
            "processing" => "processing",
            "recoverypending" or "recovery_pending" => "failed",
            "completed" => "completed",
            "failed" => "failed",
            "expired" => "expired",
            _ => "unknown",
        };

    private static string BuildSupportReference(string sessionId)
    {
        var normalized = sessionId.Trim();
        if (normalized.Length <= 12)
            return normalized;

        return $"checkout-{normalized[^12..]}";
    }

    private static string BuildMessage(string status) =>
        status switch
        {
            "pending" => "Payment confirmation is pending.",
            "processing" => "Payment received. Provisioning is in progress.",
            "completed" => "Payment confirmed and workspace provisioning completed.",
            "failed" => "Payment needs support review before activation can continue.",
            "expired" => "Checkout session expired before payment completion.",
            _ => "Checkout status is unavailable.",
        };
}
