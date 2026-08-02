using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes an active ScopeGrant by its ID.</summary>
public sealed record RevokeScopedAccessCommand(string GrantId) : ICommand;
