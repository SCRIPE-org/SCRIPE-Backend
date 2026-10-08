using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

namespace Core.Application.Features.Email.Queries;

/// <summary>
/// Represents the GetSentEmailsQueryHandler type.
/// </summary>
public sealed class GetSentEmailsQueryHandler
    : IRequestHandler<GetSentEmailsQuery, Result<PagedResult<SentEmailResponse>>>
{
    private readonly ISentEmailLogRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public GetSentEmailsQueryHandler(
        ISentEmailLogRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<SentEmailResponse>>> Handle(
        GetSentEmailsQuery request,
        CancellationToken cancellationToken
    )
    {
        var (items, total) = await _repo.GetAllAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.Status,
            request.FromDate,
            request.ToDate,
            cancellationToken
        );

        var responses = items.Select(l => l.MapToResponse(_idEncryption)).ToList();

        return new PagedResult<SentEmailResponse>(responses, total, request.Page, request.PageSize);
    }
}
