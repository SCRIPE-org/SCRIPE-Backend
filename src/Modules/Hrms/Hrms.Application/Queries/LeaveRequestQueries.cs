using Hrms.Application.Mapping;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetLeaveRequestsQuery(
    string? StaffMemberId = null,
    string? BranchId = null,
    string? LeaveTypeId = null,
    LeaveRequestStatus? Status = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<PagedResult<LeaveRequestListResponse>>>;

public sealed class GetLeaveRequestsQueryHandler
    : IRequestHandler<GetLeaveRequestsQuery, Result<PagedResult<LeaveRequestListResponse>>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeaveRequestsQueryHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<LeaveRequestListResponse>>> Handle(
        GetLeaveRequestsQuery request, CancellationToken ct)
    {
        Guid? staffId = null;
        if (!string.IsNullOrWhiteSpace(request.StaffMemberId))
        {
            staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
            if (!staffId.HasValue || staffId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid staff member filter identifier.");
            }
        }

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid branch filter identifier.");
            }
        }

        Guid? leaveTypeId = null;
        if (!string.IsNullOrWhiteSpace(request.LeaveTypeId))
        {
            leaveTypeId = _idEncryption.TryDecrypt(request.LeaveTypeId);
            if (!leaveTypeId.HasValue || leaveTypeId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid leave type filter identifier.");
            }
        }

        var tenantId = _currentUser.TenantId;

        var (items, totalCount) = await _requestRepository.GetPagedAsync(
            tenantId,
            staffId,
            branchId,
            leaveTypeId,
            request.Status,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            ct
        );

        var staffIds = items.Select(x => x.StaffMemberId).Distinct().ToList();
        var staffList = await _staffRepository.GetByIdsAsync(staffIds, ct);
        var staffDict = staffList.ToDictionary(s => s.Id);

        var leaveTypeIds = items.Select(x => x.LeaveTypeId).Distinct().ToList();
        var leaveTypesDict = new Dictionary<Guid, LeaveType>();
        foreach (var ltId in leaveTypeIds)
        {
            var lt = await _leaveTypeRepository.GetByIdAsync(ltId, ct);
            if (lt is not null)
            {
                leaveTypesDict[lt.Id] = lt;
            }
        }

        var dtos = items.Select(r =>
        {
            staffDict.TryGetValue(r.StaffMemberId, out var staff);
            leaveTypesDict.TryGetValue(r.LeaveTypeId, out var lt);

            return new LeaveRequestListResponse(
                Id: _idEncryption.Encrypt(r.Id),
                StaffMemberId: _idEncryption.Encrypt(r.StaffMemberId),
                EmployeeCode: staff?.EmployeeCode ?? string.Empty,
                StaffFullName: staff is not null ? $"{staff.FirstName} {staff.LastName}".Trim() : string.Empty,
                DepartmentName: staff?.JobTitle,
                BranchName: null,
                LeaveTypeId: _idEncryption.Encrypt(r.LeaveTypeId),
                LeaveTypeCode: lt?.Code ?? string.Empty,
                LeaveTypeNameEn: lt?.NameEn ?? string.Empty,
                LeaveTypeNameAr: lt?.NameAr ?? string.Empty,
                Category: lt?.Category ?? LeaveCategory.Annual,
                DeductsFromAnnualBalance: lt?.DeductsFromAnnualBalance ?? true,
                StartDate: r.StartDate,
                EndDate: r.EndDate,
                TotalDays: r.TotalDays,
                Status: r.Status,
                HasAttachment: !string.IsNullOrWhiteSpace(r.AttachmentMediaId) || !string.IsNullOrWhiteSpace(r.AttachmentFileName),
                CreatedAt: r.CreatedAt
            );
        }).ToList();

        return new PagedResult<LeaveRequestListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

public sealed record GetLeaveRequestByIdQuery(string Id) : IQuery<Result<LeaveRequestResponse>>;

public sealed class GetLeaveRequestByIdQueryHandler
    : IRequestHandler<GetLeaveRequestByIdQuery, Result<LeaveRequestResponse>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetLeaveRequestByIdQueryHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids)
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<LeaveRequestResponse>> Handle(GetLeaveRequestByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (!id.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid leave request ID.");
        }

        var entity = await _requestRepository.GetByIdAsync(id.Value, ct);
        if (entity is null)
        {
            return Error.NotFound("LeaveRequestNotFound", "Leave request was not found.");
        }

        var staff = await _staffRepository.GetByIdAsync(entity.StaffMemberId, ct);
        var leaveType = await _leaveTypeRepository.GetByIdAsync(entity.LeaveTypeId, ct);

        var dto = entity.ToResponse(_ids);
        return Result.Success(dto with
        {
            EmployeeCode = staff?.EmployeeCode ?? string.Empty,
            StaffFullName = staff is not null ? $"{staff.FirstName} {staff.LastName}".Trim() : string.Empty,
            DepartmentName = staff?.JobTitle,
            LeaveTypeCode = leaveType?.Code ?? string.Empty,
            LeaveTypeNameEn = leaveType?.NameEn ?? string.Empty,
            LeaveTypeNameAr = leaveType?.NameAr ?? string.Empty,
            Category = leaveType?.Category ?? LeaveCategory.Annual,
            DeductsFromAnnualBalance = leaveType?.DeductsFromAnnualBalance ?? true
        });
    }
}
