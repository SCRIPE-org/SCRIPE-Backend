using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetDepartmentsQuery
/// </summary>
public sealed class GetDepartmentsQueryHandler
    : IRequestHandler<GetDepartmentsQuery, Result<PagedResult<DepartmentListResponse>>>
{
    private readonly IDepartmentRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetDepartmentsQueryHandler(
        IDepartmentRepository repository,
        SecureIdMapper ids,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _repository = repository;
        _ids = ids;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<PagedResult<DepartmentListResponse>>> Handle(
        GetDepartmentsQuery request,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (branchId is null || branchId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("branch") }]);
            }
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            branchId,
            request.IsActive,
            ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<DepartmentListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
