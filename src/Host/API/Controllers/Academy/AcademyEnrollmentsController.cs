using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/enrollments")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyEnrollmentsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyEnrollmentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EnrollmentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnrollments(
        [FromQuery] Guid? offeringId = null,
        [FromQuery] Guid? athleteId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery] Guid? branchId = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetEnrollmentsQuery(offeringId, athleteId, status, billingStatus, branchId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEnrollmentById(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetEnrollmentByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-enrollments.create")]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateEnrollment([FromBody] CreateEnrollmentRequest request, CancellationToken ct = default)
    {
        var command = new CreateGovernedEnrollmentCommand(
            request.AthleteId,
            request.OfferingId,
            request.CatalogPriceId,
            request.PriceAmount,
            request.PriceCurrency ?? "SAR",
            request.PayerPartyId,
            request.TrialId,
            request.Notes,
            request.AgeOverrideJustification
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/finance-handoff")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> HandoffToFinance(
        Guid id,
        [FromBody] FinanceHandoffRequest? request = null,
        CancellationToken ct = default)
    {
        var command = new HandoffEnrollmentToFinanceCommand(
            id,
            request?.Notes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/activate")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateEnrollment(
        Guid id,
        [FromBody] ActivateEnrollmentRequest? request = null,
        CancellationToken ct = default)
    {
        var command = new ActivateEnrollmentCommand(
            id,
            request?.Notes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/withdraw")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WithdrawEnrollment(
        Guid id,
        [FromBody] WithdrawEnrollmentRequest? request = null,
        CancellationToken ct = default)
    {
        var command = new WithdrawEnrollmentCommand(
            id,
            request?.Reason
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record WithdrawEnrollmentRequest(
    string? Reason = null
);

public sealed record CreateEnrollmentRequest(
    Guid AthleteId,
    Guid OfferingId,
    Guid? CatalogPriceId = null,
    decimal? PriceAmount = null,
    string? PriceCurrency = null,
    Guid? PayerPartyId = null,
    Guid? TrialId = null,
    string? Notes = null,
    string? AgeOverrideJustification = null
);

public sealed record FinanceHandoffRequest(
    string? Notes
);

public sealed record ActivateEnrollmentRequest(
    string? Notes
);
