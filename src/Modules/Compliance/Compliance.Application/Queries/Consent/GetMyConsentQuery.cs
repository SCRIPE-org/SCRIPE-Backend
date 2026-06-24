using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Query to fetch get my consent information.
/// </summary>
public sealed record GetMyConsentQuery(Guid SubjectId, SubjectType SubjectType, Guid TenantId)
    : IQuery<Result<List<ConsentStatusResponse>>>;
