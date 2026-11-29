using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

public sealed record CreateJobGradeCommand(
    string Code,
    string Label,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobGrades:"];
}

public sealed record UpdateJobGradeCommand(
    string Id,
    string Code,
    string Label,
    string? Description = null,
    int SortOrder = 0,
    bool IsActive = true
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobGrades:"];
}

public sealed record DeleteJobGradeCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobGrades:"];
}
