using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

public sealed record CreateJobDefinitionCommand(
    string Code,
    string Title,
    string? Description = null,
    bool IsActive = true
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobDefinitions:"];
}

public sealed record UpdateJobDefinitionCommand(
    string Id,
    string Code,
    string Title,
    string? Description = null,
    bool IsActive = true
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobDefinitions:"];
}

public sealed record DeleteJobDefinitionCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["JobDefinitions:"];
}
