using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Application.Commands;

public sealed record CreateGovernedEnrollmentCommand(
    Guid AthleteId,
    Guid OfferingId,
    Guid? CatalogPriceId = null,
    decimal? PriceAmount = null,
    string PriceCurrency = "SAR",
    Guid? PayerContactId = null,
    Guid? TrialId = null,
    string? Notes = null,
    string? AgeOverrideJustification = null,
    CommercialSettlementMode? SettlementMode = null,
    string? ExternalSettlementReference = null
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
    private readonly ICatalogPricingContract? _pricingContract;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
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
        ICatalogPricingContract? pricingContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IAuditService auditService,
        IOperationalScopeAccessResolver scopeResolver
    )
        : this(
            enrollmentRepository,
            athleteRepository,
            offeringRepository,
            trialRepository,
            unitOfWork,
            currentUser,
            programRepository,
            seasonRepository,
            auditService,
            scopeResolver,
            pricingContract,
            capabilityResolver: null
        ) { }

    [ActivatorUtilitiesConstructor]
    public CreateGovernedEnrollmentCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IAuditService auditService,
        IOperationalScopeAccessResolver scopeResolver,
        ICatalogPricingContract? pricingContract = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _trialRepository = trialRepository;
        _pricingContract = pricingContract;
        _capabilityResolver = capabilityResolver;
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

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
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

        if (!_currentUser.IsSystemProtectedUser)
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
                        "A trial must be formally Accepted by management before governed enrollment."
                    )
                );
            }
        }

        var payerContactId = request.PayerContactId ?? athlete.GuardianContactId ?? athlete.ContactId;
        var capabilities = await EnrollmentCommercialHelper.ResolveCapabilitiesAsync(
            tenantId,
            _capabilityResolver,
            hasCatalogPricingService: _pricingContract is not null,
            hasFinanceService: true,
            ct
        );

        Guid? quoteId;
        decimal priceAmount;
        string priceCurrency;

        if (capabilities.CanUseNativeCatalogPricing && _pricingContract is not null)
        {
            var quoteValidation = await _pricingContract.ValidateOrResolveQuoteAsync(
                tenantId,
                request.CatalogPriceId,
                offering.Id,
                payerContactId,
                request.PriceCurrency,
                request.PriceAmount,
                ct
            );

            if (!quoteValidation.IsSuccess)
            {
                return Result.Failure<EnrollmentDto>(quoteValidation.Error);
            }

            var quote = quoteValidation.Value;
            quoteId = quote.QuoteId;
            priceAmount = quote.GrandTotal;
            priceCurrency = quote.CurrencyCode;
        }
        else
        {
            if (request.CatalogPriceId.HasValue)
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        "CatalogPricingUnavailable",
                        "CatalogPricing is unavailable or disabled for this tenant; supply an explicit PriceAmount instead of CatalogPriceId."
                    )
                );
            }

            if (!request.PriceAmount.HasValue)
            {
                if (request.SettlementMode != CommercialSettlementMode.FreeNonCommercial)
                {
                    return Result.Failure<EnrollmentDto>(
                        Error.Validation(
                            ErrorCodes.Required,
                            "An explicit PriceAmount is required when CatalogPricing is unavailable, unless SettlementMode is FreeNonCommercial."
                        )
                    );
                }

                priceAmount = 0m;
            }
            else
            {
                priceAmount = request.PriceAmount.Value;
            }

            if (priceAmount < 0m)
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(ErrorCodes.Range, "Price amount cannot be negative.")
                );
            }

            quoteId = null;
            var trimmedCurrency = request.PriceCurrency?.Trim().ToUpperInvariant();
            if (
                string.IsNullOrWhiteSpace(trimmedCurrency)
                || trimmedCurrency.Length != 3
                || !trimmedCurrency.All(char.IsLetter)
            )
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        ErrorCodes.InvalidFormat,
                        "A valid three-letter ISO 4217 PriceCurrency is required for governed enrollment."
                    )
                );
            }

            priceCurrency = trimmedCurrency;
        }

        var modeResult = await EnrollmentCommercialHelper.ResolveSettlementModeAsync(
            capabilities,
            _capabilityResolver,
            request.SettlementMode,
            priceAmount,
            ct
        );
        if (!modeResult.IsSuccess)
        {
            return Result.Failure<EnrollmentDto>(modeResult.Error);
        }

        var settlementMode = modeResult.Value;
        var trimmedExternalRef = string.IsNullOrWhiteSpace(request.ExternalSettlementReference)
            ? null
            : request.ExternalSettlementReference.Trim();

        if (trimmedExternalRef is not null)
        {
            if (settlementMode != CommercialSettlementMode.ExternalSettlement)
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        "ExternalSettlementReferenceNotAllowed",
                        "ExternalSettlementReference is only permitted when SettlementMode is ExternalSettlement."
                    )
                );
            }

            if (trimmedExternalRef.Length > 200)
            {
                return Result.Failure<EnrollmentDto>(
                    Error.Validation(
                        ErrorCodes.MaxLength,
                        "External settlement reference cannot exceed 200 characters."
                    )
                );
            }
        }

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
            PayerContactId = payerContactId,
            TrialId = request.TrialId,
            EnrollmentDate = today,
            Status = EnrollmentStatus.PendingFinance,
            CatalogPriceId = quoteId,
            PriceAmount = priceAmount,
            PriceCurrency = priceCurrency,
            BillingStatus = BillingStatus.Unbilled,
            Notes = request.Notes?.Trim(),
            IsAgeOverride = isAgeOverride,
        };

        enrollment.EstablishCommercialCommitment(
            settlementMode,
            athlete.ContactId,
            payerContactId,
            offering.BranchId,
            siteId: null,
            departmentId: null,
            priceCurrency,
            priceAmount,
            request.IdempotencyKey
                ?? EnrollmentCommercialHelper.FormatSourceReference(enrollment.Id),
            trimmedExternalRef,
            _currentUser.Id,
            DateTime.UtcNow
        );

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

        return Result<EnrollmentDto>.Success(
            EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering, competitionAgeValue)
        );
    }
}

