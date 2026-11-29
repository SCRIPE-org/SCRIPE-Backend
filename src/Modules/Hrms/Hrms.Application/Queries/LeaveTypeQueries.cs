using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetLeaveTypesQuery(bool? IsActiveOnly = null) : IQuery<Result<IReadOnlyList<LeaveTypeListResponse>>>;

public sealed class GetLeaveTypesQueryHandler : IRequestHandler<GetLeaveTypesQuery, Result<IReadOnlyList<LeaveTypeListResponse>>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly AstraFlow.Mapper.IMapper _mapper;

    public GetLeaveTypesQueryHandler(ILeaveTypeRepository repository, AstraFlow.Mapper.IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<IReadOnlyList<LeaveTypeListResponse>>> Handle(GetLeaveTypesQuery request, CancellationToken ct)
    {
        var items = await _repository.GetAllAsync(request.IsActiveOnly, ct);
        var dtos = items.Select(x => _mapper.Map<LeaveTypeListResponse>(x)!).ToList();
        return Result.Success<IReadOnlyList<LeaveTypeListResponse>>(dtos);
    }
}

public sealed record GetLeaveTypeByIdQuery(string Id) : IQuery<Result<LeaveTypeResponse>>;

public sealed class GetLeaveTypeByIdQueryHandler : IRequestHandler<GetLeaveTypeByIdQuery, Result<LeaveTypeResponse>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly AstraFlow.Mapper.IMapper _mapper;

    public GetLeaveTypeByIdQueryHandler(
        ILeaveTypeRepository repository,
        IIdEncryptionService idEncryption,
        AstraFlow.Mapper.IMapper mapper)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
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

        return Result.Success(_mapper.Map<LeaveTypeResponse>(entity)!);
    }
}
