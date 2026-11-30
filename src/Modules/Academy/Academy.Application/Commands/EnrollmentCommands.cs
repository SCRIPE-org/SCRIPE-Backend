using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Utilities;

namespace Academy.Application.Commands;

public sealed record CreateGovernedEnrollmentCommand(
    Guid AthleteId,
    Guid OfferingId,
    Guid? CatalogPriceId = null,
    decimal? PriceAmount = null,
    string PriceCurrency = "SAR",
    Guid? PayerPartyId = null,
    Guid? TrialId = null,
    string? Notes = null,
    string? AgeOverrideJustification = null
) : ICommand<EnrollmentDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-enrollments";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateGovernedEnrollmentCommandHandler
    : IRequestHandler<CreateGovernedEnrollmentCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly ICatalogPricingContract _pricingContract;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IAuditService _auditService;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public CreateGovernedEnrollmentCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        ICatalogPricingContract pricingContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IAuditService auditService,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _trialRepository = trialRepository;
        _pricingContract = pricingContract;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _auditService = auditService;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<EnrollmentDto>> Handle(
        CreateGovernedEnrollmentCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Athlete not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(request.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Forbidden("Access to offerings in this branch is not authorized.")
                );
            }
        }

        bool isAgeOverride = false;
        int? competitionAgeValue = null;
        if (_programRepository != null && _seasonRepository != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            var season = await _seasonRepository.GetByIdAsync(offering.SeasonId, ct);

            if (program != null && season != null)
            {
                var seasonRefYear = AcademyAgePolicy.SeasonReferenceYear(
                    season.StartDate,
                    season.EndDate
                );

                if (athlete.DateOfBirth == default || athlete.DateOfBirth == DateOnly.MinValue)
                {
                    if (program.MinAge > 0 || program.MaxAge > 0)
                    {
                        return Result.Failure<EnrollmentDto>(
                            Error.Validation(
                                "MissingDateOfBirth",
                                "Athlete date of birth is required to verify age eligibility."
                            )
                        );
                    }
                }
                else
                {
                    var competitionAge = AcademyAgePolicy.CompetitionAge(
                        athlete.DateOfBirth,
                        seasonRefYear
                    );
                    competitionAgeValue = competitionAge;

                    if (program.MaxAge > 0 && competitionAge > program.MaxAge)
                    {
                        return Result.Failure<EnrollmentDto>(
                            Error.Validation(
                                "AgeIneligibleOverAge",
                                $"Athlete competition age ({competitionAge}) exceeds maximum allowed age ({program.MaxAge}) for program '{program.NameEn}'. Over-age athletes cannot be enrolled."
                            )
                        );
                    }

                    if (program.MinAge > 0 && competitionAge < program.MinAge)
                    {
                        if (!_currentUser.HasPermission("academy-enrollments.override"))
                        {
                            return Result.Failure<EnrollmentDto>(
                                Error.Forbidden(
                                    "AgeIneligibleUnderAge",
                                    $"Athlete competition age ({competitionAge}) is below minimum allowed age ({program.MinAge}) for program '{program.NameEn}'. Under-age enrollment requires 'academy-enrollments.override' permission."
                                )
                            );
                        }

                        if (string.IsNullOrWhiteSpace(request.AgeOverrideJustification))
                        {
                            return Result.Failure<EnrollmentDto>(
                                Error.Validation(
                                    "AgeIneligibleUnderAge",
                                    $"Enrolling an under-age player (competition age {competitionAge} vs minimum {program.MinAge}) requires a mandatory justification in the structured audit field."
                                )
                            );
                        }

                        isAgeOverride = true;

                        if (_auditService != null)
                        {
                            var auditDetails = JsonSerializer.Serialize(
                                new
                                {
                                    Action = "UnderAgeEnrollmentOverride",
                                    AthleteId = athlete.Id,
                                    OfferingId = offering.Id,
                                    ProgramId = program.Id,
                                    SeasonId = season.Id,
                                    SeasonReferenceYear = seasonRefYear,
                                    AthleteBirthYear = athlete.DateOfBirth.Year,
                                    CompetitionAge = competitionAge,
                                    ProgramMinAge = program.MinAge,
                                    ProgramMaxAge = program.MaxAge,
                                    Justification = request.AgeOverrideJustification.Trim(),
                                    AuthorizedBy = _currentUser.Id ?? Guid.Empty,
                                    AuthorizedAt = DateTimeOffset.UtcNow,
                                }
                            );

                            await _auditService.LogEntityChangeAsync(
                                "AgeOverride",
                                "AcademyEnrollment",
                                null,
                                null,
                                auditDetails,
                                "AgeEligibilityOverride",
                                ct
                            );
                        }
                    }
                }
            }
        }

        if (request.TrialId.HasValue)
        {
            var trial = await _trialRepository.GetByIdAsync(request.TrialId.Value, ct);
            if (trial == null || trial.TenantId != tenantId || trial.IsDeleted)
            {
                return Result.Failure<EnrollmentDto>(Error.NotFound("Referenced trial not found."));
            }

            if (trial.Status != TrialStatus.Accepted)
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        "TrialNotAccepted",
                        "A trial must be formally Accepted by administration before governed enrollment."
                    )
                );
            }
        }

        var payerPartyId = request.PayerPartyId ?? athlete.GuardianPartyId ?? athlete.PartyId;

        var quoteValidation = await _pricingContract.ValidateOrResolveQuoteAsync(
            tenantId,
            request.CatalogPriceId,
            offering.Id,
            payerPartyId,
            request.PriceCurrency,
            request.PriceAmount,
            ct
        );

        if (!quoteValidation.IsSuccess)
        {
            return Result.Failure<EnrollmentDto>(quoteValidation.Error);
        }

        var quote = quoteValidation.Value;

        if (offering.EnrolledCount >= offering.MaxCapacity)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Validation("CapacityExceeded", "Offering has reached maximum capacity.")
            );
        }

        var existing = await _enrollmentRepository.FindAsync(
            e =>
                e.TenantId == tenantId
                && !e.IsDeleted
                && e.AthleteId == request.AthleteId
                && e.OfferingId == request.OfferingId
                && e.Status != EnrollmentStatus.Cancelled
                && e.Status != EnrollmentStatus.Withdrawn,
            ct
        );

        if (existing.Any())
        {
            return Result.Failure<EnrollmentDto>(
                Error.Conflict(
                    "DuplicateEnrollment",
                    "Athlete is already enrolled in this offering."
                )
            );
        }

        offering.EnrolledCount += 1;
        _offeringRepository.Update(offering);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteId = request.AthleteId,
            OfferingId = request.OfferingId,
            PayerPartyId = payerPartyId,
            TrialId = request.TrialId,
            EnrollmentDate = today,
            Status = EnrollmentStatus.PendingFinance,
            CatalogPriceId = quote.QuoteId,
            PriceAmount = quote.GrandTotal,
            PriceCurrency = quote.CurrencyCode,
            BillingStatus = BillingStatus.Unbilled,
            Notes = request.Notes?.Trim(),
            IsAgeOverride = isAgeOverride,
        };

        await _enrollmentRepository.AddAsync(enrollment, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Result.Failure<EnrollmentDto>(
                Error.Conflict(
                    "CapacityConflict",
                    "The offering capacity was updated concurrently by another request. Please retry."
                )
            );
        }

        var dto = new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            $"{athlete.FirstNameEn} {athlete.LastNameEn}",
            $"{athlete.FirstNameAr} {athlete.LastNameAr}",
            enrollment.OfferingId,
            offering.NameEn,
            offering.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes,
            enrollment.PayerPartyId,
            enrollment.TrialId,
            athlete.DateOfBirth,
            AgePolicy.ExactAge(athlete.DateOfBirth, today),
            competitionAgeValue,
            enrollment.IsAgeOverride
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}

