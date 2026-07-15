using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new qualification
/// </summary>
public sealed record CreateQualificationCommand(
string StaffMemberId,
string Title,
string? Institution,
DateTime? AwardedOn
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];
}

/// <summary>
/// Update an existing qualification
/// </summary>
public sealed record UpdateQualificationCommand(
    string Id,
    string StaffMemberId,
    string Title,
    string? Institution,
    DateTime? AwardedOn
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];
}

/// <summary>
/// Delete a qualification (soft delete)
/// </summary>
public sealed record DeleteQualificationCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];
}
