using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Features.Email.Queries;

namespace Identity.Application.Features.Email.Queries;

/// <summary>
/// Search admins by username for the email composer autocomplete.
/// Returns: Id (encrypted), Username, Email, Type (Admin/User)
/// </summary>
/// <param name="Search">The username search term.</param>
public sealed record SearchRecipientsQuery(string Search)
    : IQuery<Result<IReadOnlyList<RecipientSearchResult>>>;