public sealed record HandoffEnrollmentToFinanceCommand(
    Guid EnrollmentId,
    string? Notes = null,
    Guid? PayerPartyId = null
) : ICommand<EnrollmentDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class HandoffEnrollmentToFinanceCommandHandler
    : IRequestHandler<HandoffEnrollmentToFinanceCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IFinanceContract _financeContract;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public HandoffEnrollmentToFinanceCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IFinanceContract financeContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _financeContract = financeContract;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<EnrollmentDto>> Handle(
        HandoffEnrollmentToFinanceCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId || enrollment.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Forbidden("Access to enrollments in this branch is not authorized.")
                );
            }
        }

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId || athlete.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Athlete not found."));
        }

        var payerPartyId =
            request.PayerPartyId
            ?? enrollment.PayerPartyId
            ?? athlete.GuardianPartyId
            ?? athlete.PartyId;
        if (request.PayerPartyId.HasValue)
        {
            enrollment.PayerPartyId = request.PayerPartyId;
        }

        var idempotencyKey = $"enrollment_{enrollment.Id}";

        var invoiceResult = await _financeContract.CreateEnrollmentInvoiceAsync(
            tenantId,
            enrollment.Id,
            athlete.PartyId,
            payerPartyId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            $"Academy Enrollment - {offering.NameEn}",
            idempotencyKey,
            ct
        );

        if (!invoiceResult.IsSuccess)
        {
            return Result.Failure<EnrollmentDto>(invoiceResult.Error);
        }

        var invoice = invoiceResult.Value;
        enrollment.FinanceInvoiceReference = invoice.InvoiceNumber;
        enrollment.BillingStatus = BillingStatus.Invoiced;
        enrollment.InvoicedAt = DateTimeOffset.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            enrollment.Notes = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? request.Notes.Trim()
                : $"{enrollment.Notes} | {request.Notes.Trim()}";
        }

        _enrollmentRepository.Update(enrollment);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            $"{athlete.FirstNameEn} {athlete.LastNameEn}",
            $"{athlete.FirstNameAr} {athlete.LastNameAr}",
            enrollment.OfferingId,
            offering.NameEn,
            offering.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes,
            enrollment.PayerPartyId,
            enrollment.TrialId,
            athlete.DateOfBirth,
            AgePolicy.ExactAge(athlete.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)),
            null,
            enrollment.IsAgeOverride
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}

