using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.EventHandlers;

/// <summary>
/// Handles SignupCheckoutCompletedEvent raised by Entitlements when a self-service
/// checkout.session.completed webhook activates the subscription.
///
/// Correlation is the Stripe checkout session ID matched against
/// SignupSession.ActiveCheckoutSessionId — the signupRef never goes to Stripe (R9).
///
/// Transition here is AwaitingPayment → Active ONLY. Consumption (Active → Consumed,
/// single-use, G16) happens later when the finalize page calls POST /signup/complete-session.
/// The handler is idempotent: a session already Active/Consumed is skipped.
///
/// 3.11: queues the "payment confirmed — finish setting up" email containing the finalize
/// link (with the existing ref) and, for trials, the "free until {date}" line.
/// Email is fire-and-forget so it never blocks the webhook acknowledgement.
/// </summary>
public sealed class SignupCheckoutCompletedEventHandler
    : INotificationHandler<SignupCheckoutCompletedEvent>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IEmailSender _emailSender;
    private readonly TenancySettings _tenancySettings;
    private readonly SignupSettings _signupSettings;
    private readonly ILogger<SignupCheckoutCompletedEventHandler> _logger;

    public SignupCheckoutCompletedEventHandler(
        ISignupSessionRepository sessions,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        IEmailSender emailSender,
        IOptions<TenancySettings> tenancySettings,
        IOptions<SignupSettings> signupSettings,
        ILogger<SignupCheckoutCompletedEventHandler> logger
    )
    {
        _sessions = sessions;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _emailSender = emailSender;
        _tenancySettings = tenancySettings.Value;
        _signupSettings = signupSettings.Value;
        _logger = logger;
    }

    public async Task Handle(SignupCheckoutCompletedEvent notification, CancellationToken ct)
    {
        var session = await _sessions.GetByCheckoutSessionIdAsync(
            notification.CheckoutSessionId,
            ct
        );
        if (session is null)
        {
            // Not a self-service signup checkout (e.g., an admin payment link) — nothing to do.
            _logger.LogDebug(
                "SignupCheckoutCompletedEvent: no SignupSession for checkout {CheckoutSessionId} — skipping.",
                notification.CheckoutSessionId
            );
            return;
        }

        if (session.Status is SignupSessionStatus.Active or SignupSessionStatus.Consumed)
        {
            // Duplicate webhook delivery / sweep overlap — idempotent skip.
            _logger.LogInformation(
                "SignupCheckoutCompletedEvent: session {SessionId} already {Status} — idempotent skip.",
                session.Id,
                session.Status
            );
            return;
        }

        if (
            session.Status
            is not (SignupSessionStatus.AwaitingPayment or SignupSessionStatus.Pending)
        )
        {
            _logger.LogWarning(
                "SignupCheckoutCompletedEvent: session {SessionId} is {Status} — cannot activate. "
                    + "OPS: tenant {TenantId} paid but the session is terminal; investigate.",
                session.Id,
                session.Status,
                notification.TenantId
            );
            return;
        }

        session.Status = SignupSessionStatus.Active;

        await _sessions.UpdateAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "SignupSession {SessionId} → Active for Tenant {TenantId} via checkout {CheckoutSessionId} "
                + "(trial: {IsTrialing}).",
            session.Id,
            notification.TenantId,
            notification.CheckoutSessionId,
            notification.IsTrialing
        );

        // ── 3.11: "payment confirmed — workspace is live" email with the finalize link ──
        var sessionRef = session.Ref;
        var sessionEmail = session.Email;
        var sessionTenantId = session.TenantId;
        _ = Task.Run(
            async () =>
            {
                try
                {
                    Tenant? tenant = null;
                    if (sessionTenantId.HasValue)
                        tenant = await _tenantRepository.GetByIdAsync(
                            sessionTenantId.Value,
                            CancellationToken.None
                        );

                    var tenantName = tenant?.Name ?? sessionEmail;
                    var subdomain = tenant?.Code?.ToLowerInvariant() ?? string.Empty;
                    var loginUrl =
                        string.IsNullOrWhiteSpace(subdomain)
                        || string.IsNullOrWhiteSpace(_tenancySettings.PlatformDomain)
                            ? $"https://app.{_tenancySettings.PlatformDomain ?? "scripe.org"}"
                            : $"https://{subdomain}.{_tenancySettings.PlatformDomain}";

                    var finalizeUrl =
                        $"{_signupSettings.FrontendBaseUrl.TrimEnd('/')}/signup/finalize?ref={Uri.EscapeDataString(sessionRef)}";

                    var data = new Dictionary<string, string>
                    {
                        { "AdminName", sessionEmail.Split('@')[0] },
                        { "TenantName", tenantName },
                        { "EditionName", string.Empty }, // Entitlements owns edition naming; generic label
                        { "Subdomain", subdomain },
                        { "LoginUrl", loginUrl },
                        { "FinalizeUrl", finalizeUrl },
                    };

                    if (notification.IsTrialing && notification.TrialEndsAt.HasValue)
                        data["TrialEndsOn"] = notification.TrialEndsAt.Value.ToString(
                            "MMMM d, yyyy"
                        );

                    await _emailSender
                        .ForRole(EmailSenderRole.Billing)
                        .SendTemplatedEmailAsync(
                            sessionEmail,
                            "SignupCheckoutCompleted",
                            data,
                            CancellationToken.None
                        );

                    _logger.LogInformation(
                        "SignupCheckoutCompleted email sent to {EmailHash} for Tenant {TenantId}.",
                        sessionEmail.GetHashCode(),
                        sessionTenantId
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "SignupCheckoutCompletedEventHandler: failed to send welcome email for session {SessionId}.",
                        session.Id
                    );
                }
            },
            CancellationToken.None
        );
    }
}
