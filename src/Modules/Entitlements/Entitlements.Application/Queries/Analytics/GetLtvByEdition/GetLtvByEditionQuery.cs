using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetLtvByEdition;

/// <summary>
/// Get LTV prediction by edition.
/// </summary>
public sealed record GetLtvByEditionQuery(
    Guid? TenantId
) : IQuery<Result<LtvAnalysisResponse>>;
