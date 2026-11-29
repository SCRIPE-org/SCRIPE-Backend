using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class StaffDocumentMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<StaffDocument, StaffDocumentResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public StaffDocumentMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not StaffDocument entity)
        {
            return null;
        }

        if (destinationType == typeof(StaffDocumentResponse))
        {
            return new StaffDocumentResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.DocumentType.ToString(),
                entity.Title,
                entity.DocumentMediaId,
                entity.FileName,
                entity.FileSize,
                entity.MimeType,
                entity.IssueDate,
                entity.ExpiryDate,
                entity.IsConfidential,
                entity.Notes,
                entity.IsExpired,
                entity.ExpiringSoon,
                entity.CreatedAt
            );
        }

        return null;
    }
}
