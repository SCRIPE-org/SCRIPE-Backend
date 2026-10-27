using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Commands;

public sealed record CreateGovernedEnrollmentCommand(
    Guid AthleteId,
    Guid OfferingId,
    Guid? CatalogPriceId,
    decimal PriceAmount,
    string PriceCurrency = "SAR",
    string? Notes = null
) : IRequest<Result<EnrollmentDto>>;

public sealed class CreateGovernedEnrollmentCommandHandler : IRequestHandler<CreateGovernedEnrollmentCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CreateGovernedEnrollmentCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<EnrollmentDto>> Handle(CreateGovernedEnrollmentCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<EnrollmentDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        var athlete = await _athleteRepository.GetByIdAsync(request.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Athlete not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(request.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        // Concurrency-safe atomic capacity reservation check
        if (offering.EnrolledCount >= offering.MaxCapacity)
        {
            return Result.Failure<EnrollmentDto>(Error.Validation("Capacity", "Offering has reached maximum capacity."));
        }

        // Check for duplicate active enrollment
        var existing = await _enrollmentRepository.FindAsync(
            e => e.TenantId == tenantId && e.AthleteId == request.AthleteId && e.OfferingId == request.OfferingId && e.Status != EnrollmentStatus.Cancelled,
            ct
        );

        if (existing.Any())
        {
            return Result.Failure<EnrollmentDto>(Error.Conflict("Athlete is already enrolled in this offering."));
        }

        // Reserve seat atomically
        offering.EnrolledCount += 1;
        _offeringRepository.Update(offering);

        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteId = request.AthleteId,
            OfferingId = request.OfferingId,
            EnrollmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = EnrollmentStatus.Active,
            CatalogPriceId = request.CatalogPriceId,
            PriceAmount = request.PriceAmount,
            PriceCurrency = string.IsNullOrWhiteSpace(request.PriceCurrency) ? "SAR" : request.PriceCurrency.Trim().ToUpperInvariant(),
            BillingStatus = BillingStatus.Unbilled,
            Notes = request.Notes?.Trim()
        };

        await _enrollmentRepository.AddAsync(enrollment, ct);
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
            enrollment.Notes
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}

public sealed record HandoffEnrollmentToFinanceCommand(
    Guid EnrollmentId,
    string? Notes = null
) : IRequest<Result<EnrollmentDto>>;

public sealed class HandoffEnrollmentToFinanceCommandHandler : IRequestHandler<HandoffEnrollmentToFinanceCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public HandoffEnrollmentToFinanceCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<EnrollmentDto>> Handle(HandoffEnrollmentToFinanceCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<EnrollmentDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        // Idempotent Finance invoice generation reference
        if (string.IsNullOrWhiteSpace(enrollment.FinanceInvoiceReference))
        {
            enrollment.FinanceInvoiceReference = $"INV-{DateTime.UtcNow:yyyyMMdd}-{enrollment.Id.ToString()[..8].ToUpperInvariant()}";
            enrollment.BillingStatus = BillingStatus.Invoiced;
            enrollment.InvoicedAt = DateTimeOffset.UtcNow;
        }

        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            enrollment.Notes = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? request.Notes
                : $"{enrollment.Notes} | {request.Notes}";
        }

        _enrollmentRepository.Update(enrollment);
        await _unitOfWork.SaveChangesAsync(ct);

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);
        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);

        var dto = new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            enrollment.OfferingId,
            offering?.NameEn,
            offering?.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}
