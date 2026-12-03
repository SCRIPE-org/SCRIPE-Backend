using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for DeleteStaffMemberCommand
/// </summary>
public sealed class DeleteStaffMemberCommandHandler
    : IRequestHandler<DeleteStaffMemberCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;

    public DeleteStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteStaffMemberCommand request, CancellationToken ct)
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

        if (_currentUser != null)
        {
            if (_currentUser.TenantId.HasValue)
            {
                if (entity.TenantId != _currentUser.TenantId)
                {
                    return Error.Forbidden(
                        ErrorCodes.TenantAccessDenied,
                        "Cross-tenant access forbidden."
                    );
                }
            }
            else if (!_currentUser.IsSuperAdmin)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }

        // Raised BEFORE Delete and inside the same unit of work, so the
        // "hrms.staff-member deleted" record reaches the outbox in the same transaction as the delete
        // -- see StaffMember.RaiseDeletedEvent. This type is a primary EntityReference target, so
        // this line is what keeps a custom field on another record from pointing at a staff member who
        // no longer exists.
        entity.RaiseDeletedEvent();

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
