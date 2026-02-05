using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for UnlockUserCommand
/// </summary>
public sealed class UnlockUserCommandHandler : ICommandHandler<UnlockUserCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public UnlockUserCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(UnlockUserCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid user ID");
        }

        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound("User not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("users.update", ct);
        if (accessibleTenantIds != null)
        {
            if (!user.TenantId.HasValue || !accessibleTenantIds.Contains(user.TenantId.Value))
            {
                return Error.NotFound("User not found");
            }
        }

        user.LockoutEnd = null;
        user.FailedLoginAttempts = 0;
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
