using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Email.Queries;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Features.Email.Queries;

/// <summary>
/// Search admins by username for the email composer autocomplete.
/// Returns: Id (encrypted), Username, Email, Type (Admin/User)
/// </summary>
public sealed record SearchRecipientsQuery(string Search)
    : IQuery<Result<IReadOnlyList<RecipientSearchResult>>>;

/// <summary>
/// Executes read operations to resolve the <see cref="SearchRecipients"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class SearchRecipientsQueryHandler
    : IRequestHandler<SearchRecipientsQuery, Result<IReadOnlyList<RecipientSearchResult>>>
{
    private readonly IAdminRepository _adminRepo;
    private readonly IIdEncryptionService _idEncryption;

    public SearchRecipientsQueryHandler(
        IAdminRepository adminRepo,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepo = adminRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<RecipientSearchResult>>> Handle(
        SearchRecipientsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<RecipientSearchResult>();

        var results = new List<RecipientSearchResult>();

        // Search admins by username — IDs are encrypted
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
