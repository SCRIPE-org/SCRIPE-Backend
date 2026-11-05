using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Command to decrypt and reveal a sensitive or restricted custom field value.
/// Requires explicit <c>custom-fields.view-sensitive</c> permission and the entity's own view permission.
/// Writes an immutable audit security event log.
/// </summary>
public sealed record RevealCustomFieldValueCommand(
    string EntityTypeKey,
    string OwnerId,
    string FieldKey
) : ICommand<RevealCustomFieldValueResponse>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
}

/// <summary>
/// Response containing the unmasked, decrypted custom field value.
/// </summary>
public sealed record RevealCustomFieldValueResponse(
    object? Value
);
