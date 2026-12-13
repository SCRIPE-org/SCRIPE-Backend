using AstraFlow.Mapper;
using Finance.Application.DTOs;
using Finance.Domain.Entities;

namespace Finance.Application.Mapping;

/// <summary>
/// Explicit mapping helpers for <see cref="JournalEntry"/> headers and lines.
/// </summary>
public sealed class JournalEntryMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<JournalEntry, JournalEntryListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public JournalEntryMappingRule(SecureIdMapper ids)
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
        if (source is not JournalEntry entity)
            return null;

        if (destinationType == typeof(JournalEntryListResponse))
            return ToListResponse(entity, string.Empty);

        throw new InvalidOperationException(
            $"No JournalEntry mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }

    internal JournalEntryListResponse ToListResponse(JournalEntry entity, string periodCode) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.LegalEntityId),
            _ids.Encrypt(entity.AccountingPeriodId),
            periodCode,
            entity.EntryNumber,
            entity.EntryDate,
            entity.Description,
            entity.CurrencyCode,
            entity.Reference,
            entity.SourceModule,
            entity.SourceReference,
            (int)entity.Status,
            entity.TotalDebit,
            entity.TotalCredit,
            entity.ApprovedAt,
            entity.PostedAt,
            entity.ReversalOfEntryId.HasValue ? _ids.Encrypt(entity.ReversalOfEntryId.Value) : null,
            entity.ReversedByEntryId.HasValue ? _ids.Encrypt(entity.ReversedByEntryId.Value) : null,
            entity.ReversalReason,
            entity.Version
        );

    internal JournalEntryResponse ToDetailResponse(
        JournalEntry entity,
        string periodCode,
        IReadOnlyList<JournalEntryLineResponse> lines
    ) =>
        new(
            _ids.Encrypt(entity.Id),
            _ids.Encrypt(entity.LegalEntityId),
            _ids.Encrypt(entity.AccountingPeriodId),
            periodCode,
            entity.EntryNumber,
            entity.EntryDate,
            entity.Description,
            entity.CurrencyCode,
            entity.Reference,
            entity.SourceModule,
            entity.SourceReference,
            (int)entity.Status,
            entity.TotalDebit,
            entity.TotalCredit,
            entity.ApprovedAt,
            entity.ApprovedBy.HasValue ? _ids.Encrypt(entity.ApprovedBy.Value) : null,
            entity.PostedAt,
            entity.PostedBy.HasValue ? _ids.Encrypt(entity.PostedBy.Value) : null,
            entity.ReversalOfEntryId.HasValue ? _ids.Encrypt(entity.ReversalOfEntryId.Value) : null,
            entity.ReversedByEntryId.HasValue ? _ids.Encrypt(entity.ReversedByEntryId.Value) : null,
            entity.ReversalReason,
            entity.CreatedAt,
            entity.ModifiedAt,
            entity.Version,
            lines
        );
}
