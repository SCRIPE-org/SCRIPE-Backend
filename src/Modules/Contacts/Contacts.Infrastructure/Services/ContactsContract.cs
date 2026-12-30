using System.Security.Cryptography;
using System.Text;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Sovereign implementation of IContactsContract in Contacts.Infrastructure.
/// Enforces Contacts master ownership for People, Contacts, and Relationships.
/// </summary>
public sealed partial class ContactsContract : IContactsContract
{
    private readonly IContactRepository _contacts;
    private readonly IPersonProfileRepository _people;
    private readonly IContactRelationshipRepository _relationships;
    private readonly IContactPointRepository _contactPoints;
    private readonly IPersonProfileCreateReceiptRepository _receipts;
    private readonly IContactsUnitOfWork _unitOfWork;

    public ContactsContract(
        IContactRepository contacts,
        IPersonProfileRepository people,
        IContactRelationshipRepository relationships,
        IContactPointRepository contactPoints,
        IPersonProfileCreateReceiptRepository receipts,
        IContactsUnitOfWork unitOfWork
    )
    {
        _contacts = contacts;
        _people = people;
        _relationships = relationships;
        _contactPoints = contactPoints;
        _receipts = receipts;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> GetOrCreatePersonContactAsync(
        Guid tenantId,
        string fullName,
        string? givenName,
        string? familyName,
        DateOnly? dateOfBirth,
        bool isMinor,
        string? phone = null,
        string? idempotencyKey = null,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "A valid tenant context is required.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Error.Validation(ErrorCodes.Required, "Full name is required.");
        }

        var normalizedName = fullName.Trim();
        var keyHash = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey.Trim())));

        // 1. Idempotency receipt check (durable tenant-scoped deduplication)
        if (keyHash != null)
        {
            var existingReceipt = await _receipts.FindAsync(tenantId, keyHash, ct);
            if (existingReceipt != null)
            {
                return existingReceipt.ContactId;
            }
        }

        // 2. Search-before-create: search by phone contact point if provided
        if (!string.IsNullOrWhiteSpace(phone))
        {
            var normalizedPhone = phone.Trim();
            var (contactMatches, _) = await _contactPoints.GetPagedAsync(
                1,
                20,
                normalizedPhone,
                ct
            );
            var phoneMatch = contactMatches.FirstOrDefault(c =>
                c.TenantId == tenantId
                && c.Type == ContactPointType.Phone
                && string.Equals(c.Value, normalizedPhone, StringComparison.OrdinalIgnoreCase)
            );

            if (phoneMatch != null)
            {
                return phoneMatch.ContactId;
            }
        }

        // 3. Search-before-create: search for existing person by exact name and birth date within tenant
        var (existingPeople, _) = await _people.GetPagedAsync(1, 100, normalizedName, ct);
        var match = existingPeople.FirstOrDefault(p =>
            p.TenantId == tenantId
            && string.Equals(p.FullName, normalizedName, StringComparison.OrdinalIgnoreCase)
            && (
                !dateOfBirth.HasValue
                || (
                    p.DateOfBirth.HasValue
                    && DateOnly.FromDateTime(p.DateOfBirth.Value) == dateOfBirth.Value
                )
            )
        );

        if (match != null)
        {
            return match.ContactId;
        }

        // 4. Create canonical Contact, PersonProfile, and optional ContactPoint
        var contactId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = contactId,
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = normalizedName,
        };

        var person = new PersonProfile
        {
            TenantId = tenantId,
            ContactId = contactId,
            FullName = normalizedName,
            GivenName = string.IsNullOrWhiteSpace(givenName) ? null : givenName.Trim(),
            FamilyName = string.IsNullOrWhiteSpace(familyName) ? null : familyName.Trim(),
            DateOfBirth = dateOfBirth.HasValue
                ? DateTime.SpecifyKind(
                    dateOfBirth.Value.ToDateTime(TimeOnly.MinValue),
                    DateTimeKind.Utc
                )
                : null,
            IsMinor = isMinor,
        };

        await _contacts.AddAsync(contact, ct);
        await _people.AddAsync(person, ct);

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var contactPoint = new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = contactId,
                Type = ContactPointType.Phone,
                Value = phone.Trim(),
                IsPrimary = true,
            };
            await _contactPoints.AddAsync(contactPoint, ct);
        }

        string? requestHash = null;
        if (keyHash != null)
        {
            requestHash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes($"{tenantId}:{normalizedName}:{dateOfBirth}")
                )
            );
            await _receipts.AddAsync(
                new PersonProfileCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = keyHash,
                    RequestHash = requestHash,
                    ContactId = contactId,
                },
                ct
            );
        }

        ContactCreateSaveOutcome saveOutcome;
        try
        {
            saveOutcome = await _unitOfWork.SaveContactCreateChangesAsync(ct);
        }
        catch (Exception)
        {
            if (keyHash != null && !ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(tenantId, keyHash, CancellationToken.None);
                if (winner != null)
                {
                    return winner.ContactId;
                }
            }
            throw;
        }

        if (saveOutcome == ContactCreateSaveOutcome.QuotaChangedConcurrently)
        {
            if (keyHash != null)
            {
                var winner = await _receipts.FindAsync(tenantId, keyHash, ct);
                if (winner != null)
                {
                    return winner.RequestHash == requestHash
                        ? winner.ContactId
                        : Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            "Idempotency-Key was already used for a different request."
                        );
                }
            }

            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum contact profiles limit was reached by a concurrent create."
            );
        }

        return contactId;
    }
}
