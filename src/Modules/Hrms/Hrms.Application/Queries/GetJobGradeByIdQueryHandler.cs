using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetJobGradeByIdQueryHandler
    : IRequestHandler<GetJobGradeByIdQuery, Result<JobGradeResponse>>
{
    private readonly IJobGradeRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetJobGradeByIdQueryHandler(
        IJobGradeRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<JobGradeResponse>> Handle(
        GetJobGradeByIdQuery request,
        CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid Job Grade ID.");
        }

        var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
        }

        return _mapper.Map<JobGradeResponse>(entity);
    }
}
