using Core.Application.Caching;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command — invalidates role cache
/// </summary>
public sealed record CreateRoleCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    int Priority = 0
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Roles:"];
}
