using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for UpdateAdminAvatarCommand.
/// Processes image via IImageService, saves as {username}.webp in FileHost/admins-images/.
/// </summary>
public sealed class UpdateAdminAvatarCommandHandler
    : ICommandHandler<UpdateAdminAvatarCommand, string>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public UpdateAdminAvatarCommandHandler(
        IAdminRepository adminRepository,
        IImageService imageService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _imageService = imageService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(UpdateAdminAvatarCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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
                "admin-image", // FileHost scheme
                256,
                2 * 1024 * 1024,
                ct
            );

            admin.ProfileImageUrl = imageUrl;
            await _unitOfWork.SaveChangesAsync(ct);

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

/// <summary>
/// Handler for RemoveAdminAvatarCommand.
/// Deletes the image file and clears the entity field.
/// </summary>
public sealed class RemoveAdminAvatarCommandHandler : ICommandHandler<RemoveAdminAvatarCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public RemoveAdminAvatarCommandHandler(
        IAdminRepository adminRepository,
        IImageService imageService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _imageService = imageService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result> Handle(RemoveAdminAvatarCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (string.IsNullOrEmpty(admin.ProfileImageUrl))
        {
            return Result.Success(); // No avatar to remove
        }

        await _imageService.DeleteAsync(admin.ProfileImageUrl, "admin-image", ct);

        admin.ProfileImageUrl = null;
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, Action = "AvatarRemoved" }
            ),
            ct
        );

        return Result.Success();
    }
}
