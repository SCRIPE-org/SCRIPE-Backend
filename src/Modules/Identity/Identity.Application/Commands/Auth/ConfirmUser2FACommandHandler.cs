using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Executes the business operations for processing the <see cref="ConfirmUser2FACommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ConfirmUser2FACommandHandler
    : IRequestHandler<ConfirmUser2FACommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly ITfaService _tfaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmUser2FACommandHandler"/> class.
    /// </summary>
    public ConfirmUser2FACommandHandler(
        IUserRepository userRepository,
        ITfaService tfaService,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Handles the confirm user2 f a operation.
    /// </summary>
    public async Task<Result<bool>> Handle(ConfirmUser2FACommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null || string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorNotInitiated, _l["twoFactor.notInitiated"])
            );
        }

        // Verify the code
        if (!_tfaService.VerifyCode(user.TwoFactorSecret, request.Code))
        {
            return Result.Failure<bool>(
                Error.Validation(ErrorCodes.TwoFactorInvalidCode, _l["twoFactor.invalidCode"])
            );
        }

        // Enable 2FA
        user.IsTwoFactorEnabled = true;

        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
