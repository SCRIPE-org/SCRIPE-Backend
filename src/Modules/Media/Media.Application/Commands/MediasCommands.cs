using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Media.Application.Commands;

/// <summary>
/// Create a new medias
/// </summary>
public sealed record CreateMediasCommand(
string Name,
string? Description
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Update an existing medias
/// </summary>
public sealed record UpdateMediasCommand(
string Id,
string Name,
string? Description,
bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Delete a medias (soft delete)
/// </summary>
public sealed record DeleteMediasCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";
}
