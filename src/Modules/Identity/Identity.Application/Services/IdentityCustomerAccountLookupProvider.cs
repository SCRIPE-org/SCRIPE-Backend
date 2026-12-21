using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Makes Identity users selectable from another module's picker — the provider behind Custom Fields'
/// <c>UserReference</c> value type.
///
/// Reads through <see cref="ICustomerAccountRepository.GetPagedAsync"/> and
/// <see cref="Core.Domain.Abstractions.IReadRepository{TEntity,TId}.GetByIdAsync"/>, the identical
/// calls the users list screen makes, so the picker and the screen agree on which rows exist.
/// Nothing here reaches around the repository, and nothing here checks permissions —
/// <see cref="IEntityLookupRegistry"/> has already required <c>customer-accounts.view</c> before dispatching.
///
/// <para>
/// ONLY <c>identity.customer-account</c> IS HANDLED HERE, and the three sibling keys
/// <see cref="IdentityEntityExistenceChecker"/> answers for are each left out for a specific reason,
/// not by oversight:
/// </para>
///
/// <list type="bullet">
///   <item><c>identity.admin</c> — handled separately by <see cref="IdentityAdminLookupProvider"/>.
///         It lives in its own class because <c>Admin.TenantId</c> is nullable
///         and a platform super admin has none, so the platform-row question is live there and vacuous
///         here: <c>User.TenantId</c> is a non-nullable <c>Guid</c>, every user row belongs to exactly
///         one tenant, and there is no such thing as a platform-owned user. That difference also runs
///         through the repositories — <c>IAdminRepository.GetPagedAsync</c> reads through
///         <c>AsNoTrackingIgnoreFilters()</c> and takes its tenancy entirely from its
///         <c>accessibleTenantIds</c> argument, where <see cref="ICustomerAccountRepository.GetPagedAsync"/> keeps
///         the ambient filter and treats that argument as a narrowing — so the two providers have
///         genuinely different things to say about their scope handling. Merging them would mean one
///         doc comment qualifying itself per key.</item>
///   <item><c>identity.theme</c> — a shared marketplace catalog row with no tenant scoping at all.
///         <see cref="IdentityEntityExistenceChecker"/> notes that global catalog visibility makes
///         it unsuitable as a multi-tenant reference target.</item>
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
///
/// <para>
/// THIS PROVIDER PUSHES THE SCOPE DOWN because
/// <see cref="ICustomerAccountRepository.GetPagedAsync"/> already takes an <c>accessibleTenantIds</c> list — the
/// same parameter <c>GetCustomerAccountsQueryHandler</c> fills from <c>IDataScopeService</c>. Passing
/// <see cref="EntityLookupScope.TenantIds"/> there costs nothing and buys an exact
/// <c>TotalCount</c>, because the tenant constraint lands in the same SQL that produced the page
/// rather than on the page afterwards. It cannot widen anything: that method does not call
/// <c>IgnoreQueryFilters</c>, so the ambient tenant filter still caps the result and an explicit list
/// can only narrow within it. The registry re-checks every row regardless — this is the accuracy half
/// of the contract. The registry rejects a contradictory out-of-scope page, while query-level scope
/// protects count and page boundaries.
/// </para>
/// </summary>
public sealed class IdentityCustomerAccountLookupProvider(
    ICustomerAccountRepository users,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    /// <summary>Entity type key handled by this lookup provider.</summary>
    public const string CustomerAccountKey = "identity.customer-account";

    /// <summary>Gets the entity type keys handled by this lookup provider.</summary>
    public IReadOnlyList<string> HandledKeys { get; } = [CustomerAccountKey];

    /// <summary>Gets whether scope filtering is pushed into search queries.</summary>
    public bool EnforcesScopeInSearchQuery => true;

    /// <summary>Gets whether field-level visibility is enforced during resolution.</summary>
    public bool EnforcesFieldVisibilityForResolution => true;

    /// <summary>Searches identity users visible within the supplied tenant lookup scope.</summary>
    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("customer-accounts", ct);
        if (restricted.Overlaps(CustomerAccountSearchOrProjectionFields))
        {
            // The repository predicate reads Email as well as the displayed name and username.
            // Any protected search/projection field therefore suppresses candidates and counts.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (
            !string.Equals(
                request.EntityTypeKey,
                CustomerAccountKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than
            // returning users under some other entity type's name.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // accessibleTenantIds comes from the scope the registry resolved for customer-accounts.view -- the same
        // value GetCustomerAccountsQueryHandler passes, so the picker and the users list screen now agree about
        // WHICH tenants' rows exist as well as about which rows do. Null (a platform principal) means
        // no tenant restriction, exactly as that handler's null does.
        //
        // isActive stays null on purpose -- a deactivated user is still a valid thing to have been
        // referenced by, and hiding them would make an existing reference unresolvable rather than
        // merely dormant. IsActive on the projection carries that state instead, which is what it is
        // for.
        IReadOnlyList<string>? emailSearchAliases = null;
        if (ContactSearchNormalizer.TryNormalizeEmail(request.Search, out var normalizedEmail))
        {
            emailSearchAliases = string.Equals(
                normalizedEmail.SearchKey,
                normalizedEmail.UnicodeSearchKey,
                StringComparison.OrdinalIgnoreCase
            )
                ? [normalizedEmail.SearchKey]
                : [normalizedEmail.SearchKey, normalizedEmail.UnicodeSearchKey];
        }

        var (items, totalCount) = await users.GetLookupPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            accessibleTenantIds: scope.TenantIds,
            ct,
            emailSearchAliases
        );

        var projected = items.Select(Project).ToList();

        return new PagedResult<EntityLookupRow>(
            projected,
            totalCount,
            request.Page,
            request.PageSize
        );
    }

    /// <summary>
    /// The by-id companion — see <c>HrmsStaffLookupProvider.ResolveAsync</c> for the shared reasoning.
    /// Same repository, same ambient filters, and the SAME <see cref="Project"/> method as the paged
    /// path, so the single-row projection cannot drift wider than the picker's.
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("customer-accounts", ct);
        if (restricted.Overlaps(CustomerAccountProjectionFields))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, CustomerAccountKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var user = await users.GetLookupByIdAsync(entityId, scope.TenantIds, ct);

        // The owning repository applies the same exact tenant set as paged search while restoring
        // the soft-delete predicate after bypassing the narrower ambient home-tenant filter.
        return user is null ? null : Project(user);
    }

    /// <summary>Resolves identity users by email or username natural keys within the tenant lookup scope.</summary>
    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        if (
            !string.Equals(entityTypeKey, CustomerAccountKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return result;
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("customer-accounts", ct);
        if (restricted.Overlaps(CustomerAccountSearchOrProjectionFields))
        {
            return result;
        }

        var cleanKeys = naturalKeys
            .Where(k =>
                !string.IsNullOrWhiteSpace(k)
                && !Core.Application.DataExchange.SpreadsheetValueNormalizer.LooksLikeRawGuid(k)
            )
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
        {
            return result;
        }

        var matches = await users.GetLookupByNaturalKeysAsync(cleanKeys, scope.TenantIds, ct);
        foreach (var key in cleanKeys)
        {
            var found = matches.FirstOrDefault(u =>
                (
                    u.Email is not null
                    && string.Equals(u.Email, key, StringComparison.OrdinalIgnoreCase)
                ) || string.Equals(u.Username, key, StringComparison.OrdinalIgnoreCase)
            );
            if (found is not null)
            {
                result[key] = Project(found);
            }
        }

        return result;
    }

    /// <summary>
    /// One projection, shared by both paths. IsActive is <c>user.IsActive</c>, inherited unchanged from
    /// <c>Entity&lt;TId&gt;</c> -- NOT derived from <c>LockoutEnd</c>. <c>User</c> does have the flag:
    /// <see cref="Identity.Application.Commands.CustomerAccount.SetCustomerAccountActiveCommandHandler"/> and
    /// <c>BulkUpdateCustomerAccountsStatusCommandHandler</c> are the admin-facing toggle for it, and
    /// <c>CustomerAccountListResponse.IsActive</c> renders the same property on the users list screen, so this is
    /// the one true reading of "still selectable but dormant" for this entity, not a stand-in for one
    /// that is missing.
    ///
    /// <para>
    /// <c>LockoutEnd</c> is deliberately excluded, for the identical reason
    /// <see cref="IdentityAdminLookupProvider"/> excludes it from <c>Admin</c>'s projection: it tracks a
    /// transient failed-login lockout (<see cref="Domain.Entities.User.RecordFailedAttempt"/>), not an
    /// admin decision, and no DTO renders it -- folding it in would let a picker publish "this account
    /// is currently being brute-forced" to anyone holding nothing more than <c>customer-accounts.view</c>, which is
    /// not needed in order to grey out a row.
    /// </para>
    /// </summary>
    private static EntityLookupRow Project(Domain.Entities.CustomerAccount user) =>
        new(
            new EntityLookupItem(
                user.Id,
                BuildDisplayName(user.FirstName, user.LastName, user.Username, user.Id),
                user.Username,
                IsActive: user.IsActive
            ),
            // Non-nullable on User, so this is never null and a user row can never be platform-owned.
            // Reported anyway rather than hardcoded to a constant, because what the registry checks is the
            // row's REAL owner against the caller's tenant list -- "not platform-owned" is a weaker claim
            // and would stop being true the moment this provider grew a second key.
            user.TenantId
        );

    private static readonly HashSet<string> CustomerAccountProjectionFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.CustomerAccount.FirstName),
        nameof(Domain.Entities.CustomerAccount.LastName),
        nameof(Domain.Entities.CustomerAccount.Username),
        nameof(Domain.Entities.CustomerAccount.IsActive),
    };

    private static readonly HashSet<string> CustomerAccountSearchOrProjectionFields = new(
        CustomerAccountProjectionFields,
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.CustomerAccount.Email),
    };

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
