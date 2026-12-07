namespace Identity.Application.Abstractions;

/// <summary>
/// Marker interface for explicitly vetted pre-authentication and anonymous signup/recovery
/// requests that must execute under <see cref="Core.Domain.RowLevelSecurity.RlsElevationReason.PreAuthLookup"/>
/// because no tenant-scoped caller JWT exists yet.
/// </summary>
/// <remarks>
/// Never apply this interface to authenticated tenant CRUD or role-management commands.
/// Every implementing request must authenticate or authorize strictly via its own payload
/// credentials, opaque single-use token, cryptographic WebAuthn/SSO assertion, or signup ref.
/// </remarks>
public interface IPreAuthRlsRequest;
