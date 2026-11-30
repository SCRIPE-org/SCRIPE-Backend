using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Academy.Application.Commands;

public sealed record CreateExternalLocationCommand(
    Guid? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes
) : ICommand<ExternalLocationDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string RestrictableResource => "academy-locations";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateExternalLocationCommandHandler
    : IRequestHandler<CreateExternalLocationCommand, Result<ExternalLocationDto>>
{
    private readonly IAcademyRepository<ExternalLocation> _locationRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public CreateExternalLocationCommandHandler(
        IAcademyRepository<ExternalLocation> locationRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _locationRepository = locationRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<ExternalLocationDto>> Handle(
        CreateExternalLocationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<ExternalLocationDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<ExternalLocationDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (request.BranchId.HasValue)
            {
                if (
                    !await _scopeResolver!.CanAccessBranchAsync(
                        tenantId,
                        request.BranchId.Value,
                        "branches.scope-override",
                        ct
                    )
                )
                {
                    return Result.Failure<ExternalLocationDto>(
                        Error.Forbidden(
                            "Access to create locations in this branch is not authorized."
                        )
                    );
                }
            }
            else if (!_currentUser.HasPermission("branches.scope-override"))
            {
                return Result.Failure<ExternalLocationDto>(
                    Error.Forbidden(
                        "Creating tenant-wide shared locations requires branches.scope-override permission."
                    )
                );
            }
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<ExternalLocationDto>(
                Error.Validation("NameEn", "English location name is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<ExternalLocationDto>(
                Error.Validation("NameAr", "Arabic location name is required.")
            );
        }

        var location = new ExternalLocation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = request.BranchId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            Address = request.Address?.Trim(),
            ContactName = request.ContactName?.Trim(),
            ContactPhone = request.ContactPhone?.Trim(),
            Notes = request.Notes?.Trim(),
            AvailabilityDisclaimer = "Externally managed - availability unverified",
            IsActive = true,
        };

        await _locationRepository.AddAsync(location, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new ExternalLocationDto(
            location.Id,
            location.BranchId,
            location.NameEn,
            location.NameAr,
            location.Address,
            location.ContactName,
            location.ContactPhone,
            location.Notes,
            location.AvailabilityDisclaimer,
            location.IsActive
        );

        return Result<ExternalLocationDto>.Success(dto);
    }
}
