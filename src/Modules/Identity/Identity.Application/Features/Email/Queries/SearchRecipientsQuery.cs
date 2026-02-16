using Core.Application.Common;
using Core.Application.Features.Email.Queries;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Features.Email.Queries;

/// <summary>
/// Search admins by username for the email composer autocomplete.
/// Returns: Id, Username, Email, Type (Admin/User)
/// </summary>
public sealed record SearchRecipientsQuery(string Search)
    : IQuery<IReadOnlyList<RecipientSearchResult>>;

public sealed class SearchRecipientsQueryHandler
    : IQueryHandler<SearchRecipientsQuery, IReadOnlyList<RecipientSearchResult>>
{
    private readonly IAdminRepository _adminRepo;

    public SearchRecipientsQueryHandler(IAdminRepository adminRepo)
    {
        _adminRepo = adminRepo;
    }

    public async Task<Result<IReadOnlyList<RecipientSearchResult>>> Handle(
        SearchRecipientsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<RecipientSearchResult>();

        var results = new List<RecipientSearchResult>();

        // Search admins by username
        var admins = await _adminRepo.SearchByUsernameAsync(request.Search, 10, ct);
        foreach (var admin in admins)
        {
            results.Add(
                new RecipientSearchResult(admin.Id.ToString(), admin.Username, admin.Email, "Admin")
            );
        }

        return results;
    }
}
