using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Catalogs;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Handler for <see cref="GetCrmGovernanceCatalogQuery"/>.
/// </summary>
public sealed class GetCrmGovernanceCatalogQueryHandler
    : IRequestHandler<GetCrmGovernanceCatalogQuery, Result<CrmGovernanceCatalogDto>>
{
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCrmGovernanceCatalogQueryHandler"/>.
    /// </summary>
    public GetCrmGovernanceCatalogQueryHandler(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    /// <summary>
    /// Returns the server-authoritative CRM governance catalog wrapped in <see cref="Result{T}"/>.
    /// </summary>
    public Task<Result<CrmGovernanceCatalogDto>> Handle(
        GetCrmGovernanceCatalogQuery request,
        CancellationToken ct
    )
    {
        Guid? resolvedTenantId = _currentUser.ContextTenantId
            ?? _currentUser.EffectiveTenantId
            ?? _currentUser.TenantId;

        if (!resolvedTenantId.HasValue || resolvedTenantId.Value == Guid.Empty)
        {
            return Task.FromResult(
                Result.Failure<CrmGovernanceCatalogDto>(
                    Error.Forbidden(
                        "CRM_TENANT_CONTEXT_REQUIRED",
                        "A valid tenant context is required to access the CRM governance catalog."
                    )
                )
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.overview.read")
            && !_currentUser.HasPermission("crm.settings.manage")
        )
        {
            return Task.FromResult(
                Result.Failure<CrmGovernanceCatalogDto>(
                    Error.Forbidden(
                        "CRM_FORBIDDEN",
                        "Missing required permission: crm.overview.read."
                    )
                )
            );
        }

        return Task.FromResult(
            Result<CrmGovernanceCatalogDto>.Success(CrmGovernanceCatalog.GetCatalog())
        );
    }
}
