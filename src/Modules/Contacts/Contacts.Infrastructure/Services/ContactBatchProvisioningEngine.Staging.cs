using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Per-item deduplication, quota reservation, and entity staging for <see cref="ContactBatchProvisioningEngine"/>.
/// </summary>
internal static partial class ContactBatchProvisioningEngine
{
    private static void StageOrResolveItem(
        ContactsDbContext dbContext,
        ICurrentUser currentUser,
        Guid tenantId,
        Guid? actorId,
        DateTime utcNow,
        BatchContactEnsureRequestItem item,
        ContactTenantUsage? usage,
        int maxParties,
        Dictionary<string, Guid> existingPeopleByName,
        Dictionary<string, Guid> existingOrgsByName,
        Dictionary<string, Guid> existingPartyByContact,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByParty,
        List<ContactBatchQuotaReservationHelper.StagedBatchContact> stagedRows,
        Dictionary<int, BatchContactEnsureResultItem> results
    )
    {
        var cleanName = item.LegalNameEn.Trim();
        var normEmail = ContactDataExchangeHelpers.NormalizeContactValue(
            ContactPointType.Email,
            item.PrimaryEmail
        );
        var normPhone = ContactDataExchangeHelpers.NormalizeContactValue(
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
        Guid contactId;
        Contact? stagedParty = null;
        PersonProfile? stagedPerson = null;
        OrganizationProfile? stagedOrg = null;
        var stagedContacts = new List<ContactPoint>();

        if (matchedPartyId.HasValue)
        {
            contactId = matchedPartyId.Value;
        }
        else
        {
            if (!ContactProvisioningPermissionPolicy.CanProvisionContact(currentUser, isPerson))
            {
                results[item.RowNumber] = new BatchContactEnsureResultItem(
                    item.RowNumber,
                    Guid.Empty,
                    false,
                    "PARTY_FORBIDDEN",
                    "Caller is not authorized to create Contact records."
                );
                return;
            }
            if (usage is not null && !usage.TryReserve(maxParties))
            {
                results[item.RowNumber] = new BatchContactEnsureResultItem(
                    item.RowNumber,
                    Guid.Empty,
                    false,
                    "PARTY_QUOTA_EXCEEDED",
                    $"Maximum party profiles limit reached ({maxParties})."
                );
                return;
            }

            contactId = DeterministicGuid.CreateV5(
                DeterministicGuid.DataExchangeNamespace,
                $"{tenantId}:{item.Kind}:{item.ReceiptCorrelationKey}:{item.RowNumber}"
            );
            wasCreated = true;

            stagedParty = new Contact
            {
                Id = contactId,
                TenantId = tenantId,
                Type = isPerson ? ContactType.Person : ContactType.Organization,
                DisplayName = cleanName,
                CreatedAt = utcNow,
                CreatedBy = actorId,
            };
            dbContext.Contacts.Add(stagedParty);

            if (isPerson)
            {
                stagedPerson = new PersonProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    FullName = cleanName,
                    GivenName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = actorId,
                };
                dbContext.PersonProfiles.Add(stagedPerson);
                existingPeopleByName.TryAdd(cleanName, contactId);
            }
            else
            {
                stagedOrg = new OrganizationProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ContactId = contactId,
                    LegalName = cleanName,
                    CreatedAt = utcNow,
                    CreatedBy = actorId,
                };
                dbContext.OrganizationProfiles.Add(stagedOrg);
                existingOrgsByName.TryAdd(cleanName, contactId);
            }
        }

        if (
            normEmail is not null
            && (
                !existingPartyByContact.TryGetValue(normEmail, out var emailOwnerId)
                || emailOwnerId == contactId
            )
        )
        {
            var addedCp = ContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext,
                contactId,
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
            existingPartyByContact[normEmail] = contactId;
        }

        if (
            normPhone is not null
            && (
                !existingPartyByContact.TryGetValue(normPhone, out var phoneOwnerId)
                || phoneOwnerId == contactId
            )
        )
        {
            var addedCp = ContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext,
                contactId,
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
            existingPartyByContact[normPhone] = contactId;
        }

        if (stagedParty is not null)
        {
            stagedRows.Add(
                new ContactBatchQuotaReservationHelper.StagedBatchContact(
                    item.RowNumber,
                    stagedParty,
                    stagedPerson,
                    stagedOrg,
                    stagedContacts
                )
            );
        }

        results[item.RowNumber] = new BatchContactEnsureResultItem(
            item.RowNumber,
            contactId,
            wasCreated
        );
    }
}
