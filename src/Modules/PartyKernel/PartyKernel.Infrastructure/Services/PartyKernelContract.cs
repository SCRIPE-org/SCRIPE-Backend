using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Sovereign implementation of IPartyKernelContract in PartyKernel.Infrastructure.
/// Enforces PartyKernel master ownership for People, Parties, and Relationships.
/// </summary>
public sealed partial class PartyKernelContract : IPartyKernelContract
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyRelationshipRepository _relationships;
    private readonly IContactPointRepository _contactPoints;
    private readonly IPartyPersonCreateReceiptRepository _receipts;
    private readonly IPartyKernelUnitOfWork _unitOfWork;

    public PartyKernelContract(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyRelationshipRepository relationships,
        IContactPointRepository contactPoints,
        IPartyPersonCreateReceiptRepository receipts,
        IPartyKernelUnitOfWork unitOfWork
    )
    {
        _parties = parties;
        _people = people;
        _relationships = relationships;
        _contactPoints = contactPoints;
        _receipts = receipts;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> GetOrCreatePersonPartyAsync(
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
                return existingReceipt.PartyId;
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
                return phoneMatch.PartyId;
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
            return match.PartyId;
        }

        // 4. Create canonical Party, PartyPerson, and optional ContactPoint
        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = normalizedName,
        };

        var person = new PartyPerson
        {
            TenantId = tenantId,
            PartyId = partyId,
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

        await _parties.AddAsync(party, ct);
        await _people.AddAsync(person, ct);

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var contactPoint = new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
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
                new PartyPersonCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = keyHash,
                    RequestHash = requestHash,
                    PartyId = partyId,
                },
                ct
            );
        }

        PartyCreateSaveOutcome saveOutcome;
        try
        {
            saveOutcome = await _unitOfWork.SavePartyCreateChangesAsync(ct);
        }
        catch (Exception)
        {
            if (keyHash != null && !ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(tenantId, keyHash, CancellationToken.None);
                if (winner != null)
                {
                    return winner.PartyId;
                }
            }
            throw;
        }

        if (saveOutcome == PartyCreateSaveOutcome.QuotaChangedConcurrently)
        {
            if (keyHash != null)
            {
                var winner = await _receipts.FindAsync(tenantId, keyHash, ct);
                if (winner != null)
                {
                    return winner.RequestHash == requestHash
                        ? winner.PartyId
                        : Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            "Idempotency-Key was already used for a different request."
                        );
                }
            }

            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum party profiles limit was reached by a concurrent create."
            );
        }

        return partyId;
    }
}
