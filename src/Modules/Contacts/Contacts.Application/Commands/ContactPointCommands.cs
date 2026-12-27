using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new contactPoint
/// </summary>
public sealed record CreateContactPointCommand(
    Guid ContactId,
    ContactPointType Type,
    string Value,
    bool IsPrimary,
    string? IdempotencyKey = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
    public string? KeyHash =>
        string.IsNullOrWhiteSpace(IdempotencyKey) ? null : Hash(IdempotencyKey);
    public string RequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    ContactId,
                    Type,
                    Value,
                    IsPrimary,
                }
            )
        );

    /// <summary>
    /// Exact pre-P03 receipt hash retaining the legacy anonymous property name
    /// (<c>ContactId</c>) so in-flight receipts written before cutover still replay safely
    /// without weakening payload-mismatch conflict detection.
    /// </summary>
    public string LegacyPreCutoverRequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    ContactId = ContactId,
                    Type,
                    Value,
                    IsPrimary,
                }
            )
        );

    public bool MatchesReceiptHash(string storedHash) =>
        FixedTimeEqualsHex(storedHash, RequestHash)
        || FixedTimeEqualsHex(storedHash, LegacyPreCutoverRequestHash);

    /// <summary>
    /// FLS write resource shared with the ContactPoints controller and permission seed. This is a
    /// full insert: all fields are persisted, including CLR-default values, so any configured
    /// restriction on this resource conservatively rejects the create.
    /// </summary>
    public string RestrictableResource => "contact-points";

    private static bool FixedTimeEqualsHex(string storedHash, string candidateHash) =>
        storedHash.Length == candidateHash.Length
        && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(storedHash),
            Encoding.UTF8.GetBytes(candidateHash)
        );

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>
/// Update an existing contactPoint
/// </summary>
public sealed record UpdateContactPointCommand(
    Guid Id,
    Guid ContactId,
    ContactPointType Type,
    string Value,
    bool IsPrimary
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];

    /// <summary>
    /// FLS write-path enforcement resource key shared with the ContactPoints permission seed.
    /// This is a full-replacement command: every supplied field is assigned, including CLR-default
    /// values, so any configured restriction on this resource must reject the whole update.
    /// </summary>
    public string RestrictableResource => "contact-points";
}

/// <summary>
/// Delete a contactPoint (soft delete)
/// </summary>
public sealed record DeleteContactPointCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
}
