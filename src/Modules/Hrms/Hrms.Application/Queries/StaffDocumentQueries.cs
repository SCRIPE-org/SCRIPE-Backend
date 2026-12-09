using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetStaffDocumentsByStaffMemberQuery(
    string StaffMemberId,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<StaffDocumentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetStaffDocumentsByStaffMemberQueryHandler
    : IRequestHandler<
        GetStaffDocumentsByStaffMemberQuery,
        Result<IReadOnlyList<StaffDocumentResponse>>
    >
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffDocumentRepository _documentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffDocumentsByStaffMemberQueryHandler(
        IStaffMemberRepository staffRepository,
        IStaffDocumentRepository documentRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepository = staffRepository;
        _documentRepository = documentRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<StaffDocumentResponse>>> Handle(
        GetStaffDocumentsByStaffMemberQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (!staffId.HasValue || staffId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Access to this staff member's branch is not authorized."
            );
        }

        var docs = await _documentRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var descending = SortCriteriaHelper.IsDescending(request.SortDirection);
        IOrderedEnumerable<StaffDocument> orderedDocs = SortCriteriaHelper.NormalizeKey(
            request.SortBy
        ) switch
        {
            "title" => descending
                ? docs.OrderByDescending(d => d.Title, StringComparer.OrdinalIgnoreCase)
                : docs.OrderBy(d => d.Title, StringComparer.OrdinalIgnoreCase),
            "documenttype" => descending
                ? docs.OrderByDescending(d => d.DocumentType)
                : docs.OrderBy(d => d.DocumentType),
            "issuedate" => descending
                ? docs.OrderByDescending(d => d.IssueDate)
                : docs.OrderBy(d => d.IssueDate),
            "expirydate" => descending
                ? docs.OrderByDescending(d => d.ExpiryDate)
                : docs.OrderBy(d => d.ExpiryDate),
            "filesize" => descending
                ? docs.OrderByDescending(d => d.FileSize)
                : docs.OrderBy(d => d.FileSize),
            "isconfidential" => descending
                ? docs.OrderByDescending(d => d.IsConfidential)
                : docs.OrderBy(d => d.IsConfidential),
            "createdat" => descending
                ? docs.OrderByDescending(d => d.CreatedAt)
                : docs.OrderBy(d => d.CreatedAt),
            _ => docs.OrderByDescending(d => d.CreatedAt),
        };

        var canViewConfidential =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("employee-documents.view-confidential")
            || _currentUser.HasPermission("personal-records.view-sensitive");

        var dtos = orderedDocs
            .ThenBy(d => d.Id)
            .Select(d =>
            {
                var dto = d.ToResponse(_ids);
                return d.IsConfidential && !canViewConfidential
                    ? dto with
                    {
                        DocumentMediaId = "[Protected]",
                    }
                    : dto;
            })
            .ToList();

        IReadOnlyList<StaffDocumentResponse> result = dtos;
        return Result.Success(result);
    }
}
