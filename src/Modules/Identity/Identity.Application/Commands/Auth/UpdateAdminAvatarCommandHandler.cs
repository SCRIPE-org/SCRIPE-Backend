using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for UpdateAdminAvatarCommand.
/// Processes image via IImageService, saves as {username}.webp in FileHost/admins-images/.
/// </summary>
public sealed class UpdateAdminAvatarCommandHandler
    : IRequestHandler<UpdateAdminAvatarCommand, Result<string>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAdminAvatarCommandHandler"/>.
    /// </summary>
    public UpdateAdminAvatarCommandHandler(
        IAdminRepository adminRepository,
        IImageService imageService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IMediaFileRegistrar mediaFileRegistrar
    )
    {
        _adminRepository = adminRepository;
        _imageService = imageService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _mediaFileRegistrar = mediaFileRegistrar;
    }

    /// <summary>
    /// Uploads, processes, and persists a new avatar image for the administrator.
    /// </summary>
    public async Task<Result<string>> Handle(UpdateAdminAvatarCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && admin.RowVersion is { Length: > 0 }
            && !admin.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Delete old avatar if exists
        if (!string.IsNullOrEmpty(admin.ProfileImageUrl))
        {
            await _imageService.DeleteAsync(admin.ProfileImageUrl, "admin-image", ct);
        }

        try
        {
            // Process and save new image — named by username, stored in FileHost/admins-images/
            var imageUrl = await _imageService.ProcessAndSaveAsync(
                request.ImageStream,
                request.FileName,
                admin.Username, // File named by username
                "profile-image", // FileHost scheme
                256,
                2 * 1024 * 1024,
                ct
            );

            admin.ProfileImageUrl = imageUrl;
            admin.AdvanceRowVersion();
            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
            {
                var conflictMsg = _l["entity.concurrencyConflict"];
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    string.IsNullOrWhiteSpace(conflictMsg)
                    || conflictMsg == "entity.concurrencyConflict"
                        ? "The administrator record was modified by another operation. Please refresh and retry."
                        : conflictMsg
                );
            }

            // Makes the avatar discoverable via CanAccessFileQuery/DownloadsController.
            // PublicUrl is recorded verbatim (including the "?v=" cache-buster
            // ProcessAndSaveAsync appends) since that is exactly what's stored on
            // the admin record and what a caller will pass back as FilePath.
            // admin.TenantId mirrors the admin's own scoping exactly (null only for a
            // tenant-less global/system admin) — an avatar is never meant to be
            // anonymously/cross-tenant visible, unlike a tenant branding logo.
            await _mediaFileRegistrar.RegisterAsync(
                new MediaFileRegistration(
                    Name: admin.Username,
                    FileName: Path.GetFileName(imageUrl.Split('?')[0]),
                    ContentType: "image/webp",
                    Size: request.ImageStream.Length,
                    StoragePath: imageUrl,
                    PublicUrl: imageUrl,
                    TenantId: admin.TenantId
                ),
                ct
            );

            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.ProfileUpdated,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        AdminId = request.AdminId,
                        Action = "AvatarUploaded",
                        ImageUrl = imageUrl,
                    }
                ),
                ct
            );

            return imageUrl;
        }
        catch (ArgumentException ex)
        {
            return Error.Validation(ex.Message);
        }
    }
}
