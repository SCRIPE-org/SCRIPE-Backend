using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Queries.Settings;

/// <summary>
/// Resolves tenant CRM assignees (operational users, customer accounts and teams)
/// with encrypted wire IDs and field-level restriction enforcement.
/// </summary>
public sealed class LookupCrmAssigneesQueryHandler
    : IRequestHandler<LookupCrmAssigneesQuery, Result<IReadOnlyList<CrmAssigneeLookupItemDto>>>
{
    private const int MaxResults = 50;
    private const int MaxSearchLength = 100;

    private static readonly string[] AllowedPermissions =
    [
        "crm.overview.read",
        "crm.records.assign",
        "crm.activities.followup",
        "crm.leads.read",
        "crm.opportunities.read",
        "crm.activities.read",
        "crm.accounts.read",
        "crm.contacts.read",
    ];

    private readonly ICrmTenantUserLookupReader _userLookupReader;
    private readonly ICrmTenantTeamLookupReader _teamLookupReader;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public LookupCrmAssigneesQueryHandler(
        ICrmTenantUserLookupReader userLookupReader,
        ICrmTenantTeamLookupReader teamLookupReader,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver
    )
    {
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<IReadOnlyList<CrmAssigneeLookupItemDto>>> Handle(
        LookupCrmAssigneesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!_currentUser.IsAuthenticated || !tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "Unauthorized",
                "Valid tenant authentication context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedUser
            && !AllowedPermissions.Any(p => _currentUser.HasPermission(p))
        )
        {
            return Error.Forbidden(
                "Forbidden",
                "You do not have permission to lookup CRM assignees."
            );
        }

        var normalizedKind = string.IsNullOrWhiteSpace(request.Kind)
            ? "all"
            : request.Kind.Trim().ToLowerInvariant();

        if (normalizedKind is not ("all" or "user" or "team"))
        {
            return Error.Validation(
                "CRM_INVALID_ASSIGNEE_KIND",
                "Assignee kind must be 'all', 'user', or 'team'."
            );
        }

        var trimmedSearch = string.IsNullOrWhiteSpace(request.Search)
            ? null
            : request.Search.Trim();
        if (trimmedSearch != null && trimmedSearch.Length > MaxSearchLength)
        {
            trimmedSearch = trimmedSearch[..MaxSearchLength];
        }

        var items = new List<CrmAssigneeLookupItemDto>();
        var includeUsers = normalizedKind is "all" or "user";
        var includeTeams = normalizedKind is "all" or "team";

        if (includeUsers)
        {
            // The reader searches both account types before paging and returns a shared display
            // name. Apply both policies before matching, including the username fallback.
            var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            restricted.UnionWith(
                await _restrictedFieldsResolver.GetRestrictedFieldsAsync("users", ct) ?? []
            );
            restricted.UnionWith(
                await _restrictedFieldsResolver.GetRestrictedFieldsAsync("customer-accounts", ct)
                    ?? []
            );

            if (!restricted.Overlaps(["firstName", "lastName", "username"]))
            {
                var emailMasked = restricted.Contains("email");
                var userLimit = includeTeams ? MaxResults / 2 : MaxResults;
                var userCandidates = await _userLookupReader.SearchActiveUsersAsync(
                    tenantId.Value,
                    trimmedSearch,
                    userLimit,
                    includeEmailInSearch: !emailMasked,
                    ct
                );

                foreach (var candidate in userCandidates)
                {
                    var subtitleParts = new List<string>(2);
                    if (!string.IsNullOrWhiteSpace(candidate.PrimaryRoleOrDepartment))
                    {
                        subtitleParts.Add(candidate.PrimaryRoleOrDepartment);
                    }

                    if (!emailMasked && !string.IsNullOrWhiteSpace(candidate.Email))
                    {
                        subtitleParts.Add(candidate.Email);
                    }

                    items.Add(
                        new CrmAssigneeLookupItemDto(
                            Id: _idEncryption.Encrypt(candidate.Id),
                            Kind: "user",
                            DisplayName: candidate.DisplayName,
                            Subtitle: subtitleParts.Count > 0
                                ? string.Join(" · ", subtitleParts)
                                : null
                        )
                    );
                }
            }
        }

        if (includeTeams)
        {
            var restrictedTeamFields =
                await _restrictedFieldsResolver.GetRestrictedFieldsAsync("teams", ct)
                ?? new HashSet<string>();

            if (!ContainsIgnoreCase(restrictedTeamFields, "name"))
            {
                var remainingCapacity = Math.Max(1, MaxResults - items.Count);
                var teamCandidates = await _teamLookupReader.SearchActiveTeamsAsync(
                    tenantId.Value,
                    trimmedSearch,
                    remainingCapacity,
                    ct
                );

                foreach (var candidate in teamCandidates)
                {
                    items.Add(
                        new CrmAssigneeLookupItemDto(
                            Id: _idEncryption.Encrypt(candidate.Id),
                            Kind: "team",
                            DisplayName: candidate.DisplayName,
                            Subtitle: !string.IsNullOrWhiteSpace(candidate.PrimaryRoleOrDepartment)
                                ? candidate.PrimaryRoleOrDepartment
                                : "Team"
                        )
                    );
                }
            }
        }

        return Result.Success<IReadOnlyList<CrmAssigneeLookupItemDto>>(
            items.Take(MaxResults).ToList()
        );
    }

    private static bool ContainsIgnoreCase(IReadOnlySet<string> set, string value)
    {
        if (set.Count == 0)
        {
            return false;
        }

        foreach (var item in set)
        {
            if (string.Equals(item, value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
