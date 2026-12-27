using Academy.Application.Commands;
using Academy.Application.DTOs;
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

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/athletes")]
[BelongsToModule("Academy")]
[Resource("academy-athletes")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyAthletesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyAthletesController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(IReadOnlyList<AthleteWireResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAthletes(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? sportId = null,
        [FromQuery] string? search = null,
        [FromQuery] bool? minorsOnly = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var clampedPage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetAthletesQuery(
                branchId,
                sportId,
                search,
                minorsOnly,
                clampedPage,
                clampedSize,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess
            ? Ok(result.Value.Select(a => AcademyWireMapping.MapAthlete(_idEncryption, a)).ToList())
            : this.ErrorResult(result.Error);
    }

    [HttpGet("guardians")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<GuardianSummaryWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> SearchGuardians(
        [FromQuery] string? query = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new SearchGuardiansQuery(query, branchId), ct);
        return result.IsSuccess
            ? Ok(
                result.Value.Select(g => AcademyWireMapping.MapGuardian(_idEncryption, g)).ToList()
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Public verification endpoint for scanning an athlete's physical or digital QR card.
    /// Returns strictly non-PII identification details without exposing identity, medical, or contact details.
    /// Does NOT grant attendance, facility access, or session bypass.
    /// </summary>
    [HttpGet("card/{cardToken}")]
    [AllowAnonymous]
    [EnableRateLimiting("public-discovery")]
    [ProducesResponseType(typeof(AthleteCardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteCard(
        string cardToken,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetAthleteCardQuery(cardToken), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Returns QR code payload and image data URI for the authorized athlete card (read-only).
    /// </summary>
    [HttpGet("{id}/qr")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(AthleteQrDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteQr(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetAthleteQrQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Rotates the athlete's QR card token using a 32-byte CSPRNG token and records an audit event.
    /// </summary>
    [HttpPost("{id}/qr/rotate")]
    [PermissionRequired("academy-athletes.update")]
    [ProducesResponseType(typeof(AthleteQrDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RotateAthleteQr(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RotateAthleteQrCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("academy-athletes.view")]
    [ProducesResponseType(typeof(AthleteWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAthleteById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetAthleteByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapAthlete(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("child")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterChildAthlete(
        [FromBody] RegisterChildAthleteRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.PrimaryBranchId,
                nameof(request.PrimaryBranchId),
                out var primaryBranchId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialSportId,
                nameof(request.InitialSportId),
                out var initialSportId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialDisciplineId,
                nameof(request.InitialDisciplineId),
                out var initialDisciplineId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new RegisterChildAthleteCommand(
            primaryBranchId,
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
            initialSportId,
            initialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapAthlete(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("adult")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterAdultAthlete(
        [FromBody] RegisterAdultAthleteRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.PrimaryBranchId,
                nameof(request.PrimaryBranchId),
                out var primaryBranchId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialSportId,
                nameof(request.InitialSportId),
                out var initialSportId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialDisciplineId,
                nameof(request.InitialDisciplineId),
                out var initialDisciplineId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new RegisterAdultAthleteCommand(
            primaryBranchId,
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
            initialSportId,
            initialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapAthlete(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("sibling")]
    [PermissionRequired("academy-athletes.create")]
    [ProducesResponseType(typeof(AthleteWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> LinkSiblingAthlete(
        [FromBody] LinkSiblingAthleteRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.GuardianContactId,
                nameof(request.GuardianContactId),
                out var guardianContactId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.PrimaryBranchId,
                nameof(request.PrimaryBranchId),
                out var primaryBranchId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialSportId,
                nameof(request.InitialSportId),
                out var initialSportId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.InitialDisciplineId,
                nameof(request.InitialDisciplineId),
                out var initialDisciplineId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new LinkSiblingAthleteCommand(
            guardianContactId,
            primaryBranchId,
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
            initialSportId,
            initialDisciplineId,
            request.InitialSkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapAthlete(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/participations")]
    [PermissionRequired("academy-athletes.update")]
    [ProducesResponseType(
        typeof(AthleteSportParticipationWireResponse),
        StatusCodes.Status201Created
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddSportParticipation(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] AddSportParticipationRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.SportId,
                nameof(request.SportId),
                out var sportId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                _idEncryption,
                request.DisciplineId,
                nameof(request.DisciplineId),
                out var disciplineId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new AddAthleteSportParticipationCommand(
            id,
            sportId,
            disciplineId,
            request.SkillLevel ?? "Beginner"
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapParticipation(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }
}

public sealed record RegisterChildAthleteRequest(
    string? PrimaryBranchId,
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
    string? InitialSportId,
    string? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record RegisterAdultAthleteRequest(
    string? PrimaryBranchId,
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
    string? InitialSportId,
    string? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record LinkSiblingAthleteRequest(
    string GuardianContactId,
    string? PrimaryBranchId,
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
    string? InitialSportId,
    string? InitialDisciplineId,
    string? InitialSkillLevel
);

public sealed record AddSportParticipationRequest(
    string SportId,
    string? DisciplineId,
    string? SkillLevel
);
