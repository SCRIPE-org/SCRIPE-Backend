using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Domain.Entities;
using Identity.Application.Commands.Tenant;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements <see cref="ITenantProvisioner"/> by dispatching <see cref="CreateTenantCommand"/>
/// (Identity phase 1) and <see cref="AssignEditionCommand"/> (Entitlements phase 2) through
/// the AstraFlow mediator.
///
/// This mirrors the two-step saga that <c>TenantsController.CreateTenant()</c> performs so that
/// admin-triggered lead conversions receive the same full provisioning as manual tenant creation.
///
/// Registered in Identity.Infrastructure.DependencyInjection.cs as:
///   services.AddScoped&lt;ITenantProvisioner, TenantProvisioner&gt;();
/// </summary>
public sealed class TenantProvisioner : ITenantProvisioner
{
    private readonly ISender _mediator;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<TenantProvisioner> _logger;

    public TenantProvisioner(
        ISender mediator,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ILogger<TenantProvisioner> logger)
    {
        _mediator = mediator;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<TenantProvisionResult> ProvisionAsync(
        string name,
        string? code,
        string adminEmail,
        string encryptedEditionId,
        string? subscriptionType = null,
        string? currency = null,
        string? description = null,
        decimal? negotiatedAmount = null,
        string? negotiatedCurrency = null,
        CancellationToken ct = default)
    {
        // ── Phase 1: Create Tenant + Roles + Admin ────────────────────────────────
        var createResult = await _mediator.Send(
            new CreateTenantCommand(
                Name: name,
                Code: code ?? GenerateCode(name),
                ParentTenantId: null,
                Description: description,
                Address: null,
                AdminEmail: adminEmail,
                AdminUsername: null,            // auto-generated as "{code}_admin"
                EditionId: encryptedEditionId,
                SubscriptionType: subscriptionType,
                Currency: currency ?? "USD",
                PromotionId: null,
                PromoCode: null,
                SkipPayment: true,              // admin conversion → no payment required
                NegotiatedAmount: negotiatedAmount,
                NegotiatedCurrency: negotiatedCurrency ?? currency
            ), ct);

        if (!createResult.IsSuccess)
        {
            var recovered = await TryRecoverDirectSignupTenantAsync(
                name,
                code,
                adminEmail,
                encryptedEditionId,
                subscriptionType,
                currency,
                negotiatedAmount,
                negotiatedCurrency,
                ct);

            if (recovered is not null)
                return recovered;

            throw new InvalidOperationException(
                $"Tenant provisioning failed (phase 1): {createResult.Error?.Message ?? "unknown error"}");
        }

        var r = createResult.Value!;

        // ── Phase 2: Assign Edition (Entitlements) ────────────────────────────────
        // Mirrors the same Saga step that TenantsController performs after CreateTenantCommand.
        // Without this, the provisioned tenant has no subscription and therefore no permissions.
        string? subscriptionId = null;
        string? editionAssignmentError = null;

        try
        {
            var currency_ = Enum.TryParse<Currency>(currency ?? "USD", ignoreCase: true, out var cur)
                ? cur : Currency.USD;

            SubscriptionType? subType = null;
            if (!string.IsNullOrWhiteSpace(subscriptionType) &&
                Enum.TryParse<SubscriptionType>(subscriptionType, ignoreCase: true, out var parsed))
                subType = parsed;

            var assignResult = await _mediator.Send(
                new AssignEditionCommand(
                    TenantId: r.TenantId,
                    EditionId: encryptedEditionId,
                    Type: subType,
                    EndDate: null,
                    Currency: currency_,
                    SkipPayment: true,              // provisioner always bypasses payment
                    NegotiatedAmount: negotiatedAmount,
                    NegotiatedCurrency: negotiatedCurrency
                ), ct);

            if (assignResult.IsSuccess)
            {
                subscriptionId = assignResult.Value;
            }
            else
            {
                editionAssignmentError = assignResult.Error?.Message;
                _logger.LogWarning(
                    "Edition assignment failed during provisioning for tenant {TenantId}: {Error}",
                    r.TenantId, editionAssignmentError);
            }
        }
        catch (Exception ex)
        {
            editionAssignmentError = ex.Message;
            _logger.LogError(ex,
                "Unhandled exception during edition assignment in provisioner for tenant {TenantId}",
                r.TenantId);
        }

        return new TenantProvisionResult(
            TenantId: r.TenantId,
            AdminId: r.AdminId,
            AdminUsername: r.AdminUsername,
            AdminEmail: r.AdminEmail,
            AccountSetupUrl: r.AccountSetupUrl,
            SubscriptionId: subscriptionId,
            EditionAssignmentError: editionAssignmentError
        );
    }

    /// <summary>Generates a safe slug from the company name.</summary>
    private static string GenerateCode(string name)
    {
        var slug = name.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace(".", "-")
            .Replace(",", "")
            .Replace("'", "")
            .Replace("\"", "");

        // Keep only alphanumeric + hyphens
        slug = new string(slug.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());

        // Trim hyphens and truncate to 30 chars
        slug = slug.Trim('-');
        if (slug.Length > 30) slug = slug[..30].TrimEnd('-');
        if (string.IsNullOrEmpty(slug)) slug = "tenant";

        return slug;
    }

    private async Task<TenantProvisionResult?> TryRecoverDirectSignupTenantAsync(
        string name,
        string? code,
        string adminEmail,
        string encryptedEditionId,
        string? subscriptionType,
        string? currency,
        decimal? negotiatedAmount,
        string? negotiatedCurrency,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            !code.StartsWith("signup-", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var existingTenant = await _tenantRepository.GetByCodeAsync(code, ct);
        if (existingTenant is null)
            return null;

        var encryptedTenantId = _idEncryption.Encrypt(existingTenant.Id);
        string? subscriptionId = null;
        string? editionAssignmentError = null;

        try
        {
            var currency_ = Enum.TryParse<Currency>(currency ?? "USD", ignoreCase: true, out var cur)
                ? cur : Currency.USD;

            SubscriptionType? subType = null;
            if (!string.IsNullOrWhiteSpace(subscriptionType) &&
                Enum.TryParse<SubscriptionType>(subscriptionType, ignoreCase: true, out var parsed))
                subType = parsed;

            var assignResult = await _mediator.Send(
                new AssignEditionCommand(
                    TenantId: encryptedTenantId,
                    EditionId: encryptedEditionId,
                    Type: subType,
                    EndDate: null,
                    Currency: currency_,
                    SkipPayment: true,
                    NegotiatedAmount: negotiatedAmount,
                    NegotiatedCurrency: negotiatedCurrency
                ), ct);

            if (assignResult.IsSuccess)
            {
                subscriptionId = assignResult.Value;
            }
            else
            {
                editionAssignmentError = assignResult.Error?.Message
                    ?? "Existing direct-signup tenant recovered; subscription lookup required.";
            }
        }
        catch (Exception ex)
        {
            editionAssignmentError = ex.Message;
            _logger.LogWarning(ex,
                "Recovered direct-signup tenant {TenantId} but edition assignment retry failed",
                existingTenant.Id);
        }

        _logger.LogWarning(
            "Recovered existing direct-signup tenant by deterministic code. TenantId={TenantId}, Code={Code}, HasSubscriptionId={HasSubscriptionId}",
            existingTenant.Id, code, !string.IsNullOrWhiteSpace(subscriptionId));

        return new TenantProvisionResult(
            TenantId: encryptedTenantId,
            AdminId: string.Empty,
            AdminUsername: $"{code}_admin",
            AdminEmail: adminEmail.Trim().ToLowerInvariant(),
            AccountSetupUrl: string.Empty,
            SubscriptionId: subscriptionId,
            EditionAssignmentError: editionAssignmentError
        );
    }
}
