using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

public sealed class StaffPersonalRecordMappingRule : IDeclaredObjectMappingRule
{
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<StaffPersonalRecord, StaffPersonalRecordResponse>()
    ];

    private readonly SecureIdMapper _ids;

    public StaffPersonalRecordMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair => pair.SourceType == sourceType && pair.DestinationType == destinationType);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        if (source is not StaffPersonalRecord entity)
        {
            return null;
        }

        if (destinationType == typeof(StaffPersonalRecordResponse))
        {
            return new StaffPersonalRecordResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.StaffMemberId),
                entity.DateOfBirth,
                entity.Gender,
                entity.Nationality,
                entity.MaritalStatus,
                entity.MilitaryStatus.ToString(),
                entity.NationalId,
                entity.SocialInsuranceNumber,
                entity.TaxId,
                entity.EmergencyContactName,
                entity.EmergencyContactRelationship,
                entity.EmergencyContactPhone,
                entity.DependentsCount,
                entity.BankName,
                entity.BankAccountNumber,
                entity.Iban,
                entity.SwiftCode,
                entity.MedicalFitnessStatus.ToString(),
                entity.MedicalCertificateExpiryDate,
                entity.MedicalRestrictions,
                entity.Notes,
                false,
                entity.CreatedAt,
                entity.ModifiedAt
            );
        }

        return null;
    }
}
