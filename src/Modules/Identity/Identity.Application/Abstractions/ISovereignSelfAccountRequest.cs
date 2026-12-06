namespace Identity.Application.Abstractions;

/// <summary>
/// Marker interface for authenticated administrator self-account requests that operate
/// strictly on the caller's own sovereign account record (and associated home-tenant
/// credentials, sessions, notifications, preferences, and governance records) even when
/// operating under an active <c>X-Tenant-Context</c> tenant switch.
/// </summary>
/// <remarks>
/// Replaces namespace-based heuristics in
/// <see cref="Identity.Application.Behaviors.SovereignAccountSecurityBehavior{TRequest,TResponse}"/>.
/// Never apply this interface to general tenant administration commands or queries that target
/// other principals or arbitrary tenant records.
/// </remarks>
public interface ISovereignSelfAccountRequest;
