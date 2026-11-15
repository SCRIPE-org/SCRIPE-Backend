using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/athletes")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyAthletesController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyAthletesController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(IReadOnlyList<AthleteDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAthletes(
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? sportId = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAthletesQuery(branchId, sportId, search), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("guardians")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(IReadOnlyList<GuardianSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchGuardians([FromQuery] string? query = null, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new SearchGuardiansQuery(query), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Public verification endpoint for scanning an athlete's physical or digital QR card.
    /// Returns strictly non-PII identification details without exposing identity, medical, or contact details.
    /// Does NOT grant attendance, facility access, or session bypass.
    /// </summary>
    [HttpGet("card/{cardToken}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AthleteCardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteCard(string cardToken, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAthleteCardQuery(cardToken), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Generates QR code payload and image data URI for the authorized athlete card.
    /// </summary>
    [HttpGet("{id:guid}/qr")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(AthleteQrDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteQr(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAthleteQrQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(AthleteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteById(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAthleteByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("child")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterChildAthlete([FromBody] RegisterChildAthleteRequest request, CancellationToken ct = default)
    {
        var command = new RegisterChildAthleteCommand(
            request.PrimaryBranchId,
            request.FirstNameEn,
            request.LastNameEn,
            request.FirstNameAr,
            request.LastNameAr,
            request.DateOfBirth,
            request.Gender,
            request.NationalId,
            request.GuardianName,
            request.GuardianPhone,
            request.GuardianRelationship,
            request.EmergencyContactName,
            request.EmergencyContactPhone,
            request.MedicalClearanceSigned,
            request.MedicalNotes,
            request.GuardianConsentSigned,
            request.InitialSportId,
            request.InitialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("adult")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterAdultAthlete([FromBody] RegisterAdultAthleteRequest request, CancellationToken ct = default)
    {
        var command = new RegisterAdultAthleteCommand(
            request.PrimaryBranchId,
            request.FirstNameEn,
            request.LastNameEn,
            request.FirstNameAr,
            request.LastNameAr,
            request.DateOfBirth,
            request.Gender,
            request.NationalId,
            request.PhoneNumber,
            request.EmergencyContactName,
            request.EmergencyContactPhone,
            request.MedicalClearanceSigned,
            request.MedicalNotes,
            request.InitialSportId,
            request.InitialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("sibling")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> LinkSiblingAthlete([FromBody] LinkSiblingAthleteRequest request, CancellationToken ct = default)
    {
        var command = new LinkSiblingAthleteCommand(
            request.GuardianPartyId,
            request.PrimaryBranchId,
            request.FirstNameEn,
            request.LastNameEn,
            request.FirstNameAr,
            request.LastNameAr,
            request.DateOfBirth,
            request.Gender,
            request.NationalId,
            request.GuardianName,
            request.GuardianPhone,
            request.GuardianRelationship,
            request.EmergencyContactName,
            request.EmergencyContactPhone,
            request.MedicalClearanceSigned,
            request.MedicalNotes,
            request.GuardianConsentSigned,
            request.InitialSportId,
            request.InitialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/participations")]
    [PermissionRequired("academy-athletes.update")]
    [ProducesResponseType(typeof(AthleteSportParticipationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddSportParticipation(
        Guid id,
        [FromBody] AddSportParticipationRequest request,
        CancellationToken ct = default)
    {
        var command = new AddAthleteSportParticipationCommand(
            id,
            request.SportId,
            request.DisciplineId,
            request.SkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record RegisterChildAthleteRequest(
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    bool GuardianConsentSigned,
    Guid? InitialSportId,
    Guid? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record RegisterAdultAthleteRequest(
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string PhoneNumber,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    Guid? InitialSportId,
    Guid? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record LinkSiblingAthleteRequest(
    Guid GuardianPartyId,
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    string? NationalId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    bool GuardianConsentSigned,
    Guid? InitialSportId,
    Guid? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record AddSportParticipationRequest(
    Guid SportId,
    Guid? DisciplineId,
    string? SkillLevel
);
