using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Auth;

public class ConfirmUser2FACommandHandler : IRequestHandler<ConfirmUser2FACommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly ITfaService _tfaService;
    private readonly IUnitOfWork _unitOfWork;

    public ConfirmUser2FACommandHandler(
        IUserRepository userRepository,
        ITfaService tfaService,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(ConfirmUser2FACommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null || string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            return Result.Failure<bool>(new Error("2FA.NotSetup", "2FA setup not initiated"));
        }

        // Verify the code
        if (!_tfaService.VerifyCode(user.TwoFactorSecret, request.Code))
        {
            return Result.Failure<bool>(new Error("2FA.InvalidCode", "Invalid 2FA code"));
        }

        // Enable 2FA
        user.IsTwoFactorEnabled = true;

        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
