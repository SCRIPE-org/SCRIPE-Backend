using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetEmploymentContractsByStaffMemberQueryHandler : IRequestHandler<GetEmploymentContractsByStaffMemberQuery, Result<IReadOnlyList<EmploymentContractResponse>>>
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;

    public GetEmploymentContractsByStaffMemberQueryHandler(
        IStaffMemberRepository staffRepository,
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ICurrentUser currentUser)
    {
        _staffRepository = staffRepository;
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<EmploymentContractResponse>>> Handle(GetEmploymentContractsByStaffMemberQuery request, CancellationToken ct)
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffId is null || staffId == Guid.Empty)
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
                return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var contracts = await _contractRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var canViewSalary = _currentUser.IsSuperAdmin || _currentUser.HasPermission("employment-contracts.view-salary");

        var dtos = contracts.Select(c =>
        {
            var res = _mapper.Map<EmploymentContractResponse>(c);
            return canViewSalary ? res : res with { BaseSalary = null };
        }).ToList();

        IReadOnlyList<EmploymentContractResponse> readonlyDtos = dtos;
        return Result.Success(readonlyDtos);
    }
}

public sealed class GetEmploymentContractByIdQueryHandler : IRequestHandler<GetEmploymentContractByIdQuery, Result<EmploymentContractResponse>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;

    public GetEmploymentContractByIdQueryHandler(
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ICurrentUser currentUser)
    {
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<Result<EmploymentContractResponse>> Handle(GetEmploymentContractByIdQuery request, CancellationToken ct)
    {
        var contractId = _idEncryption.TryDecrypt(request.Id);
        if (contractId is null || contractId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid contract ID.");
        }

        var contract = await _contractRepository.GetByIdAsync(contractId.Value, ct);
        if (contract is null)
        {
            return Error.NotFound("ContractNotFound", "Employment contract not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (contract.TenantId != _currentUser.TenantId)
                return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var canViewSalary = _currentUser.IsSuperAdmin || _currentUser.HasPermission("employment-contracts.view-salary");
        var res = _mapper.Map<EmploymentContractResponse>(contract);

        return Result.Success(canViewSalary ? res : res with { BaseSalary = null });
    }
}

public sealed class GetExpiringContractsQueryHandler : IRequestHandler<GetExpiringContractsQuery, Result<IReadOnlyList<EmploymentContractResponse>>>
{
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;

    public GetExpiringContractsQueryHandler(
        IEmploymentContractRepository contractRepository,
        IMapper mapper,
        ICurrentUser currentUser)
    {
        _contractRepository = contractRepository;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<EmploymentContractResponse>>> Handle(GetExpiringContractsQuery request, CancellationToken ct)
    {
        var withinDays = Math.Clamp(request.WithinDays, 1, 365);
        var contracts = await _contractRepository.GetExpiringContractsAsync(_currentUser.TenantId, withinDays, ct);
        var canViewSalary = _currentUser.IsSuperAdmin || _currentUser.HasPermission("employment-contracts.view-salary");

        var dtos = contracts.Select(c =>
        {
            var res = _mapper.Map<EmploymentContractResponse>(c);
            return canViewSalary ? res : res with { BaseSalary = null };
        }).ToList();

        IReadOnlyList<EmploymentContractResponse> readonlyDtos = dtos;
        return Result.Success(readonlyDtos);
    }
}
