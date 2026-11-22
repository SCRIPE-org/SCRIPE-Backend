using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Email.Queries;
using Identity.Domain.Interfaces;

namespace Identity.Application.Features.Email.Queries;

/// <summary>
/// Handles <see cref="SearchRecipientsQuery"/> by searching admins by username for email composer autocomplete.
/// </summary>
public sealed class SearchRecipientsQueryHandler
    : IRequestHandler<SearchRecipientsQuery, Result<IReadOnlyList<RecipientSearchResult>>>
{
    private readonly IAdminRepository _adminRepo;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="SearchRecipientsQueryHandler"/>.
    /// </summary>
    public SearchRecipientsQueryHandler(
        IAdminRepository adminRepo,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepo = adminRepo;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Executes the recipient search query.
    /// </summary>
    public async Task<Result<IReadOnlyList<RecipientSearchResult>>> Handle(
        SearchRecipientsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<RecipientSearchResult>();

        var results = new List<RecipientSearchResult>();
        var admins = await _adminRepo.SearchByUsernameAsync(request.Search, 10, ct);
        foreach (var admin in admins)
        {
            results.Add(
                new RecipientSearchResult(
                    _idEncryption.Encrypt(admin.Id),
                    admin.Username,
                    admin.Email,
                    "Admin"
                )
            );
        }

        return results;
    }
}
