using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

public sealed record CreatePersonCommand(
    string FullName,
    string? DisplayName,
    string? GivenName,
    string? MiddleNames,
    string? FamilyName,
    string? IdempotencyKey = null,
    Guid? LinkedUserId = null,
    Guid? LinkedCustomerAccountId = null,
    DateTime? DateOfBirth = null,
    bool IsMinor = false
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:", "PersonProfiles:"];
    public string RestrictableResource => "person-profiles";

    public string? KeyHash =>
        string.IsNullOrWhiteSpace(IdempotencyKey) ? null : Hash(IdempotencyKey);

    public string RequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    FullName,
                    DisplayName,
                    GivenName,
                    MiddleNames,
                    FamilyName,
                    LinkedUserId,
                    LinkedCustomerAccountId,
                    DateOfBirth,
                    IsMinor,
                }
            )
        );

    /// <summary>
    /// Exact pre-P03 receipt hash retaining the legacy anonymous property name
    /// (<c>LinkedAdminId</c>) so in-flight receipts written before cutover still replay safely
    /// without weakening payload-mismatch conflict detection.
    /// </summary>
    public string LegacyPreCutoverRequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    FullName,
                    DisplayName,
                    GivenName,
                    MiddleNames,
                    FamilyName,
                    LinkedAdminId = LinkedUserId,
                    LinkedCustomerAccountId,
                    DateOfBirth,
                    IsMinor,
                }
            )
        );

    public bool MatchesReceiptHash(string storedHash) =>
        FixedTimeEqualsHex(storedHash, RequestHash)
        || FixedTimeEqualsHex(storedHash, LegacyPreCutoverRequestHash);

    private static bool FixedTimeEqualsHex(string storedHash, string candidateHash) =>
        storedHash.Length == candidateHash.Length
        && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(storedHash),
            Encoding.UTF8.GetBytes(candidateHash)
        );

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
