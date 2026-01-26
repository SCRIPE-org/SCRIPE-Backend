using Core.Application.Messaging;

namespace Identity.Application.Commands.Site;

/// <summary>
/// Create site command
/// </summary>
public sealed record CreateSiteCommand(
    string Name,
    string Code,
    string? ParentSiteId,
    string? Description,
    string? Address
) : ICommand<string>;
