using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace PartyKernel.Application.Commands;

public sealed record CreatePersonCommand(
    string FullName,
    string? DisplayName,
    string? GivenName,
    string? MiddleNames,
    string? FamilyName,
    string IdempotencyKey) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyPeople:"];

    public string KeyHash => Hash(IdempotencyKey);

    public string RequestHash => Hash(JsonSerializer.Serialize(new
    {
        FullName,
        DisplayName,
        GivenName,
        MiddleNames,
        FamilyName
    }));

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
