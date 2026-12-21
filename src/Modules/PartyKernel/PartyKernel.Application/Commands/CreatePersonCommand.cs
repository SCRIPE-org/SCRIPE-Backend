using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

public sealed record CreatePersonCommand(
    string FullName,
    string? DisplayName,
    string? GivenName,
    string? MiddleNames,
    string? FamilyName,
    string? IdempotencyKey = null,
    Guid? LinkedAdminId = null,
    Guid? LinkedCustomerAccountId = null,
    DateTime? DateOfBirth = null,
    bool IsMinor = false
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyPeople:"];
    public string RestrictableResource => "party-people";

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
                    LinkedAdminId,
                    LinkedCustomerAccountId,
                    DateOfBirth,
                    IsMinor,
                }
            )
        );

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
