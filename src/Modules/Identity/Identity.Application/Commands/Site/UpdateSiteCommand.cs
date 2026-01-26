using Core.Application.Messaging;

namespace Identity.Application.Commands.Site;

/// <summary>
/// Update site command
/// </summary>
public sealed record UpdateSiteCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive
) : ICommand<bool>;
