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
/// Handler for RemoveAdminAvatarCommand.
/// Deletes the image file and clears the entity field.
/// </summary>
public sealed class RemoveAdminAvatarCommandHandler
    : IRequestHandler<RemoveAdminAvatarCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveAdminAvatarCommandHandler"/> class.
    /// </summary>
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

    /// <summary>
    /// Handles the remove admin avatar operation.
    /// </summary>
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

        await _imageService.DeleteAsync(admin.ProfileImageUrl, "profile-image", ct);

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
