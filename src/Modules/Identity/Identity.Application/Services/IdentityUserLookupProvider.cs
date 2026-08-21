using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Makes Identity users selectable from another module's picker — the provider behind Custom Fields'
/// <c>UserReference</c> value type.
///
/// Reads through <see cref="IUserRepository.GetPagedAsync"/> and
/// <see cref="Core.Domain.Abstractions.IReadRepository{TEntity,TId}.GetByIdAsync"/>, the identical
/// calls the users list screen makes, so the picker and the screen agree on which rows exist.
/// Nothing here reaches around the repository, and nothing here checks permissions —
/// <see cref="IEntityLookupRegistry"/> has already required <c>users.view</c> before dispatching.
///
/// <para>
/// ONLY <c>identity.user</c> IS HANDLED, and the three sibling keys
/// <see cref="IdentityEntityExistenceChecker"/> answers for are each excluded for a specific reason,
/// not by oversight:
/// </para>
///
/// <list type="bullet">
///   <item><c>identity.admin</c> — <c>Admin.TenantId</c> is NULLABLE, and a platform super admin has
///         none, so an admin row can sit outside every ambient tenant filter. Existence and lookup
///         for that key can therefore answer "this row exists" without ever answering "in your
///         tenant", which is precisely the property a reference target must have.
///         <c>User.TenantId</c>, by contrast, is a non-nullable <c>Guid</c> — every user row belongs
///         to exactly one tenant and is reachable only through that tenant's filter. That difference
///         is the whole basis for handling one key and not the other.</item>
///   <item><c>identity.theme</c> — a shared marketplace catalog row with no tenant scoping at all.
///         <see cref="IdentityEntityExistenceChecker"/>'s own comment already records that this makes
///         it unsuitable as a reference target, and names this exact wave as the moment that becomes
///         load-bearing. It does.</item>
///   <item><c>identity.user-group</c> — tenant-scoped and safe, but it is not a person, and nothing
///         asks to point at one yet. A provider that claimed a key it had no caller for would only
///         stop the registry reporting the dependency as genuinely unavailable.</item>
/// </list>
///
/// <para>
/// THE SECONDARY LINE IS THE USERNAME, not the email address. A picker has to let an operator tell
/// two people called Ahmed apart, and a username does that while being the same identifier the login
/// screen already shows back to its owner. An email address is contactable PII that a picker does not
/// need in order to work — the same trade <c>HrmsStaffLookupProvider</c> makes when it carries
/// JobTitle rather than Email.
/// </para>
/// </summary>
public sealed class IdentityUserLookupProvider(IUserRepository users) : IEntityLookupProvider
{
    public const string UserKey = "identity.user";

    public IReadOnlyList<string> HandledKeys { get; } = [UserKey];

    public async Task<PagedResult<EntityLookupItem>> SearchAsync(
        EntityLookupRequest request, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, UserKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than
            // returning users under some other entity type's name.
            return PagedResult<EntityLookupItem>.Empty(request.Page, request.PageSize);
        }

        // accessibleTenantIds is left null deliberately, exactly as the module's own list handler
        // leaves it for a tenant-scoped caller: the ambient tenant filter on the DbSet is what
        // restricts rows, and naming tenants here would either duplicate that or let this seam widen
        // it. isActive is left null too -- a deactivated user is still a valid thing to have been
        // referenced by, and hiding them would make an existing reference unresolvable rather than
        // merely dormant. IsActive below carries that state instead, which is what it is for.
        var (items, totalCount) = await users.GetPagedAsync(
            request.Page, request.PageSize, request.Search, isActive: null, accessibleTenantIds: null, ct);

        var projected = items
            .Select(Project)
            .ToList();

        return new PagedResult<EntityLookupItem>(projected, totalCount, request.Page, request.PageSize);
    }

    /// <summary>
    /// The by-id companion — see <c>HrmsStaffLookupProvider.ResolveAsync</c> for the shared reasoning.
    /// Same repository, same ambient filters, and the SAME <see cref="Project"/> method as the paged
    /// path, so the single-row projection cannot drift wider than the picker's.
    /// </summary>
    public async Task<EntityLookupItem?> ResolveAsync(
        string entityTypeKey, Guid entityId, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, UserKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var user = await users.GetByIdAsync(entityId, ct);

        // Null covers deleted, soft-deleted, and another tenant's row indistinguishably, which is
        // what IEntityLookupRegistry.ResolveAsync's contract requires.
        return user is null ? null : Project(user);
    }

    /// <summary>
    /// One projection, shared by both paths. IsActive is derived from the account being unlocked
    /// rather than from a dedicated flag, because <c>User</c> has none: a user whose
    /// <c>LockoutEnd</c> is in the future cannot log in, which is the closest true reading of
    /// "still selectable but dormant" this entity supports. Soft-deleted rows never reach here.
    /// </summary>
    private static EntityLookupItem Project(Domain.Entities.User user) => new(
        user.Id,
        BuildDisplayName(user.FirstName, user.LastName, user.Username, user.Id),
        user.Username,
        IsActive: user.LockoutEnd is null || user.LockoutEnd <= DateTime.UtcNow);

    /// <summary>
    /// Never returns blank. Falls back through username before the id, unlike the staff/party
    /// providers which go straight to the id — a user always HAS a username (it is non-nullable and
    /// is what they log in with), so it is a strictly better last resort than a raw Guid, and reaching
    /// the id at all would mean the row is malformed.
    /// </summary>
    private static string BuildDisplayName(string? first, string? last, string? username, Guid id)
    {
        var name = $"{first} {last}".Trim();
        if (name.Length > 0)
        {
            return name;
        }

        return string.IsNullOrWhiteSpace(username) ? id.ToString() : username;
    }
}
