using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new contactPoint
/// </summary>
public sealed record CreateContactPointCommand(
    Guid PartyId,
    ContactPointType Type,
    string Value,
    bool IsPrimary,
    string? IdempotencyKey = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
    public string? KeyHash =>
        string.IsNullOrWhiteSpace(IdempotencyKey) ? null : Hash(IdempotencyKey);
    public string RequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    PartyId,
                    Type,
                    Value,
                    IsPrimary,
                }
            )
        );

    /// <summary>
    /// FLS write resource shared with the ContactPoints controller and permission seed. This is a
    /// full insert: all fields are persisted, including CLR-default values, so any configured
    /// restriction on this resource conservatively rejects the create.
    /// </summary>
    public string RestrictableResource => "contact-points";

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>
/// Update an existing contactPoint
/// </summary>
public sealed record UpdateContactPointCommand(
    Guid Id,
    Guid PartyId,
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
    public string RequiredFeatureName => "PartyKernel.Enabled";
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
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["ContactPoints:"];
}
