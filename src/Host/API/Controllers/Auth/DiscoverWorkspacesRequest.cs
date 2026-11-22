namespace API.Controllers;

/// <summary>
/// Request to discover workspaces for a given email address.
/// </summary>
public sealed record DiscoverWorkspacesRequest(string Email);
