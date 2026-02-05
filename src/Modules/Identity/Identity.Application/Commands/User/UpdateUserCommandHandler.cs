using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for UpdateUserCommand
/// </summary>
public sealed class UpdateUserCommandHandler : ICommandHandler<UpdateUserCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public UpdateUserCommandHandler(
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

    public async Task<Result> Handle(UpdateUserCommand request, CancellationToken ct)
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

        // Update fields if provided
        if (request.FirstName != null)
            user.FirstName = request.FirstName;
        if (request.LastName != null)
            user.LastName = request.LastName;
        if (request.MiddleName != null)
            user.MiddleName = request.MiddleName;
        if (request.BirthDate.HasValue)
            user.BirthDate = request.BirthDate;
        if (request.Gender.HasValue)
            user.Gender = request.Gender;
        if (request.Country != null)
            user.Country = request.Country;
        if (request.Government != null)
            user.Government = request.Government;
        if (request.City != null)
            user.City = request.City;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
