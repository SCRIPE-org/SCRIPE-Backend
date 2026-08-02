using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateStaffMemberCommand
/// </summary>
public sealed class CreateStaffMemberCommandHandler : IRequestHandler<CreateStaffMemberCommand, Result<string>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateStaffMemberCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var maxStaff = await _featureChecker.GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", ct);
        if (maxStaff >= 0)
        {
            var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxStaff)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum staff profiles limit reached ({maxStaff}).");
            }
        }
        var entity = new StaffMember
        {
            TenantId = _currentUser.TenantId,
            IdentityUserId = request.IdentityUserId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            JobTitle = request.JobTitle,
            IsActive = request.IsActive,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
