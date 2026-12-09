using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Utilities;

namespace Academy.Application.Commands;

/// <summary>
/// Explicitly confirms external settlement for an <see cref="CommercialSettlementMode.ExternalSettlement"/>
/// Academy enrollment, storing the external reference and UTC confirmation audit metadata idempotently.
/// </summary>
public sealed record ConfirmEnrollmentExternalSettlementCommand(
    Guid EnrollmentId,
    string ExternalSettlementReference,
    string? Notes = null
) : ICommand<EnrollmentDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    /// <summary>Gets the feature flag required to confirm external settlement.</summary>
    public string RequiredFeatureName => "Academy.Enabled";

    /// <summary>Gets the FLS resource name for restriction enforcement.</summary>
    public string RestrictableResource => "academy-enrollments";

    /// <summary>Gets the resolved ambient idempotency key.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Handles <see cref="ConfirmEnrollmentExternalSettlementCommand"/> with tenant, branch-scope,
/// settlement-mode, and reference validation.
/// </summary>
public sealed class ConfirmEnrollmentExternalSettlementCommandHandler
    : IRequestHandler<ConfirmEnrollmentExternalSettlementCommand, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IDateTimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="ConfirmEnrollmentExternalSettlementCommandHandler"/> class.</summary>
    public ConfirmEnrollmentExternalSettlementCommandHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IDateTimeProvider clock
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _clock = clock;
    }

    /// <summary>Confirms external settlement on an enrollment settled outside native Finance.</summary>
    public async Task<Result<EnrollmentDto>> Handle(
        ConfirmEnrollmentExternalSettlementCommand request,
        CancellationToken ct
    )
    {
        var resolvedTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (
            resolvedTenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || _currentUser.Id is not Guid actorId
            || actorId == Guid.Empty
        )
        {
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        if (!_currentUser.CanAccessTenant(tenantId))
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Cross-tenant access is not authorized.")
            );
        }

        var isInteractiveSystemAdmin =
            _currentUser.IsSystemProtectedAdmin && !_currentUser.IsPersonalAccessToken;

        if (!isInteractiveSystemAdmin && _scopeResolver is null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var trimmedRef = string.IsNullOrWhiteSpace(request.ExternalSettlementReference)
            ? null
            : request.ExternalSettlementReference.Trim();
        if (trimmedRef is null || trimmedRef.Length > 200)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Validation(
                    "InvalidExternalSettlementReference",
                    "External settlement reference must be between 1 and 200 characters."
                )
            );
        }

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment is null || enrollment.TenantId != tenantId || enrollment.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering is null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        if (
            !isInteractiveSystemAdmin
            && !await _scopeResolver!.CanAccessBranchAsync(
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

        if (enrollment.Status is EnrollmentStatus.Cancelled or EnrollmentStatus.Withdrawn)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Conflict(
                    ErrorCodes.OperationConflict,
                    "Cannot confirm external settlement for a cancelled or withdrawn enrollment."
                )
            );
        }

        if (enrollment.SettlementMode != CommercialSettlementMode.ExternalSettlement)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Validation(
                    "SettlementModeNotExternal",
                    "External settlement confirmation is only valid for ExternalSettlement enrollments."
                )
            );
        }

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);
        if (enrollment.ExternalSettlementStatus == ExternalSettlementStatus.ExternallyConfirmed)
        {
            if (
                string.Equals(
                    enrollment.ExternalSettlementReference,
                    trimmedRef,
                    StringComparison.Ordinal
                )
            )
            {
                return Result.Success(
                    EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering)
                );
            }

            return Result.Failure<EnrollmentDto>(
                Error.Conflict(
                    ErrorCodes.OperationConflict,
                    "External settlement has already been confirmed with a different reference."
                )
            );
        }

        enrollment.ConfirmExternalSettlement(trimmedRef, actorId, _clock.UtcNow);
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            var trimmedNotes = request.Notes.Trim();
            var combined = string.IsNullOrWhiteSpace(enrollment.Notes)
                ? trimmedNotes
                : $"{enrollment.Notes} | {trimmedNotes}";
            enrollment.Notes = combined.Length <= 1000 ? combined : combined[..1000];
        }

        _enrollmentRepository.Update(enrollment);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering));
    }
}
