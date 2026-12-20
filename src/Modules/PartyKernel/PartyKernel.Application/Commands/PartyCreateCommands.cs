using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>Atomically create a Party and Organization profile.</summary>
public sealed record CreateOrganizationCommand(
    string LegalName,
    string? DisplayName,
    string? IdempotencyKey = null,
    Guid? LinkedAdminId = null,
    Guid? LinkedCustomerAccountId = null,
    string? TaxId = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyOrganizations:"];

    // This command is dispatched by the typed /Parties/organizations action whose explicit
    // ResourceAttribute is "party-organizations" (the legacy child controller uses a different
    // inferred resource key).
    public string RestrictableResource => "party-organizations";

    public string? KeyHash =>
        string.IsNullOrWhiteSpace(IdempotencyKey) ? null : Hash(IdempotencyKey);

    public string RequestHash =>
        Hash(
            JsonSerializer.Serialize(
                new
                {
                    LegalName,
                    DisplayName,
                    LinkedAdminId,
                    LinkedCustomerAccountId,
                    TaxId = string.IsNullOrWhiteSpace(TaxId) ? null : TaxId.Trim(),
                }
            )
        );

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
