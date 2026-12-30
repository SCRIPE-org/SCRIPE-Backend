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
/// Handler for UpdateUserAvatarCommand.
/// Processes image via IImageService, saves as {username}.webp in FileHost/profile-images/.
/// </summary>
public sealed class UpdateUserAvatarCommandHandler
    : IRequestHandler<UpdateUserAvatarCommand, Result<string>>
{
    private readonly IUserRepository _userRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateUserAvatarCommandHandler"/>.
    /// </summary>
    public UpdateUserAvatarCommandHandler(
        IUserRepository userRepository,
        IImageService imageService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IMediaFileRegistrar mediaFileRegistrar
    )
    {
        _userRepository = userRepository;
        _imageService = imageService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _mediaFileRegistrar = mediaFileRegistrar;
    }

    /// <summary>
    /// Uploads, processes, and persists a new avatar image for the operator.
    /// </summary>
    public async Task<Result<string>> Handle(UpdateUserAvatarCommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && user.RowVersion is { Length: > 0 }
            && !user.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The operator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Delete old avatar if exists
        if (!string.IsNullOrEmpty(user.ProfileImageUrl))
        {
            await _imageService.DeleteAsync(user.ProfileImageUrl, "user-image", ct);
        }

        try
        {
            // Process and save new image — named by username, stored in FileHost/profile-images/
            var imageUrl = await _imageService.ProcessAndSaveAsync(
                request.ImageStream,
                request.FileName,
                user.Username, // File named by username
                "profile-image", // FileHost scheme
                256,
                2 * 1024 * 1024,
                ct
            );

            user.ProfileImageUrl = imageUrl;
            user.AdvanceRowVersion();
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
                        ? "The operator record was modified by another operation. Please refresh and retry."
                        : conflictMsg
                );
            }

            // Makes the avatar discoverable via CanAccessFileQuery/DownloadsController.
            // PublicUrl is recorded verbatim (including the "?v=" cache-buster
            // ProcessAndSaveAsync appends) since that is exactly what's stored on
            // the user record and what a caller will pass back as FilePath.
            // user.TenantId mirrors the user's own scoping exactly (null only for a
            // tenant-less global/system user) — an avatar is never meant to be
            // anonymously/cross-tenant visible, unlike a tenant branding logo.
            await _mediaFileRegistrar.RegisterAsync(
                new MediaFileRegistration(
                    Name: user.Username,
                    FileName: Path.GetFileName(imageUrl.Split('?')[0]),
                    ContentType: "image/webp",
                    Size: request.ImageStream.Length,
                    StoragePath: imageUrl,
                    PublicUrl: imageUrl,
                    TenantId: user.TenantId
                ),
                ct
            );

            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.ProfileUpdated,
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        UserId = request.UserId,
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
