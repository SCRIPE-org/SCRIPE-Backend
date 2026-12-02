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
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetDepartmentsQueryHandler(
        IDepartmentRepository repository,
        SecureIdMapper ids,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null)
    {
        _repository = repository;
        _ids = ids;
        _idEncryption = idEncryption;
        _l = localizer;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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

        var restricted = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("departments", ct)
            : null;

        var includeName = restricted is null || !restricted.Contains("Name", StringComparer.OrdinalIgnoreCase);
        var includeNameEn = restricted is null || !restricted.Contains("NameEn", StringComparer.OrdinalIgnoreCase);
        var includeNameAr = restricted is null || !restricted.Contains("NameAr", StringComparer.OrdinalIgnoreCase);
        var includeCode = restricted is null || !restricted.Contains("Code", StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Search) &&
            !includeName && !includeNameEn && !includeNameAr && !includeCode)
        {
            return new PagedResult<DepartmentListResponse>(
                Array.Empty<DepartmentListResponse>(),
                0,
                request.Page,
                request.PageSize);
        }

        var hasRestrictedSearch = !includeName || !includeNameEn || !includeNameAr || !includeCode;
        var (items, totalCount) = (!string.IsNullOrWhiteSpace(request.Search) && hasRestrictedSearch)
            ? await _repository.GetPagedFilteredAsync(
                request.Page,
                request.PageSize,
                request.Search,
                branchId,
                request.IsActive,
                includeName,
                includeNameEn,
                includeNameAr,
                includeCode,
                ct)
            : await _repository.GetPagedAsync(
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
