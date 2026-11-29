using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// List the visibility rules configured on one custom field — Wave 5 row 5.3, the administration
/// surface. Deliberately NOT <c>ICacheable</c>: rule edits must take effect on the next read, and the
/// sibling <c>GetCustomFieldByIdQuery</c> already demonstrates the cost of caching definition metadata
/// (a ten-minute window in which an edit appears not to have happened).
/// </summary>
public sealed record GetFieldVisibilityRulesQuery(string CustomFieldId)
    : IQuery<Result<IReadOnlyList<FieldVisibilityRuleAdminResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
}
