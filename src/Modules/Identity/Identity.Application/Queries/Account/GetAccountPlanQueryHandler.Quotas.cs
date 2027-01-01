using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Live edition quota utilization resolution for <see cref="GetAccountPlanQueryHandler"/>.
/// </summary>
public sealed partial class GetAccountPlanQueryHandler
{
    private async Task<IReadOnlyList<AccountQuotaUtilizationDto>> BuildQuotasAsync(
        Guid userId,
        Guid? tenantId,
        bool isPlatformSovereign,
        TenantResourceUsageCounts usage,
        CancellationToken ct
    )
    {
        var source = isPlatformSovereign ? "platform" : "edition";
        IReadOnlyDictionary<string, QuotaStatusSnapshot>? batchedQuotas = null;
        if (
            !isPlatformSovereign
            && tenantId is Guid batchTid
            && batchTid != Guid.Empty
            && _quotaCounterService is not null
        )
        {
            batchedQuotas = await _quotaCounterService.GetQuotaStatusesByTenantAsync(
                batchTid,
                [
                    QuotaResourceTypes.User,
                    QuotaResourceTypes.CustomerAccount,
                    QuotaResourceTypes.Role,
                    QuotaResourceTypes.ApiKey,
                    QuotaResourceTypes.Reservation,
                    QuotaResourceTypes.CrmLead,
                ],
                ct
            );
        }

        async Task<(int Limit, int CounterUsed)> ResolveAsync(
            string quotaCode,
            string? resourceType
        )
        {
            if (isPlatformSovereign)
                return (-1, 0);

            if (tenantId is not Guid tid || tid == Guid.Empty)
                return (-1, 0);

            var limit = _featureChecker is not null
                ? await _featureChecker.GetLimitAsync(tid, quotaCode, ct)
                : -1;

            var counterUsed = 0;
            if (resourceType is not null && _quotaCounterService is not null)
            {
                var snapshot =
                    batchedQuotas is IDictionary<string, QuotaStatusSnapshot>
                        ? (
                            batchedQuotas.TryGetValue(resourceType, out var preloaded)
                                ? preloaded
                                : new QuotaStatusSnapshot(false, 0, 0, -1, int.MaxValue)
                        )
                        : await _quotaCounterService.GetQuotaStatusAsync(tid, resourceType, ct);
                if (snapshot is not null && snapshot.IsEnforced)
                {
                    counterUsed = snapshot.Used + snapshot.Reserved;
                    if (limit < 0 && snapshot.MaxLimit >= 0)
                        limit = snapshot.MaxLimit;
                }
            }

            return (limit, counterUsed);
        }

        AccountQuotaUtilizationDto CreateQuotaDto(
            string code,
            string displayName,
            int currentUsage,
            int limit,
            string unitLabel
        ) => new(code, displayName, currentUsage, limit, limit < 0, unitLabel, source);

        var (maxUsers, usersCounter) = await ResolveAsync(
            "Identity.Users.MaxPerTenant",
            QuotaResourceTypes.User
        );
        var (maxCustomerAccounts, customerAccountsCounter) = await ResolveAsync(
            "Identity.CustomerAccounts.MaxPerTenant",
            QuotaResourceTypes.CustomerAccount
        );
        var (maxRoles, rolesCounter) = await ResolveAsync(
            "Identity.Roles.MaxPerTenant",
            QuotaResourceTypes.Role
        );
        var (maxBranches, _) = await ResolveAsync("OrganizationCore.Branches.MaxPerTenant", null);

        var quotas = new List<AccountQuotaUtilizationDto>
        {
            CreateQuotaDto(
                "Identity.Users.MaxPerTenant",
                "Active Operational Seats",
                Math.Max(usage.ActiveUsersCount, usersCounter),
                maxUsers,
                "Seats"
            ),
            CreateQuotaDto(
                "Identity.CustomerAccounts.MaxPerTenant",
                "Customer Account Seats",
                customerAccountsCounter,
                maxCustomerAccounts,
                "Customer accounts"
            ),
            CreateQuotaDto(
                "Identity.Roles.MaxPerTenant",
                "Custom RBAC Governance Roles",
                Math.Max(usage.ActiveRolesCount, rolesCounter),
                maxRoles,
                "Roles"
            ),
            CreateQuotaDto(
                "OrganizationCore.Branches.MaxPerTenant",
                "Operational Branches & Campuses",
                usage.ActiveBranchesCount,
                maxBranches,
                "Branches"
            ),
        };

        var apiKeysEnabled =
            isPlatformSovereign
            || await AccountFeatureGateEvaluator.IsIntegrationsApiKeysEnabledAsync(
                _featureChecker,
                tenantId,
                ct
            );
        if (apiKeysEnabled)
        {
            AccountCredentialQuota? quota = null;
            if (isPlatformSovereign)
            {
                var pats = (await _sovereignRepository.GetPersonalAccessTokensAsync(userId, ct)) ?? [];
                var nowUtc = DateTime.UtcNow;
                var active = pats.Count(p =>
                    !p.IsDeleted && p.RevokedAtUtc is null && p.ExpiresAtUtc > nowUtc
                );
                quota = new AccountCredentialQuota(active, -1, null);
            }
            else if (tenantId is Guid tid)
            {
                quota = await AccountCredentialQuota.ReadAsync(
                    _currentUser,
                    tid,
                    _featureChecker,
                    _credentialUsage,
                    _quotaCounterService,
                    DateTime.UtcNow,
                    ct,
                    batchedQuotas
                );
            }

            if (quota is not null)
            {
                quotas.Add(
                    CreateQuotaDto(
                        ITenantCredentialLimitSource.FeatureName,
                        "API Keys & Personal Access Tokens",
                        quota.Active,
                        quota.Limit,
                        "Keys"
                    )
                );
            }
        }

        if (await IsModuleFeatureEnabledAsync(tenantId, isPlatformSovereign, "Venue.Enabled", ct))
        {
            var (maxFacilities, _) = await ResolveAsync("Venue.MaxFacilities", null);
            var (maxResources, _) = await ResolveAsync("Venue.MaxBookableResources", null);
            var (maxReservations, reservationsCounter) = await ResolveAsync(
                "Venue.MaxReservationsPerMonth",
                QuotaResourceTypes.Reservation
            );
            quotas.Add(
                CreateQuotaDto(
                    "Venue.MaxFacilities",
                    "Managed Venues & Facilities",
                    0,
                    maxFacilities,
                    "Facilities"
                )
            );
            quotas.Add(
                CreateQuotaDto(
                    "Venue.MaxBookableResources",
                    "Bookable Courts & Resources",
                    0,
                    maxResources,
                    "Resources"
                )
            );
            quotas.Add(
                CreateQuotaDto(
                    "Venue.MaxReservationsPerMonth",
                    "Monthly Facility Reservations",
                    reservationsCounter,
                    maxReservations,
                    "Bookings/Mo"
                )
            );
        }

        if (await IsModuleFeatureEnabledAsync(tenantId, isPlatformSovereign, "CRM.Enabled", ct))
        {
            var (maxPipelines, _) = await ResolveAsync("CRM.MaxPipelines", null);
            var (maxLeads, leadsCounter) = await ResolveAsync(
                "CRM.MaxLeads",
                QuotaResourceTypes.CrmLead
            );
            quotas.Add(
                CreateQuotaDto(
                    "CRM.MaxPipelines",
                    "Commercial Sales Pipelines",
                    0,
                    maxPipelines,
                    "Pipelines"
                )
            );
            quotas.Add(
                CreateQuotaDto(
                    "CRM.MaxLeads",
                    "Commercial CRM Leads",
                    leadsCounter,
                    maxLeads,
                    "Leads"
                )
            );
        }

        if (await IsModuleFeatureEnabledAsync(tenantId, isPlatformSovereign, "Academy.Enabled", ct))
        {
            var (maxAthletes, _) = await ResolveAsync("Academy.MaxAthletes", null);
            var (maxPrograms, _) = await ResolveAsync("Academy.MaxPrograms", null);
            var (maxTrainingGroups, _) = await ResolveAsync("Academy.MaxTrainingGroups", null);
            quotas.Add(
                CreateQuotaDto(
                    "Academy.MaxAthletes",
                    "Enrolled Academy Athletes",
                    0,
                    maxAthletes,
                    "Athletes"
                )
            );
            quotas.Add(
                CreateQuotaDto(
                    "Academy.MaxPrograms",
                    "Published & Draft Programs",
                    0,
                    maxPrograms,
                    "Programs"
                )
            );
            quotas.Add(
                CreateQuotaDto(
                    "Academy.MaxTrainingGroups",
                    "Active Training Groups",
                    0,
                    maxTrainingGroups,
                    "Groups"
                )
            );
        }

        return quotas;
    }
}
