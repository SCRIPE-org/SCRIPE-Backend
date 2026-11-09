using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateStaffMemberCommand
/// </summary>
public sealed class CreateStaffMemberCommandHandler
    : IRequestHandler<CreateStaffMemberCommand, Result<string>>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateStaffMemberCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var maxStaff = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "Hrms.Staff.MaxPerTenant",
            ct
        );
        if (maxStaff >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId.Value && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxStaff)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum staff profiles limit reached ({maxStaff})."
                );
            }
        }

        // Cross-module reference: IdentityUserId may name either an Identity Admin or an
        // Identity User -- the field doesn't distinguish which, so both readers are tried
        // (Admin first, then User) before failing closed. Identity lives in a different
        // module, so this can't be a repository/EF navigation (rule 9); validated via the
        // same read-only IAdminReader/IUserReader adapters PartyKernel already uses for
        // LinkedAdminId/LinkedUserId (F-18b), tenant-scoped to the current caller (F-18
        // fold-in). No tenant context (system-level creation) skips this check rather than
        // inventing new behavior for that edge case.
        Guid? identityUserId = null;
        if (!string.IsNullOrEmpty(request.IdentityUserId))
        {
            var decryptedIdentityUserId = _idEncryption.TryDecrypt(request.IdentityUserId);
            if (decryptedIdentityUserId is null || decryptedIdentityUserId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("user") }]
                );
            }

            if (_currentUser.TenantId.HasValue)
            {
                var adminResult = await _adminReader.GetByIdAsync(
                    _currentUser.TenantId.Value,
                    decryptedIdentityUserId.Value,
                    ct
                );
                if (adminResult.IsFailure)
                {
                    var userResult = await _userReader.GetByIdAsync(
                        _currentUser.TenantId.Value,
                        decryptedIdentityUserId.Value,
                        ct
                    );
                    if (userResult.IsFailure)
                    {
                        return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                    }
                }
            }

            identityUserId = decryptedIdentityUserId.Value;
        }

        var entity = new StaffMember
        {
            TenantId = tenantId.Value,
            IdentityUserId = identityUserId,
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
