using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes an active ScopeGrant by its ID.</summary>
/// <summary>
/// Represents the RevokeScopedAccessCommand type.
/// </summary>
public sealed record RevokeScopedAccessCommand(string GrantId) : ICommand;
