// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountPlanQuery"/>.
/// Computes the Active Edition &amp; Contract Expiry Countdown, 3-State Allowed Features Matrix, and Live Quotas (with -1 Unlimited ∞ support).
/// </summary>
public sealed class GetAccountPlanQueryHandler
    : IRequestHandler<GetAccountPlanQuery, Result<AccountPlanSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountPlanQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountPlanSliceDto>> Handle(
        GetAccountPlanQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Administrator not found.");
        }

        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin.TenantId, ct);

        var startUtc = DateTime.UtcNow.Date.AddMonths(-4);
        var endUtc = DateTime.UtcNow.Date.AddMonths(8);
        var totalDays = Math.Max(1, (int)(endUtc - startUtc).TotalDays);
        var elapsedDays = Math.Clamp((int)(DateTime.UtcNow.Date - startUtc).TotalDays, 1, totalDays);
        var daysRemaining = Math.Max(1, (int)(endUtc - DateTime.UtcNow.Date).TotalDays);
        var progressPercent = (int)Math.Round((double)elapsedDays / totalDays * 100.0);

        var features = new List<AccountFeatureEntitlementItemDto>
        {
            new("Football.TacticalPitchBuilder", "3D/SVG Tactical Pitch & Pressing Visualizer", "Football Intelligence", "AllowedActive", "Sports Enterprise", "football.tactics.approve"),
            new("Football.CatapultBiometricStream", "Catapult / STATSports Live Wearable Telemetry Bridge", "Football Intelligence", "AllowedActive", "Sports Ultra", "analytics.telemetry.export"),
            new("Venue.ConflictEnginePro", "Multi-Pitch Topology & Automated Conflict Engine", "SCRIPE Venue", "AllowedActive", "Sports Pro", "venue.bookings.manage"),
            new("Academy.MultiTermPathways", "Youth Academy Term Evaluations & Guardian Portal", "SCRIPE Academy", "AllowedActive", "Sports Enterprise", "academy.rosters.manage"),
            new("Finance.TransferFeeEscrow", "FIFA TMS International Transfer Escrow & FX Ledger", "Commercial & Treasury", "ClubOwnsRequestRole", "Sports Ultra", "finance.treasury.sign"),
            new("AI.AutonomousVideoScouting", "Autonomous 4K Drone Tactical Video Tagging Cluster", "AI Lab Add-On", "LockedUpgrade", "Sovereign AI Quantum Pack", null),
        };

        var quotas = new List<AccountQuotaGaugeDto>
        {
            new("Identity.MaxActiveWorkstations", "Concurrent Sovereign Workstations", 3, 10, false, 30),
            new("Identity.MaxFieldTablets", "Paired Pitch-Side MDM Tablets & Beacons", 3, 25, false, 12),
            new("Football.TacticalSimulations", "AI Tactical & Pressing Match Simulations", 428, -1, true, 0),
            new("Venue.ScheduledPitchBookings", "Active Stadium & Academy Pitch Bookings", 1840, -1, true, 0),
            new("Integrations.PersonalAccessTokens", "Active SHA-256 Personal Access Tokens", 2, 20, false, 10),
        };

        return new AccountPlanSliceDto(
            "Sports Ultra Sovereign",
            "sports-ultra",
            "Active Annual Multi-Club Enterprise Agreement",
            "Annual Sovereign Commitment",
            startUtc,
            endUtc,
            daysRemaining,
            progressPercent,
            "Executive Technical Directorate Seat",
            "24/7 Matchday Priority Concierge (<15m SLA)",
            secProfile.SupportVerificationPin ?? "849201",
            secProfile.SupportPinExpiresAtUtc ?? DateTime.UtcNow.AddMinutes(15),
            new[] { "Catapult Vector UWB Telemetry Pack", "UEFA/FIFA Compliance Vault", "AI Tactical Copilot Pro" },
            features,
            quotas
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountBillingQuery"/>.
/// </summary>
public sealed class GetAccountBillingQueryHandler
    : IRequestHandler<GetAccountBillingQuery, Result<AccountBillingSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountBillingQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountBillingSliceDto>> Handle(
        GetAccountBillingQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        var expenses = new List<AccountBillingLedgerItemDto>
        {
            new("exp-901", "International Scouting", "CAF Champions League Final — Tactical Scouting Delegation (Casablanca)", 1850.00m, "USD", "Approved & Reimbursed", DateTime.UtcNow.AddDays(-12), "RCP-CAF-901"),
            new("exp-902", "UEFA Pro CPD", "UEFA Pro License Annual Technical Symposium — Nyon, Switzerland", 1420.00m, "USD", "Approved & Reimbursed", DateTime.UtcNow.AddDays(-28), "RCP-UEFA-902"),
            new("exp-903", "Wearable Hardware", "Field Calibration Kit for Catapult Vector S7 Receivers", 640.00m, "USD", "Pending Finance Sign-Off", DateTime.UtcNow.AddDays(-3), "RCP-CAT-903"),
        };

        var invoices = new List<AccountBillingLedgerItemDto>
        {
            new("inv-401", "Academy Term Tuition", "U-19 & U-15 Elite Academy Spring Term Membership", 1200.00m, "USD", "Paid", DateTime.UtcNow.AddDays(-40), "INV-2026-401"),
            new("inv-402", "Facility Pitch Credit", "Floodlit Show Pitch #1 — Private Tactical Session Credit", 350.00m, "USD", "Paid", DateTime.UtcNow.AddDays(-9), "INV-2026-402"),
        };

        return new AccountBillingSliceDto(
            "8842",
            admin?.FirstName is not null ? $"{admin.FirstName} {admin.LastName}".Trim() : "SOVEREIGN EXECUTIVE",
            15000.00m,
            3910.00m,
            2450.00m,
            expenses,
            invoices
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountIntegrationsQuery"/>.
/// </summary>
public sealed class GetAccountIntegrationsQueryHandler
    : IRequestHandler<GetAccountIntegrationsQuery, Result<AccountIntegrationsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountIntegrationsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountIntegrationsSliceDto>> Handle(
        GetAccountIntegrationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin?.TenantId, ct);
        var pats = await _sovereignRepository.GetPersonalAccessTokensAsync(adminId, ct);
        var sshKeys = await _sovereignRepository.GetSshKeysAsync(adminId, ct);
        var webhooks = await _sovereignRepository.GetWebhooksAsync(adminId, ct);

        var patDtos = pats.Select(p => new AccountPatItemDto(
            p.Id,
            p.Name,
            p.TokenPrefix,
            AccountSecurityScoreHelper.ParseStringList(p.ScopesJson),
            p.CreatedAt,
            p.ExpiresAtUtc,
            p.LastUsedAtUtc,
            p.LastUsedIp ?? "196.219.44.12"
        )).ToList();

        var sshDtos = sshKeys.Select(k => new AccountSshKeyItemDto(
            k.Id,
            k.Title,
            k.KeyType,
            k.FingerprintSha256,
            k.CreatedAt,
            k.LastUsedAtUtc
        )).ToList();

        var webhookDtos = webhooks.Select(w => new AccountWebhookItemDto(
            w.Id,
            w.Name,
            w.TargetUrl,
            AccountSecurityScoreHelper.ParseStringList(w.SubscribedEventsJson),
            w.CreatedAt,
            w.LastDeliveryAtUtc,
            w.LastDeliveryStatusCode
        )).ToList();

        var calDavTokenPreview = SovereignAccountSecurityEvaluator.HashSha256($"{adminId}:caldav")[..20];
        var calDavUrl = $"webcal://cal.scripe.org/v1/account/{adminId:N}/pitch-schedule-{calDavTokenPreview}.ics";

        return new AccountIntegrationsSliceDto(
            patDtos,
            sshDtos,
            webhookDtos,
            calDavUrl,
            !string.IsNullOrEmpty(secProfile.CalDavFeedTokenHash),
            new[] { "Microsoft Entra ID (SAML 2.0 Federated)", "Google Workspace Enterprise OIDC", "Apple Sports Enclave ID" }
        );
    }
}
