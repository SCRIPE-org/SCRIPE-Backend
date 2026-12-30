using Academy.Application.Queries;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;

namespace API.Controllers;

/// <summary>
/// Non-production diagnostics endpoint to verify SCRIPE Academy development/testing readiness.
/// Fail-closed: Only accessible in Development or Testing environments to authorized security users.
/// Strictly returns encrypted identifiers and non-PII aggregate operational readiness summaries.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/users/uat")]
[BelongsToModule("Academy")]
[Resource("system.security")]
[PermissionRequired("system.security.manage")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyUatController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IHostEnvironment _environment;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyUatController(
        ISender mediator,
        IHostEnvironment environment,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _mediator = mediator;
        _environment = environment;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    private bool IsNonProdEnvironment() =>
        _environment.IsDevelopment()
        || _environment.EnvironmentName.Equals("Testing", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns aggregate provisioning and operational readiness state for the current tenant context.
    /// Zero cross-module DbContexts, zero IgnoreQueryFilters, and zero PII/secret disclosures.
    /// </summary>
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        if (!IsNonProdEnvironment())
        {
            return NotFound();
        }

        if (_currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return Ok(
                new { Environment = _environment.EnvironmentName, Status = "NO_TENANT_CONTEXT" }
            );
        }

        var overview = await _mediator.Send(new GetAcademyOverviewQuery(), ct);
        if (!overview.IsSuccess)
        {
            return this.ErrorResult(overview.Error);
        }

        return Ok(
            new
            {
                Environment = _environment.EnvironmentName,
                Status = overview.Value.IsConfigured ? "PROVISIONED" : "NOT_PROVISIONED",
                TenantId = AcademyWireMapping.EncryptReq(_idEncryption, tenantId),
                overview.Value.IsEnabled,
                overview.Value.SetupStatus,
                overview.Value.IsConfigured,
                overview.Value.ActiveProgramsCount,
                overview.Value.ActiveOfferingsCount,
                overview.Value.ActiveEnrollmentsCount,
                overview.Value.PendingTrialsCount,
            }
        );
    }

    /// <summary>
    /// Returns non-sensitive permission and feature readiness indicators without dumping permission lists or PII.
    /// </summary>
    [HttpGet("diagnostics")]
    public async Task<IActionResult> GetDiagnostics(CancellationToken ct)
    {
        if (!IsNonProdEnvironment())
        {
            return NotFound();
        }

        var overview = await _mediator.Send(new GetAcademyOverviewQuery(), ct);
        return overview.IsSuccess
            ? Ok(
                new
                {
                    Environment = _environment.EnvironmentName,
                    AcademyEnabled = overview.Value.IsEnabled,
                    overview.Value.SetupStatus,
                    ConfiguredFeaturesCount = overview.Value.ConfiguredFeatures.Count,
                    overview.Value.MaxAthletes,
                    overview.Value.MaxPrograms,
                    overview.Value.MaxTrainingGroups,
                }
            )
            : this.ErrorResult(overview.Error);
    }
}
