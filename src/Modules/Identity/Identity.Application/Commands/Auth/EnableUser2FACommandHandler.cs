using System.Text.Json;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Auth;

public class EnableUser2FACommandHandler : IRequestHandler<EnableUser2FACommand, Result<Enable2FAResult>>
{
    private readonly IUserRepository _userRepository;
    private readonly ITfaService _tfaService;
    private readonly IUnitOfWork _unitOfWork;

    public EnableUser2FACommandHandler(
        IUserRepository userRepository,
        ITfaService tfaService,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _tfaService = tfaService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Enable2FAResult>> Handle(EnableUser2FACommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Result.Failure<Enable2FAResult>(new Error("User.NotFound", "User not found"));
        }

        if (user.IsTwoFactorEnabled)
        {
            return Result.Failure<Enable2FAResult>(new Error("2FA.AlreadyEnabled", "2FA is already enabled"));
        }

        // 1. Generate Setup Info (Secret + QR Code)
        var setupInfo = _tfaService.GenerateSetupInfo(user.Email ?? user.Username);
        
        // 2. Generate Backup Codes
        var backupCodes = _tfaService.GenerateBackupCodes();
        
        // 3. Hash Backup Codes for storage
        var hashedBackupCodes = backupCodes.Select(c => _tfaService.HashBackupCode(c)).ToList();

        // 4. Store temp secret and hashed backup codes (don't enable yet)
        user.TwoFactorSecret = setupInfo.Secret; // Ensure ITfaService.GenerateSetupInfo returns .Secret
        user.BackupCodesJson = JsonSerializer.Serialize(hashedBackupCodes);
        // Note: IsTwoFactorEnabled remains false until user confirms with ConfirmUser2FACommand

        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        return new Enable2FAResult(
            QrCodeDataUri: setupInfo.QrCodeDataUri,
            ManualEntryKey: setupInfo.ManualEntryKey,
            BackupCodes: backupCodes
        );
    }
}
