using Hrms.Application.Mapping;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetLeaveTypesQuery(bool? IsActiveOnly = null) : IQuery<Result<IReadOnlyList<LeaveTypeListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetLeaveTypesQueryHandler : IRequestHandler<GetLeaveTypesQuery, Result<IReadOnlyList<LeaveTypeListResponse>>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetLeaveTypesQueryHandler(ILeaveTypeRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<IReadOnlyList<LeaveTypeListResponse>>> Handle(GetLeaveTypesQuery request, CancellationToken ct)
    {
        var items = await _repository.GetAllAsync(request.IsActiveOnly, ct);
        var dtos = items.Select(x => x.ToListResponse(_ids)).ToList();
        return Result.Success<IReadOnlyList<LeaveTypeListResponse>>(dtos);
    }
}

public sealed record GetLeaveTypeByIdQuery(string Id) : IQuery<Result<LeaveTypeResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetLeaveTypeByIdQueryHandler : IRequestHandler<GetLeaveTypeByIdQuery, Result<LeaveTypeResponse>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public GetLeaveTypeByIdQueryHandler(
        ILeaveTypeRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
    }

    public async Task<Result<LeaveTypeResponse>> Handle(GetLeaveTypeByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (!id.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid leave type ID.");
        }

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null)
        {
            return Error.NotFound("LeaveTypeNotFound", "Leave type not found.");
        }

        return Result.Success(entity.ToResponse(_ids));
    }
}
