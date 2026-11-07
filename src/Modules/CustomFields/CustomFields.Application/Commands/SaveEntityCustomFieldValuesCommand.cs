using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Full-replace save of one owner record's custom-field values. A key present in
/// Values sets that definition's scalar; a key absent clears it. An unrecognized
/// key is rejected. Values carries boxed scalars: raw CLR primitives when
/// constructed directly (tests, in-process callers) or System.Text.Json.JsonElement
/// when bound from an HTTP request body -- the handler unwraps either.
/// </summary>
public sealed record SaveEntityCustomFieldValuesCommand(
    string EntityTypeKey,
    string OwnerId,
    IReadOnlyDictionary<string, object?> Values
) : ICommand, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
