using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>Handler for GetAvailabilityExceptionsQuery.</summary>
public sealed class GetAvailabilityExceptionsQueryHandler
    : IRequestHandler<GetAvailabilityExceptionsQuery, Result<PagedResult<AvailabilityExceptionListResponse>>>
{
    private readonly IAvailabilityExceptionRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetAvailabilityExceptionsQueryHandler(
        IAvailabilityExceptionRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<PagedResult<AvailabilityExceptionListResponse>>> Handle(
        GetAvailabilityExceptionsQuery request,
        CancellationToken ct)
    {
        Guid? resourceId = null;
        if (!string.IsNullOrWhiteSpace(request.ResourceId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.ResourceId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
            }
            resourceId = decrypted.Value;
        }

        var (items, totalCount) = await _repository.GetPagedAsync(request.Page, request.PageSize, resourceId, ct);

        var dtos = _mapper.Map<List<AvailabilityExceptionListResponse>>(items);
        return new PagedResult<AvailabilityExceptionListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
