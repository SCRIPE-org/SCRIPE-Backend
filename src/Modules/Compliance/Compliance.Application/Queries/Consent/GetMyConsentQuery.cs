using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

public record GetMyConsentQuery(Guid SubjectId, SubjectType SubjectType, Guid TenantId)
    : IRequest<Result<List<ConsentStatusResponse>>>;
