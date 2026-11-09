using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;

namespace PartyKernel.Application.Mapping;

using Entity = PartyKernel.Domain.Entities.MergeCandidate;

/// <summary>
/// Explicit mapping rule for MergeCandidate entity DTOs.
/// </summary>
public sealed class MergeCandidateMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, MergeCandidateResponse>(),
        ObjectMappingPair.Create<Entity, MergeCandidateListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public MergeCandidateMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(MergeCandidateListResponse))
        {
            return new MergeCandidateListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PrimaryPartyId),
                _ids.Encrypt(entity.DuplicatePartyId),
                entity.Status.ToString(),
                entity.MatchScore,
                entity.Reason,
                entity.CreatedAt
            );
        }

        if (destinationType == typeof(MergeCandidateResponse))
        {
            return new MergeCandidateResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.PrimaryPartyId),
                _ids.Encrypt(entity.DuplicatePartyId),
                entity.Status.ToString(),
                entity.MatchScore,
                entity.Reason,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No MergeCandidate mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
