using AstraFlow.Mediator;
using Core.Application.Abstractions; // Added missing import
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="DisableUser2FACommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DisableUser2FACommandHandler
    : IRequestHandler<DisableUser2FACommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DisableUser2FACommandHandler"/> class.
    /// </summary>
    public DisableUser2FACommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the disable user2 f a operation.
    /// </summary>
    public async Task<Result<bool>> Handle(DisableUser2FACommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Result.Failure<bool>(Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user")));
        }

        // Validate Access: Self or Admin
        if (user.Id != _currentUser.Id)
        {
            // If acting on another user, must have permission and scope access
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "users.update",
                ct
            );
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(user.TenantId))
                {
                    return Result.Failure<bool>(
                        Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"))
                    );
                }
            }
        }

        // Verify password before disabling security feature
        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Result.Failure<bool>(
                Error.Unauthorized(ErrorCodes.PasswordIncorrect, _l["password.incorrect"])
            );
        }

        // Disable 2FA
        user.IsTwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        user.BackupCodesJson = null;
        user.LastTwoFactorCodeUsed = null;
        user.LastTwoFactorCodeUsedAt = null;

        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
