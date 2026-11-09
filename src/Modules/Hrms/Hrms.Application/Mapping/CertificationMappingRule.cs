using AstraFlow.Mapper;
using Hrms.Application.DTOs;

namespace Hrms.Application.Mapping;

using Entity = Hrms.Domain.Entities.Certification;

/// <summary>
/// Explicit mapping rule for Certification entity DTOs.
/// </summary>
public sealed class CertificationMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, CertificationResponse>(),
        ObjectMappingPair.Create<Entity, CertificationListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public CertificationMappingRule(SecureIdMapper ids)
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

        if (destinationType == typeof(CertificationListResponse))
        {
            return new CertificationListResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.Name,
                entity.Issuer,
                entity.IssuedOn,
                entity.ExpiresOn
            );
        }

        if (destinationType == typeof(CertificationResponse))
        {
            return new CertificationResponse(
                _ids.Encrypt(entity.Id),
                entity.StaffMemberId,
                entity.Name,
                entity.Issuer,
                entity.IssuedOn,
                entity.ExpiresOn,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        throw new InvalidOperationException(
            $"No Certification mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
