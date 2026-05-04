using Compliance.Domain.Enums;

namespace Compliance.Application.Commands.Consent;

public record RecordConsentCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    Guid PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod
) : ICommand;
