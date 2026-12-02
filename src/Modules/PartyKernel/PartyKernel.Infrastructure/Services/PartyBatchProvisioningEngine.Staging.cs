using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.DataExchange;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Per-item deduplication, quota reservation, and entity staging for <see cref="PartyBatchProvisioningEngine"/>.
/// </summary>
internal static partial class PartyBatchProvisioningEngine
{
    private static void StageOrResolveItem(
        PartyKernelDbContext dbContext,
        ICurrentUser currentUser,
        Guid tenantId,
        Guid? actorId,
        DateTime utcNow,
        BatchPartyEnsureRequestItem item,
        PartyTenantUsage? usage,
        int maxParties,
        Dictionary<string, Guid> existingPeopleByName,
        Dictionary<string, Guid> existingOrgsByName,
        Dictionary<string, Guid> existingPartyByContact,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByParty,
        List<PartyBatchQuotaReservationHelper.StagedBatchParty> stagedRows,
        Dictionary<int, BatchPartyEnsureResultItem> results
    )
    {
        var cleanName = item.LegalNameEn.Trim();
        var normEmail = PartyDataExchangeHelpers.NormalizeContactValue(
            ContactPointType.Email,
            item.PrimaryEmail
        );
        var normPhone = PartyDataExchangeHelpers.NormalizeContactValue(
            ContactPointType.Phone,
            item.PrimaryPhone
        );
        var isPerson = item.Kind.Equals("Person", StringComparison.OrdinalIgnoreCase);

        Guid? matchedPartyId = null;
        if (normEmail is not null && existingPartyByContact.TryGetValue(normEmail, out var byEmail))
            matchedPartyId = byEmail;
        else if (
            normPhone is not null
            && existingPartyByContact.TryGetValue(normPhone, out var byPhone)
        )
            matchedPartyId = byPhone;
        else if (isPerson && existingPeopleByName.TryGetValue(cleanName, out var byPersonName))
            matchedPartyId = byPersonName;
        else if (!isPerson && existingOrgsByName.TryGetValue(cleanName, out var byOrgName))
            matchedPartyId = byOrgName;

        var wasCreated = false;
        Guid partyId;
        Party? stagedParty = null;
        PartyPerson? stagedPerson = null;
        PartyOrganization? stagedOrg = null;
        var stagedContacts = new List<ContactPoint>();

        if (matchedPartyId.HasValue)
        {
            partyId = matchedPartyId.Value;
        }
        else
        {
            if (!PartyProvisioningPermissionPolicy.CanProvisionParty(currentUser, isPerson))
            {
                results[item.RowNumber] = new BatchPartyEnsureResultItem(
                    item.RowNumber,
                    Guid.Empty,
                    false,
                    "PARTY_FORBIDDEN",
                    "Caller is not authorized to create Party records."
                );
                return;
            }
            if (usage is not null && !usage.TryReserve(maxParties))
            {
                results[item.RowNumber] = new BatchPartyEnsureResultItem(
                    item.RowNumber,
                    Guid.Empty,
                    false,
                    "PARTY_QUOTA_EXCEEDED",
                    $"Maximum party profiles limit reached ({maxParties})."
                );
                return;
            }

            partyId = DeterministicGuid.CreateV5(
                DeterministicGuid.DataExchangeNamespace,
                $"{tenantId}:{item.Kind}:{item.ReceiptCorrelationKey}:{item.RowNumber}"
            );
            wasCreated = true;

            stagedParty = new Party
            {
                Id = partyId,
                TenantId = tenantId,
                Type = isPerson ? PartyType.Person : PartyType.Organization,
                DisplayName = cleanName,
                CreatedAt = utcNow,
                CreatedBy = actorId,
            };
            dbContext.Parties.Add(stagedParty);

            if (isPerson)
            {
                stagedPerson = new PartyPerson
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
                    FullName = cleanName,
                    GivenName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = actorId,
                };
                dbContext.PartyPeople.Add(stagedPerson);
                existingPeopleByName.TryAdd(cleanName, partyId);
            }
            else
            {
                stagedOrg = new PartyOrganization
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PartyId = partyId,
                    LegalName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = actorId,
                };
                dbContext.PartyOrganizations.Add(stagedOrg);
                existingOrgsByName.TryAdd(cleanName, partyId);
            }
        }

        if (
            normEmail is not null
            && (
                !existingPartyByContact.TryGetValue(normEmail, out var emailOwnerId)
                || emailOwnerId == partyId
            )
        )
        {
            var addedCp = PartyContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext,
                partyId,
                tenantId,
                ContactPointType.Email,
                normEmail,
                true,
                actorId,
                utcNow,
                trackedContactsByParty
            );
            if (addedCp is not null)
                stagedContacts.Add(addedCp);
            existingPartyByContact[normEmail] = partyId;
        }

        if (
            normPhone is not null
            && (
                !existingPartyByContact.TryGetValue(normPhone, out var phoneOwnerId)
                || phoneOwnerId == partyId
            )
        )
        {
            var addedCp = PartyContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext,
                partyId,
                tenantId,
                ContactPointType.Phone,
                normPhone,
                true,
                actorId,
                utcNow,
                trackedContactsByParty
            );
            if (addedCp is not null)
                stagedContacts.Add(addedCp);
            existingPartyByContact[normPhone] = partyId;
        }

        if (stagedParty is not null)
        {
            stagedRows.Add(
                new PartyBatchQuotaReservationHelper.StagedBatchParty(
                    item.RowNumber,
                    stagedParty,
                    stagedPerson,
                    stagedOrg,
                    stagedContacts
                )
            );
        }

        results[item.RowNumber] = new BatchPartyEnsureResultItem(
            item.RowNumber,
            partyId,
            wasCreated
        );
    }
}
