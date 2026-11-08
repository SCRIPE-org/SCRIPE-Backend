using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountBillingQuery"/>.
/// Reads the administrator's persisted <c>ExpenseLedgerJson</c> from <c>identity.admin_preferences</c>.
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
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        var cardLast4 = "8842";
        var cardHolder = admin is not null ? $"{admin.FirstName} {admin.LastName}".Trim() : string.Empty;
        decimal monthlyLimit = 15000.00m;
        decimal creditBalance = 2450.00m;
        var expenses = new List<AccountBillingLedgerItemDto>();
        var invoices = new List<AccountBillingLedgerItemDto>();

        try
        {
            using var doc = JsonDocument.Parse(pref.ExpenseLedgerJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("corporateCardLast4", out var c4) && c4.GetString() is { Length: > 0 } s4)
                cardLast4 = s4;
            if (root.TryGetProperty("monthlyLimitUsd", out var ml) && ml.TryGetDecimal(out var dLimit))
                monthlyLimit = dLimit;
            if (root.TryGetProperty("facilityCreditBalanceUsd", out var cb) && cb.TryGetDecimal(out var dCredit))
                creditBalance = dCredit;

            if (root.TryGetProperty("expenses", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in expArr.EnumerateArray())
                {
                    expenses.Add(ParseLedgerItem(item));
                }
            }

            if (root.TryGetProperty("invoices", out var invArr) && invArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in invArr.EnumerateArray())
                {
                    invoices.Add(ParseLedgerItem(item));
                }
            }
        }
        catch
        {
            // Ignore malformed JSON
        }

        var monthlyUsed = expenses.Sum(e => e.AmountUsd);

        return new AccountBillingSliceDto(
            cardLast4,
            cardHolder,
            monthlyLimit,
            monthlyUsed,
            creditBalance,
            expenses,
            invoices
        );
    }

    private static AccountBillingLedgerItemDto ParseLedgerItem(JsonElement item)
    {
        var id = item.TryGetProperty("id", out var pId) ? pId.GetString() ?? Guid.NewGuid().ToString("N") : Guid.NewGuid().ToString("N");
        var cat = item.TryGetProperty("category", out var pCat) ? pCat.GetString() ?? "General" : "General";
        var desc = item.TryGetProperty("description", out var pDesc) ? pDesc.GetString() ?? string.Empty : string.Empty;
        var amount = item.TryGetProperty("amount", out var pAmt) && pAmt.TryGetDecimal(out var dAmt) ? dAmt : 0m;
        var currency = item.TryGetProperty("currency", out var pCur) ? pCur.GetString() ?? "USD" : "USD";
        var status = item.TryGetProperty("status", out var pStat) ? pStat.GetString() ?? "Submitted" : "Submitted";
        var date = item.TryGetProperty("occurredAtUtc", out var pDate) && pDate.TryGetDateTime(out var dt) ? dt : DateTime.UtcNow;
        var receipt = item.TryGetProperty("receiptCode", out var pRec) ? pRec.GetString() : null;
        return new AccountBillingLedgerItemDto(id, cat, desc, amount, currency, status, date, receipt);
    }
}

/// <summary>
/// Handler for <see cref="GetAccountIntegrationsQuery"/>.
/// Queries Personal Access Tokens, SSH/GPG keys, Webhooks, and IdentityProviders from the database.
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
        var activeIdps = await _sovereignRepository.GetActiveIdentityProviderNamesAsync(admin?.TenantId, ct);

        var patDtos = pats.Select(p => new AccountPatItemDto(
            p.Id,
            p.Name,
            p.TokenPrefix,
            AccountSecurityScoreHelper.ParseStringList(p.ScopesJson),
            p.CreatedAt,
            p.ExpiresAtUtc,
            p.LastUsedAtUtc,
            p.LastUsedIp ?? string.Empty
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
            activeIdps
        );
    }
}
