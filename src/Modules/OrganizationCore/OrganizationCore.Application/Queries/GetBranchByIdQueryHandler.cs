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
/// Handler for GetBranchByIdQuery
/// </summary>
public sealed class GetBranchByIdQueryHandler
    : IRequestHandler<GetBranchByIdQuery, Result<BranchResponse>>
{
    private readonly IBranchRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetBranchByIdQueryHandler(
        IBranchRepository repository,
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

    public async Task<Result<BranchResponse>> Handle(
        GetBranchByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("branch") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        if (_currentUser is null || _scopeResolver is null)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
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
                    _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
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
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }

        if (
            !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.Id,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }

        return entity.ToResponse(_ids);
    }
}
