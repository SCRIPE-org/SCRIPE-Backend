using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetDepartmentByIdQuery
/// </summary>
public sealed class GetDepartmentByIdQueryHandler
    : IRequestHandler<GetDepartmentByIdQuery, Result<DepartmentResponse>>
{
    private readonly IDepartmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetDepartmentByIdQueryHandler(
        IDepartmentRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<DepartmentResponse>> Handle(
        GetDepartmentByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("department") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetDetailedByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
        }

        if (_currentUser is null || _scopeResolver is null)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        var effectiveTenantId = OrganizationBranchScopeHelper.ResolveEffectiveTenantId(
            _currentUser
        );
        if (effectiveTenantId.HasValue)
        {
            if (entity.TenantId != effectiveTenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("department") }]
                );
            }
        }
        else if (
            !_currentUser.IsSystemProtectedAdmin
            || !OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(_currentUser)
        )
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.BranchId,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("department") }]
            );
        }

        return entity.ToResponse(_ids);
    }
}
