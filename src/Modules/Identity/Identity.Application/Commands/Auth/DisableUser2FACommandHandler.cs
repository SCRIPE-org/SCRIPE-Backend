using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Auth;

public class DisableUser2FACommandHandler : IRequestHandler<DisableUser2FACommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;

    public DisableUser2FACommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(DisableUser2FACommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Result.Failure<bool>(new Error("User.NotFound", "User not found"));
        }

        // Verify password before disabling security feature
        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Result.Failure<bool>(new Error("Auth.Invalid", "Invalid password"));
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
