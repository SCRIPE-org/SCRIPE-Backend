using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Identity.Application.Commands.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements <see cref="ITenantProvisioner"/> by dispatching <see cref="CreateTenantCommand"/>
/// for tenant and initial user creation, followed by <see cref="ITenantSubscriptionManager.AssignEditionAsync"/>
/// for edition and subscription assignment.
/// </summary>
public sealed class TenantProvisioner : ITenantProvisioner
{
    private readonly ISender _mediator;
    private readonly ITenantSubscriptionManager _subscriptionManager;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<TenantProvisioner> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantProvisioner"/> class.
    /// </summary>
    public TenantProvisioner(
        ISender mediator,
        ITenantSubscriptionManager subscriptionManager,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ILogger<TenantProvisioner> logger
    )
    {
        _mediator = mediator;
        _subscriptionManager = subscriptionManager;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<TenantProvisionResult> ProvisionAsync(
        string name,
        string? code,
        string userEmail,
        string encryptedEditionId,
        string? subscriptionType = null,
        string? currency = null,
        string? description = null,
        decimal? negotiatedAmount = null,
        string? negotiatedCurrency = null,
        CancellationToken ct = default,
        bool skipPayment = false
    )
    {
        var createResult = await _mediator.Send(
            new CreateTenantCommand(
                Name: name,
                Code: code ?? GenerateCode(name),
                ParentTenantId: null,
                Description: description,
                Address: null,
                UserEmail: userEmail,
                OperationalUsername: null,
                EditionId: encryptedEditionId,
                SubscriptionType: subscriptionType,
                Currency: currency ?? "USD",
                PromotionId: null,
                PromoCode: null,
                SkipPayment: skipPayment,
                NegotiatedAmount: negotiatedAmount,
                NegotiatedCurrency: negotiatedCurrency ?? currency
            ),
            ct
        );

        if (!createResult.IsSuccess)
        {
            var recovered = await TryRecoverDirectSignupTenantAsync(
                code,
                userEmail,
                encryptedEditionId,
                subscriptionType,
                currency,
                negotiatedAmount,
                negotiatedCurrency,
                skipPayment,
                ct
            );

            if (recovered is not null)
                return recovered;

            throw new InvalidOperationException(
                $"Tenant provisioning failed during tenant creation: {createResult.Error?.Message ?? "unknown error"}"
            );
        }

        var r = createResult.Value!;
        var (subscriptionId, editionAssignmentError) = await AssignEditionSafelyAsync(
            r.TenantId,
            encryptedEditionId,
            subscriptionType,
            currency,
            negotiatedAmount,
            negotiatedCurrency,
            skipPayment,
            isRecovery: false,
            ct
        );

        return new TenantProvisionResult(
            TenantId: r.TenantId,
            UserId: r.UserId,
            OperationalUsername: r.OperationalUsername,
            UserEmail: r.UserEmail,
            AccountSetupUrl: r.AccountSetupUrl,
            SubscriptionId: subscriptionId,
            EditionAssignmentError: editionAssignmentError
        );
    }

    private async Task<TenantProvisionResult?> TryRecoverDirectSignupTenantAsync(
        string? code,
        string userEmail,
        string encryptedEditionId,
        string? subscriptionType,
        string? currency,
        decimal? negotiatedAmount,
        string? negotiatedCurrency,
        bool skipPayment,
        CancellationToken ct
    )
    {
        if (
            string.IsNullOrWhiteSpace(code)
            || !code.StartsWith("signup-", StringComparison.OrdinalIgnoreCase)
        )
            return null;

        var existingTenant = await _tenantRepository.GetByCodeAsync(code, ct);
        if (existingTenant is null)
            return null;

        var encryptedTenantId = _idEncryption.Encrypt(existingTenant.Id);
        var (subscriptionId, editionAssignmentError) = await AssignEditionSafelyAsync(
            encryptedTenantId,
            encryptedEditionId,
            subscriptionType,
            currency,
            negotiatedAmount,
            negotiatedCurrency,
            skipPayment,
            isRecovery: true,
            ct
        );

        _logger.LogWarning(
            "Recovered existing direct-signup tenant by deterministic code. TenantId={TenantId}, Code={Code}, HasSubscriptionId={HasSubscriptionId}",
            existingTenant.Id,
            code,
            !string.IsNullOrWhiteSpace(subscriptionId)
        );

        return new TenantProvisionResult(
            TenantId: encryptedTenantId,
            UserId: string.Empty,
            OperationalUsername: $"{code}_admin",
            UserEmail: userEmail.Trim().ToLowerInvariant(),
            AccountSetupUrl: string.Empty,
            SubscriptionId: subscriptionId,
            EditionAssignmentError: editionAssignmentError
        );
    }

    private async Task<(string? SubscriptionId, string? ErrorMessage)> AssignEditionSafelyAsync(
        string encryptedTenantId,
        string encryptedEditionId,
        string? subscriptionType,
        string? currency,
        decimal? negotiatedAmount,
        string? negotiatedCurrency,
        bool skipPayment,
        bool isRecovery,
        CancellationToken ct
    )
    {
        try
        {
            var assignResult = await _subscriptionManager.AssignEditionAsync(
                tenantId: encryptedTenantId,
                editionId: encryptedEditionId,
                subscriptionType: subscriptionType,
                endDate: null,
                currency: currency ?? "USD",
                skipPayment: skipPayment,
                negotiatedAmount: negotiatedAmount,
                negotiatedCurrency: negotiatedCurrency,
                ct: ct
            );

            if (assignResult.IsSuccess)
                return (assignResult.Value, null);

            var fallbackError = isRecovery
                ? "Existing direct-signup tenant recovered; subscription lookup required."
                : null;
            var errorMessage = assignResult.Error?.Message ?? fallbackError;

            if (!isRecovery)
            {
                _logger.LogWarning(
                    "Edition assignment failed during provisioning for tenant {TenantId}: {Error}",
                    encryptedTenantId,
                    errorMessage
                );
            }

            return (null, errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                isRecovery
                    ? "Recovered direct-signup tenant {TenantId} but edition assignment retry failed"
                    : "Unhandled exception during edition assignment in provisioner for tenant {TenantId}",
                encryptedTenantId
            );
            return (null, ex.Message);
        }
    }

    private static string GenerateCode(string name)
    {
        var slug = name.ToLowerInvariant()
            .Replace(" ", "-")
            .Replace(".", "-")
            .Replace(",", "")
            .Replace("'", "")
            .Replace("\"", "");

        slug = new string(slug.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray()).Trim('-');
        if (slug.Length > 30)
            slug = slug[..30].TrimEnd('-');

        return string.IsNullOrEmpty(slug) ? "tenant" : slug;
    }
}
