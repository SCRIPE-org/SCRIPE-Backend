using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetEmploymentRecordsQuery
/// </summary>
public sealed class GetEmploymentRecordsQueryHandler
    : IRequestHandler<GetEmploymentRecordsQuery, Result<PagedResult<EmploymentRecordListResponse>>>
{
    private readonly IEmploymentRecordRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly IStaffMemberRepository? _staffMemberRepository;
    private readonly IIdEncryptionService? _idEncryption;

    public GetEmploymentRecordsQueryHandler(
        IEmploymentRecordRepository repository,
        SecureIdMapper ids,
        IStaffMemberRepository? staffMemberRepository = null,
        IIdEncryptionService? idEncryption = null)
    {
        _repository = repository;
        _ids = ids;
        _staffMemberRepository = staffMemberRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<EmploymentRecordListResponse>>> Handle(
        GetEmploymentRecordsQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.SortBy,
            request.SortDirection,
            ct);

        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();

        if (_staffMemberRepository != null && dtos.Count > 0)
        {
            var resolvedIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
            foreach (var rawId in items.Select(i => i.StaffMemberId).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct())
            {
                var dec = _idEncryption?.TryDecrypt(rawId);
                if (dec.HasValue && dec.Value != Guid.Empty)
                {
                    resolvedIds[rawId] = dec.Value;
                }
                else if (Guid.TryParse(rawId, out var parsed) && parsed != Guid.Empty)
                {
                    resolvedIds[rawId] = parsed;
                }
            }

            if (resolvedIds.Count > 0)
            {
                var staffList = await _staffMemberRepository.GetByIdsAsync(resolvedIds.Values.Distinct().ToList(), ct);
                var staffById = staffList.ToDictionary(s => s.Id);
                for (int i = 0; i < dtos.Count; i++)
                {
                    if (resolvedIds.TryGetValue(dtos[i].StaffMemberId, out var sid) &&
                        staffById.TryGetValue(sid, out var staff))
                    {
                        dtos[i] = dtos[i] with
                        {
                            StaffMemberCode = staff.EmployeeCode,
                            StaffMemberName = staff.DisplayName
                        };
                    }
                }
            }
        }

        return new PagedResult<EmploymentRecordListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
