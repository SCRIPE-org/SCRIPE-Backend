using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>Atomically create a Contact and Organization profile.</summary>
public sealed record CreateOrganizationCommand(
    string LegalName,
    string? DisplayName,
    string? IdempotencyKey = null,
    Guid? LinkedUserId = null,
    Guid? LinkedCustomerAccountId = null,
    string? TaxId = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:", "OrganizationProfiles:"];

    // This command is dispatched by the typed /Contacts/organizations action whose explicit
    // ResourceAttribute is "organization-profiles" (the legacy child controller uses a different
    // inferred resource key).
    public string RestrictableResource => "organization-profiles";

    public string? KeyHash =>
        string.IsNullOrWhiteSpace(IdempotencyKey) ? null : Hash(IdempotencyKey);

    public string RequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    LegalName,
                    DisplayName,
                    LinkedUserId,
                    LinkedCustomerAccountId,
                    TaxId = string.IsNullOrWhiteSpace(TaxId) ? null : TaxId.Trim(),
                }
            )
        );

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
