using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for admin to update their own profile (self-service).
/// Unlike UpdateAdminCommand, this uses Guid AdminId from JWT (not encrypted string)
/// and only allows updating personal info — NOT IsActive, Notes, or Roles.
/// </summary>
public sealed record UpdateMyProfileCommand(
    Guid AdminId,
    string? FirstName,
    string? LastName,
    string? PhoneNumber
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["MyProfile:"];
}
