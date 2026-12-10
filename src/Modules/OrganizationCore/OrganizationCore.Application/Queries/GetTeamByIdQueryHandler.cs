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
/// Handler for GetTeamByIdQuery
/// </summary>
public sealed class GetTeamByIdQueryHandler
    : IRequestHandler<GetTeamByIdQuery, Result<TeamResponse>>
{
    private readonly ITeamRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly IDepartmentRepository? _departmentRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetTeamByIdQueryHandler(
        ITeamRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        IDepartmentRepository? departmentRepository = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _departmentRepository = departmentRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<TeamResponse>> Handle(GetTeamByIdQuery request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("team") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("team"));
        }

        if (_currentUser is null || _scopeResolver is null)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("team") }]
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
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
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
                _l["entity.accessDenied", new { entity = _l.Entity("team") }]
            );
        }

        var department = entity.DepartmentNavigation
            ?? (
                _departmentRepository is not null
                    ? await _departmentRepository.GetByIdAsync(entity.DepartmentId, ct)
                    : null
            );
        if (department is null || department.IsDeleted)
        {
            if (
                !await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                    _scopeResolver,
                    _currentUser,
                    ct,
                    entity.TenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
                );
            }
        }
        else
        {
            if (entity.TenantId.HasValue && department.TenantId != entity.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
                );
            }

            if (
                !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    department.BranchId,
                    ct,
                    entity.TenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["entity.accessDenied", new { entity = _l.Entity("team") }]
                );
            }
        }

        return entity.ToResponse(_ids);
    }
}
