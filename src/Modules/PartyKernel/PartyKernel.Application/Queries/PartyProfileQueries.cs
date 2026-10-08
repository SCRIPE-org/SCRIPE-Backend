using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Queries;

/// <summary>Get a canonical Party identity with its safe typed profile projection.</summary>
public sealed record GetPartyProfileByIdQuery(string Id)
    : IQuery<Result<PartyProfileResponse>>, ICacheable
{
    public string CacheKey => $"Parties:Profile:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
