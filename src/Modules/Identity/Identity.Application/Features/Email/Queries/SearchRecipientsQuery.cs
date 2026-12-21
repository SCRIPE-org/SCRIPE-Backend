using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Features.Email.Queries;

namespace Identity.Application.Features.Email.Queries;

/// <summary>
/// Search admins by username for the email composer autocomplete.
/// Returns each administrator's encrypted ID, username, email, and type (Admin).
/// </summary>
/// <param name="Search">The username search term.</param>
public sealed record SearchRecipientsQuery(string Search)
    : IQuery<Result<IReadOnlyList<RecipientSearchResult>>>;
