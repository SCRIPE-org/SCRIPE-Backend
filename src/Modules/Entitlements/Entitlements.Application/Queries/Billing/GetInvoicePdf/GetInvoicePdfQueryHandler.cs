using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Entitlements.Application.Services;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetInvoicePdf;

/// <summary>
/// Handler for <see cref="GetInvoicePdfQuery"/> — builds a field-level-redacted
/// <see cref="TransactionalDocumentModel"/> and delegates synchronous PDF rendering
/// to <see cref="IDocumentGenerationService"/> (DataTransfer) without creating background jobs
/// or persistent artifacts.
/// </summary>
public sealed class GetInvoicePdfQueryHandler : IRequestHandler<GetInvoicePdfQuery, Result<byte[]>>
{
    private readonly IInvoiceRepository _invoiceRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IDocumentGenerationService _documentGenerationService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetInvoicePdfQueryHandler"/>.
    /// </summary>
    public GetInvoicePdfQueryHandler(
        IInvoiceRepository invoiceRepo,
        ITenantInfoResolver tenantInfoResolver,
        IIdEncryptionService idEncryption,
        IPermissionChecker permissionChecker,
        IDocumentGenerationService documentGenerationService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        ICurrentUser? currentUser = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _invoiceRepo = invoiceRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
        _documentGenerationService = documentGenerationService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    /// <inheritdoc />
    public async Task<Result<byte[]>> Handle(GetInvoicePdfQuery request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.InvoiceId);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid invoice ID.");
        }

        var invoice = await _invoiceRepo.GetByIdAsync(decryptedId.Value, ct);
        if (invoice is null || invoice.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");
        }

        // Ownership gate — a rendered PDF exposes the same financial data as JSON.
        if (!await _permissionChecker.CanAccessTenantAsync(invoice.TenantId, ct))
        {
            return Error.NotFound(ErrorCodes.NotFound, "Invoice not found.");
        }

        var tenantInfo = await _tenantInfoResolver.GetByIdAsync(invoice.TenantId, ct);
        var tenantName = tenantInfo?.CompanyName ?? tenantInfo?.Name ?? "Customer";
        var tenantDomain = tenantInfo?.Code ?? string.Empty;

        var restrictedFields = await InvoicePdfRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            ct
        );
        var redacted = InvoicePdfRedactionHelper.BuildModel(
            invoice,
            tenantName,
            tenantDomain,
            restrictedFields
        );

        var locale = ResolveLocale(_currentUser);
        var isWhiteLabel =
            _featureChecker is not null
            && await _featureChecker.IsEnabledAsync(
                invoice.TenantId,
                "Tenancy.Branding.Enabled",
                ct
            );

        var documentModel = EntitlementsTransactionalDocumentMapper.BuildInvoiceDocumentModel(
            invoice,
            redacted,
            restrictedFields,
            locale,
            isWhiteLabel,
            tenantInfo?.CountryCode
        );

        var generated = await _documentGenerationService.GenerateTransactionalDocumentAsync(
            new TransactionalDocumentRequest(
                TenantId: invoice.TenantId,
                Locale: locale,
                Model: documentModel,
                Format: DocumentFormat.Pdf,
                FileNameOverride: $"invoice-{redacted.InvoiceNumber}.pdf",
                PreferTenantBranding: true
            ),
            ct
        );

        return generated.IsSuccess
            ? Result.Success(generated.Value.Content)
            : Result.Failure<byte[]>(generated.Error);
    }

    private static string ResolveLocale(ICurrentUser? currentUser)
    {
        if (
            !string.IsNullOrWhiteSpace(currentUser?.Language)
            && currentUser.Language.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "ar";
        }

        if (
            string.IsNullOrWhiteSpace(currentUser?.Language)
            && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals(
                "ar",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return "ar";
        }

        return "en";
    }
}
