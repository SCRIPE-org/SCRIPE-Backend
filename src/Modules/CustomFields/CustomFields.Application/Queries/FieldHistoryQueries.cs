using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// The change history of one custom-field definition (Wave 6 row 6.6).
///
/// <para>
/// Deliberately NOT <c>ICacheable</c>, unlike <c>GetCustomFieldByIdQuery</c>. Two reasons, and the
/// second is the load-bearing one: a history grows on every write, so a cached page goes stale
/// immediately; and this is an audit surface, where serving a stale answer to "has anything changed
/// since I last looked?" is the one failure mode that defeats the purpose.
/// </para>
/// </summary>
/// <param name="Id">The custom field's encrypted id.</param>
/// <param name="Page">1-based page number.</param>
/// <param name="PageSize">Entries per page; clamped by the handler.</param>
/// <summary>
/// Represents the GetFieldHistoryQuery type.
/// </summary>
public sealed record GetFieldHistoryQuery(string Id, int Page = 1, int PageSize = 25)
    : IQuery<Result<FieldHistoryResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
