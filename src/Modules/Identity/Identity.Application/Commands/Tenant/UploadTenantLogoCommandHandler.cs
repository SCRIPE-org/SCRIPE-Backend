using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UploadTenantLogo"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UploadTenantLogoCommandHandler
    : IRequestHandler<UploadTenantLogoCommand, Result<string>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IFileService _fileService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UploadTenantLogoCommandHandler(
        ITenantRepository tenantRepository,
        IFileService fileService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _fileService = fileService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(
        UploadTenantLogoCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedIdDecrypted is null || decryptedIdDecrypted == Guid.Empty)
        {
            return Result.Failure<string>(
                Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                )
            );
        }
        var decryptedId = decryptedIdDecrypted.Value;

        // Use GetByIdWithSettingsAsync to ensure Settings are loaded
        // This prevents creating a duplicate settings record and violating unique constraints
        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(
            decryptedId,
            cancellationToken
        );
        if (tenant == null)
        {
            return Result.Failure<string>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"))
            );
        }

        // Generate filename based on Tenant Code as requested
        var extension = Path.GetExtension(request.FileName).TrimStart('.').ToLowerInvariant();
        var storedFileName = $"{tenant.Code}_logo.{extension}";

        try
        {
            // Save file using new "tenant-logo" scheme and custom filename
            var logoUrl = await _fileService.SaveFileAsync(
                request.FileStream,
                request.FileName,
                "tenant-logo",
                preferredFileName: storedFileName,
                cancellationToken: cancellationToken
            );

            // Update Tenant Settings
            if (tenant.Settings == null)
            {
                tenant.Settings = new TenantSettings { TenantId = tenant.Id };
            }

            tenant.Settings.LogoUrl = logoUrl;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(logoUrl);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<string>(Error.Validation(ex.Message));
        }
        catch (Exception)
        {
            return Result.Failure<string>(Error.Problem(_l["tenant.logoUploadFailed"]));
        }
    }
}
