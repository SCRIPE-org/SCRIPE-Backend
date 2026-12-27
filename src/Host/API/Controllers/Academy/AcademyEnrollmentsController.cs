using Academy.Application.Commands;
using Academy.Application.Queries;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/enrollments")]
[BelongsToModule("Academy")]
[Resource("academy-enrollments")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyEnrollmentsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyEnrollmentsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EnrollmentWireResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnrollments(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? offeringId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? athleteId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? billingStatus = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetEnrollmentsQuery(offeringId, athleteId, status, billingStatus, branchId),
            ct
        );
        return result.IsSuccess
            ? Ok(
                result
                    .Value.Select(e => AcademyWireMapping.MapEnrollment(_idEncryption, e))
                    .ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("academy-enrollments.view")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEnrollmentById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetEnrollmentByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapEnrollment(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-enrollments.create")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateEnrollment(
        [FromBody] CreateEnrollmentRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.AthleteId,
                nameof(request.AthleteId),
                out var athleteId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.OfferingId,
                nameof(request.OfferingId),
                out var offeringId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.CatalogPriceId,
                nameof(request.CatalogPriceId),
                out var catalogPriceId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.PayerContactId,
                nameof(request.PayerContactId),
                out var payerContactId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.TrialId,
                nameof(request.TrialId),
                out var trialId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new CreateGovernedEnrollmentCommand(
            athleteId,
            offeringId,
            catalogPriceId,
            request.PriceAmount,
            request.PriceCurrency ?? string.Empty,
            payerContactId,
            trialId,
            request.Notes,
            request.AgeOverrideJustification,
            request.SettlementMode,
            request.ExternalSettlementReference
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapEnrollment(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/finance-handoff")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> HandoffToFinance(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] FinanceHandoffRequest? request = null,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request?.PayerContactId,
                nameof(request.PayerContactId),
                out var payerContactId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new HandoffEnrollmentToFinanceCommand(id, request?.Notes, payerContactId);

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapEnrollment(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/activate")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateEnrollment(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] ActivateEnrollmentRequest? request = null,
        CancellationToken ct = default
    )
    {
        var command = new ActivateEnrollmentCommand(
            id,
            request?.Notes,
            request?.CommercialExceptionReason,
            request?.CommercialExceptionJustification
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapEnrollment(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/withdraw")]
    [PermissionRequired("academy-enrollments.cancel")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WithdrawEnrollment(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] WithdrawEnrollmentRequest? request = null,
        CancellationToken ct = default
    )
    {
        var command = new WithdrawEnrollmentCommand(id, request?.Reason);

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapEnrollment(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/confirm-external-settlement")]
    [PermissionRequired("academy-enrollments.update")]
    [ProducesResponseType(typeof(EnrollmentWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConfirmExternalSettlement(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] ConfirmEnrollmentExternalSettlementRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ConfirmEnrollmentExternalSettlementCommand(
            id,
            request.ExternalSettlementReference,
            request.Notes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapEnrollment(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }
}

public sealed record WithdrawEnrollmentRequest(string? Reason = null);

public sealed record CreateEnrollmentRequest(
    string AthleteId,
    string OfferingId,
    string? CatalogPriceId = null,
    decimal? PriceAmount = null,
    string? PriceCurrency = null,
    string? PayerContactId = null,
    string? TrialId = null,
    string? Notes = null,
    string? AgeOverrideJustification = null,
    CommercialSettlementMode? SettlementMode = null,
    string? ExternalSettlementReference = null
);

public sealed record FinanceHandoffRequest(string? PayerContactId = null, string? Notes = null);

public sealed record ConfirmEnrollmentExternalSettlementRequest(
    string ExternalSettlementReference,
    string? Notes = null
);

public sealed record ActivateEnrollmentRequest(
    string? Notes = null,
    string? CommercialExceptionReason = null,
    string? CommercialExceptionJustification = null
);