public sealed record HandoffEnrollmentToFinanceCommand(
    Guid EnrollmentId,
    string? Notes = null,
    Guid? PayerContactId = null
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
    private readonly IFinanceContract? _financeContract;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public HandoffEnrollmentToFinanceCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IFinanceContract? financeContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver
    )
        : this(
            enrollmentRepository,
            athleteRepository,
            offeringRepository,
            unitOfWork,
            currentUser,
            scopeResolver,
            financeContract,
            capabilityResolver: null
        ) { }

    [ActivatorUtilitiesConstructor]
    public HandoffEnrollmentToFinanceCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IFinanceContract? financeContract = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _financeContract = financeContract;
        _capabilityResolver = capabilityResolver;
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

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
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

        if (!_currentUser.IsSystemProtectedUser)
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

        if (enrollment.SettlementMode != CommercialSettlementMode.NativeFinance)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Validation(
                    "SettlementModeNotNativeFinance",
                    $"Enrollment uses '{enrollment.SettlementMode}' settlement and cannot be handed off to native Finance billing."
                )
            );
        }

        var capabilities = await EnrollmentCommercialHelper.ResolveCapabilitiesAsync(
            tenantId,
            _capabilityResolver,
            hasCatalogPricingService: true,
            hasFinanceService: _financeContract is not null,
            ct
        );

        if (!capabilities.CanUseNativeFinance || _financeContract is null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Validation(
                    "FinanceUnavailable",
                    "Native Finance billing is unavailable or disabled for this tenant."
                )
            );
        }

        var payerContactId = request.PayerContactId
            ?? enrollment.PayerContactId
            ?? athlete.GuardianContactId
            ?? athlete.ContactId;
        if (request.PayerContactId.HasValue)
        {
            enrollment.PayerContactId = request.PayerContactId;
        }

        var idempotencyKey = EnrollmentCommercialHelper.FormatSourceReference(enrollment.Id);

        var invoiceResult = await _financeContract.CreateEnrollmentInvoiceAsync(
            tenantId,
            enrollment.Id,
            athlete.ContactId,
            payerContactId,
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

        return Result<EnrollmentDto>.Success(
            EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering)
        );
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

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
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

        if (!_currentUser.IsSystemProtectedUser)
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

        var canActivateWithoutFinancePayment =
            enrollment.BillingStatus == BillingStatus.Paid
            || enrollment.BillingStatus == BillingStatus.Waived
            || (
                enrollment.SettlementMode == CommercialSettlementMode.FreeNonCommercial
                && enrollment.PriceAmount == 0m
            )
            || (
                enrollment.SettlementMode == CommercialSettlementMode.ExternalSettlement
                && enrollment.ExternalSettlementStatus
                    == ExternalSettlementStatus.ExternallyConfirmed
                && !string.IsNullOrWhiteSpace(enrollment.ExternalSettlementReference)
            );

        if (!canActivateWithoutFinancePayment)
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

                if (enrollment.SettlementMode == CommercialSettlementMode.ExternalSettlement)
                {
                    return Result.Failure<EnrollmentDto>(
                        Error.Validation(
                            "ExternalSettlementConfirmationRequired",
                            "Activation of an externally settled enrollment requires a confirmed external settlement reference or an authorized commercial waiver."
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

        return Result<EnrollmentDto>.Success(
            EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering)
        );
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

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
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

        if (!_currentUser.IsSystemProtectedUser)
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
            EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering)
        );
    }
}
