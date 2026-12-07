using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UploadTenantLogoCommand"/> command.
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
    private readonly IMediaFileRegistrar _mediaFileRegistrar;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="UploadTenantLogoCommandHandler"/> class.
    /// </summary>
    public UploadTenantLogoCommandHandler(
        ITenantRepository tenantRepository,
        IFileService fileService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        IMediaFileRegistrar mediaFileRegistrar,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _fileService = fileService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _mediaFileRegistrar = mediaFileRegistrar;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the upload tenant logo operation.
    /// </summary>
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

        if (
            !_currentUser.HasPermission("tenants.update")
            || !_currentUser.CanAccessTenant(decryptedId)
        )
        {
            return Result.Failure<string>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"))
            );
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.update",
            cancellationToken
        );
        if (accessibleTenantIds is not null && !accessibleTenantIds.Contains(decryptedId))
        {
            return Result.Failure<string>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"))
            );
        }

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

        // Tenant codes are user-controlled and can contain path separators. Use
        // the immutable tenant ID so local storage cannot escape its scheme root.
        var extension = Path.GetExtension(request.FileName).TrimStart('.').ToLowerInvariant();
        var storedFileName = $"{tenant.Id:N}_logo.{extension}";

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

            // Registered with a null TenantId, not tenant.Id: a tenant logo's
            // entire purpose is to be displayed on that tenant's public,
            // unauthenticated login page, so it is genuinely tenant-global —
            // CanAccessFileQuery must allow the anonymous pre-login visitor
            // to see it, which BaseDbContext's tenant filter only does for a
            // null TenantId. This does not expose anything the login page
            // wasn't already showing to any visitor by design.
            using (
                var rlsScope = _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "UploadTenantLogoCommandHandler.RegisterPublicLogo"
                )
            )
            {
                await _mediaFileRegistrar.RegisterAsync(
                    new MediaFileRegistration(
                        Name: $"{tenant.Code}_logo",
                        FileName: storedFileName,
                        ContentType: _fileService.GetContentType($".{extension}"),
                        Size: request.FileSize,
                        StoragePath: logoUrl,
                        PublicUrl: logoUrl,
                        TenantId: null
                    ),
                    cancellationToken
                );
            }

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
