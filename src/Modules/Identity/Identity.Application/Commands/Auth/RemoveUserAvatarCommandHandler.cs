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
/// Handler for RemoveUserAvatarCommand.
/// Deletes the image file and clears the entity field.
/// </summary>
public sealed class RemoveUserAvatarCommandHandler
    : IRequestHandler<RemoveUserAvatarCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IImageService _imageService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveUserAvatarCommandHandler"/> class.
    /// </summary>
    public RemoveUserAvatarCommandHandler(
        IUserRepository userRepository,
        IImageService imageService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _imageService = imageService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the remove user avatar operation.
    /// </summary>
    public async Task<Result> Handle(RemoveUserAvatarCommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (string.IsNullOrEmpty(user.ProfileImageUrl))
        {
            return Result.Success(); // No avatar to remove
        }

        await _imageService.DeleteAsync(user.ProfileImageUrl, "profile-image", ct);

        user.ProfileImageUrl = null;
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { UserId = request.UserId, Action = "AvatarRemoved" }
            ),
            ct
        );

        return Result.Success();
    }
}
