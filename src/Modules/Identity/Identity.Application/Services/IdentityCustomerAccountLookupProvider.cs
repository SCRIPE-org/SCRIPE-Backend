using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Supplies <c>identity.customer-account</c> rows for Custom Fields' <c>UserReference</c> picker.
/// <see cref="IEntityLookupRegistry"/> requires <c>customer-accounts.view</c> and supplies the
/// authorized tenant set. The repository applies that scope before counting and paging, including
/// any hierarchy tenants beyond the caller's home tenant. The registry rechecks each row's owner.
/// </summary>
/// <remarks>
/// <see cref="IdentityUserLookupProvider"/> handles users separately because platform users
/// can have no tenant. Customer accounts always belong to a tenant. Themes and groups are outside
/// this person selector. Displaying the username distinguishes namesakes without publishing email.
/// </remarks>
public sealed class IdentityCustomerAccountLookupProvider(
    ICustomerAccountRepository customerAccounts,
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

    /// <summary>Searches customer accounts visible within the supplied tenant lookup scope.</summary>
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
            // returning customer accounts under some other entity type's name.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // IDNA aliases broaden only the email predicate within the registry-authorized scope.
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

        var (items, totalCount) = await customerAccounts.GetLookupPagedAsync(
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

    /// <summary>Resolves one account using the same tenant scope and projection as search.</summary>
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

        var customerAccount = await customerAccounts.GetLookupByIdAsync(
            entityId,
            scope.TenantIds,
            ct
        );

        // The owning repository applies the same exact tenant set as paged search while restoring
        // the soft-delete predicate after bypassing the narrower ambient home-tenant filter.
        return customerAccount is null ? null : Project(customerAccount);
    }

    /// <summary>Resolves customer accounts by email or username natural keys within the tenant lookup scope.</summary>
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

        var matches = await customerAccounts.GetLookupByNaturalKeysAsync(
            cleanKeys,
            scope.TenantIds,
            ct
        );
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
    /// Retains inactive accounts so existing references can still resolve. Only the persisted
    /// activation flag is exposed. Temporary login lockouts remain private.
    /// </summary>
    private static EntityLookupRow Project(Domain.Entities.CustomerAccount customerAccount) =>
        new(
            new EntityLookupItem(
                customerAccount.Id,
                BuildDisplayName(
                    customerAccount.FirstName,
                    customerAccount.LastName,
                    customerAccount.Username,
                    customerAccount.Id
                ),
                customerAccount.Username,
                IsActive: customerAccount.IsActive
            ),
            // The registry needs the actual owner to validate the caller's scope.
            customerAccount.TenantId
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
    /// Never returns blank. Falls back through username before the id, unlike the staff/contact
    /// providers which go straight to the id — a customer account always has a username (it is non-nullable and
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
