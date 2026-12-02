using Hrms.Application.Mapping;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetPublicHolidaysQuery(int Year, string? BranchId = null) : IQuery<Result<IReadOnlyList<PublicHolidayResponse>>>;

public sealed class GetPublicHolidaysQueryHandler : IRequestHandler<GetPublicHolidaysQuery, Result<IReadOnlyList<PublicHolidayResponse>>>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetPublicHolidaysQueryHandler(
        IPublicHolidayRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<IReadOnlyList<PublicHolidayResponse>>> Handle(GetPublicHolidaysQuery request, CancellationToken ct)
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(request.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (!branchId.HasValue)
            {
                return Error.Validation("InvalidBranchId", "Invalid branch ID.");
            }
        }

        var items = await _repository.GetByYearAsync(request.Year, branchId, ct);
        var dtos = items.Select(x => x.ToResponse(_ids)).ToList();
        return Result.Success<IReadOnlyList<PublicHolidayResponse>>(dtos);
    }
}
