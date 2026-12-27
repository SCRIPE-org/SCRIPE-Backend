namespace Core.Application.Documents;

/// <summary>
/// Structured issuer or recipient identity/address block for transactional documents.
/// </summary>
public sealed record TransactionalContactBlock(
    string Name,
    string? LegalName = null,
    string? TaxRegistrationNumber = null,
    string? RegistrationNumber = null,
    string? AddressLine1 = null,
    string? AddressLine2 = null,
    string? City = null,
    string? Country = null,
    string? Email = null,
    string? Phone = null,
    string? ReferenceCode = null
);
