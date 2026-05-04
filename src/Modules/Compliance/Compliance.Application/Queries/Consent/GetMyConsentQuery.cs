using Compliance.Application.DTOs;
using Compliance.Domain.Enums;

namespace Compliance.Application.Queries.Consent;

public record GetMyConsentQuery(Guid SubjectId, SubjectType SubjectType, Guid TenantId)
    : IQuery<List<ConsentStatusResponse>>;
