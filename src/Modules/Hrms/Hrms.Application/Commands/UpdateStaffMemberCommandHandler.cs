using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffMemberCommand
/// </summary>
public sealed class UpdateStaffMemberCommandHandler
    : IRequestHandler<UpdateStaffMemberCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly ILocalizer _l;

    public UpdateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateStaffMemberCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
        }

        // Cross-module reference: IdentityUserId may name either an Identity Admin or an
        // Identity User -- the field doesn't distinguish which, so both readers are tried
        // (Admin first, then User) before failing closed. Identity lives in a different
        // module, so this can't be a repository/EF navigation (rule 9); validated via the
        // same read-only IAdminReader/IUserReader adapters PartyKernel already uses for
        // LinkedAdminId/LinkedUserId (F-18b), tenant-scoped to the staff member's own
        // tenant (F-18 fold-in). A staff member with no tenant (system-level) has no tenant
        // context to validate against, so this check is skipped for that pre-existing edge
        // case rather than inventing new behavior for it.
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

            if (entity.TenantId.HasValue)
            {
                var adminResult = await _adminReader.GetByIdAsync(
                    entity.TenantId.Value,
                    decryptedIdentityUserId.Value,
                    ct
                );
                if (adminResult.IsFailure)
                {
                    var userResult = await _userReader.GetByIdAsync(
                        entity.TenantId.Value,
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

        entity.IdentityUserId = identityUserId;
        entity.FirstName = request.FirstName;
        entity.LastName = request.LastName;
        entity.Email = request.Email;
        entity.JobTitle = request.JobTitle;
        entity.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