public sealed record ActivateEnrollmentCommand(
    Guid EnrollmentId,
    string? Notes = null,
    string? CommercialExceptionReason = null,
    string? CommercialExceptionJustification = null
) : ICommand<EnrollmentDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-enrollments";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ActivateEnrollmentCommandHandler
    : IRequestHandler<ActivateEnrollmentCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAuditService _auditService;

    public ActivateEnrollmentCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsContract,
        IOperationalScopeAccessResolver scopeResolver,
        IAuditService auditService
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _sportsContract = sportsContract;
        _scopeResolver = scopeResolver;
        _auditService = auditService;
    }

    public async Task<Result<EnrollmentDto>> Handle(
        ActivateEnrollmentCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId || enrollment.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Forbidden("Access to enrollments in this branch is not authorized.")
                );
            }
        }

        if (
            enrollment.BillingStatus != BillingStatus.Paid
            && enrollment.BillingStatus != BillingStatus.Waived
        )
        {
            var hasExceptionReason = !string.IsNullOrWhiteSpace(request.CommercialExceptionReason);
            var hasJustification = !string.IsNullOrWhiteSpace(
                request.CommercialExceptionJustification
            );

            if (!hasExceptionReason || !hasJustification)
            {
                if (enrollment.BillingStatus == BillingStatus.Invoiced)
                {
                    return Result.Failure<EnrollmentDto>(
                        Error.Validation(
                            "CommercialExceptionRequired",
                            "Activation of an unpaid invoiced enrollment requires an explicit commercial exception reason and justification."
                        )
                    );
                }

                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        "UnbilledEnrollment",
                        "Cannot activate an unbilled enrollment without Finance invoice issuance or an authorized commercial waiver."
                    )
                );
            }

            if (!_currentUser.HasPermission("academy-enrollments.commercial-override"))
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Forbidden(
                        "CommercialOverrideDenied",
                        "User lacks 'academy-enrollments.commercial-override' permission required to activate an enrollment without payment."
                    )
                );
            }

            var reasonTrimmed = request.CommercialExceptionReason!.Trim();
            var justificationTrimmed = request.CommercialExceptionJustification!.Trim();
            var auditNote =
                $"[COMMERCIAL-OVERRIDE by {_currentUser.Id} on {DateTime.UtcNow:O}]: Reason: {reasonTrimmed} | Justification: {justificationTrimmed}";
            enrollment.Notes = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? auditNote
                : $"{enrollment.Notes} | {auditNote}";

            if (_auditService != null)
            {
                var auditDetails = JsonSerializer.Serialize(
                    new
                    {
                        Action = "CommercialEnrollmentOverride",
                        EnrollmentId = enrollment.Id,
                        BillingStatus = enrollment.BillingStatus.ToString(),
                        Reason = reasonTrimmed,
                        Justification = justificationTrimmed,
                        AuthorizedBy = _currentUser.Id ?? Guid.Empty,
                        AuthorizedAt = DateTimeOffset.UtcNow,
                    }
                );

                await _auditService.LogEntityChangeAsync(
                    "CommercialOverride",
                    "AcademyEnrollment",
                    null,
                    null,
                    auditDetails,
                    "CommercialActivationWaiver",
                    ct
                );
            }
        }

        enrollment.Status = EnrollmentStatus.Active;

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            enrollment.Notes = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? request.Notes.Trim()
                : $"{enrollment.Notes} | {request.Notes.Trim()}";
        }

        _enrollmentRepository.Update(enrollment);

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);

        if (athlete != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            if (program != null && program.SportId != Guid.Empty)
            {
                var partResult = await _sportsContract.AddSportParticipationAsync(
                    tenantId,
                    athlete.AthleteProfileId,
                    program.SportId,
                    program.DisciplineId,
                    "Beginner",
                    enrollment.EnrollmentDate,
                    ct
                );
                if (!partResult.IsSuccess)
                {
                    return Result.Failure<EnrollmentDto>(partResult.Error);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            enrollment.OfferingId,
            offering.NameEn,
            offering.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes,
            enrollment.PayerPartyId,
            enrollment.TrialId,
            athlete?.DateOfBirth,
            athlete != null
                ? AgePolicy.ExactAge(athlete.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow))
                : null,
            null,
            enrollment.IsAgeOverride
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}

public sealed record WithdrawEnrollmentCommand(Guid EnrollmentId, string? Reason = null)
    : ICommand<EnrollmentDto>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class WithdrawEnrollmentCommandHandler
    : IRequestHandler<WithdrawEnrollmentCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public WithdrawEnrollmentCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _sportsContract = sportsContract;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<EnrollmentDto>> Handle(
        WithdrawEnrollmentCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId || enrollment.IsDeleted)
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));

        if (
            enrollment.Status == EnrollmentStatus.Withdrawn
            || enrollment.Status == EnrollmentStatus.Cancelled
        )
            return Result.Failure<EnrollmentDto>(
                Error.Validation("Enrollment is already inactive or withdrawn.")
            );

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
                return Result.Failure<EnrollmentDto>(
                    Error.Forbidden("Access to enrollments in this branch is not authorized.")
                );
        }

        offering.EnrolledCount = Math.Max(0, offering.EnrolledCount - 1);
        _offeringRepository.Update(offering);

        enrollment.Status = EnrollmentStatus.Withdrawn;
        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            var auditNote =
                $"[WITHDRAWN by {_currentUser.Id} on {DateTime.UtcNow:O}]: {request.Reason.Trim()}";
            enrollment.Notes = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? auditNote
                : $"{enrollment.Notes} | {auditNote}";
        }

        _enrollmentRepository.Update(enrollment);

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);

        if (athlete != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            if (program != null && program.SportId != Guid.Empty)
            {
                var otherActiveEnrollments = await _enrollmentRepository.FindAsync(
                    e =>
                        e.TenantId == tenantId
                        && !e.IsDeleted
                        && e.AthleteId == athlete.Id
                        && e.Id != enrollment.Id
                        && e.Status == EnrollmentStatus.Active,
                    ct
                );

                bool hasOtherActiveForSport = false;
                foreach (var other in otherActiveEnrollments)
                {
                    var otherOffering = await _offeringRepository.GetByIdAsync(
                        other.OfferingId,
                        ct
                    );
                    if (otherOffering != null)
                    {
                        var otherProgram = await _programRepository.GetByIdAsync(
                            otherOffering.ProgramId,
                            ct
                        );
                        if (otherProgram != null && otherProgram.SportId == program.SportId)
                        {
                            hasOtherActiveForSport = true;
                            break;
                        }
                    }
                }

                if (!hasOtherActiveForSport)
                {
                    var endResult = await _sportsContract.EndSportParticipationAsync(
                        tenantId,
                        athlete.AthleteProfileId,
                        program.SportId,
                        ct
                    );
                    if (!endResult.IsSuccess)
                    {
                        return Result.Failure<EnrollmentDto>(endResult.Error);
                    }
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result<EnrollmentDto>.Success(
            new EnrollmentDto(
                enrollment.Id,
                enrollment.AthleteId,
                athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
                athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
                enrollment.OfferingId,
                offering.NameEn,
                offering.NameAr,
                enrollment.EnrollmentDate,
                enrollment.Status.ToString(),
                enrollment.CatalogPriceId,
                enrollment.PriceAmount,
                enrollment.PriceCurrency,
                enrollment.BillingStatus.ToString(),
                enrollment.FinanceInvoiceReference,
                enrollment.Notes,
                enrollment.PayerPartyId,
                enrollment.TrialId,
                athlete?.DateOfBirth,
                athlete != null
                    ? AgePolicy.ExactAge(
                        athlete.DateOfBirth,
                        DateOnly.FromDateTime(DateTime.UtcNow)
                    )
                    : null,
                null,
                enrollment.IsAgeOverride
            )
        );
    }
}
