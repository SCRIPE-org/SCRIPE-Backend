using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateCurrentAdminSettingsCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandHandler
    : IRequestHandler<UpdateCurrentAdminSettingsCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateCurrentAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateCurrentAdminSettingsCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(
            _currentUser.Id!.Value,
            ct
        );
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        admin.UpdateAdminSettings(request.AdminSettingsJson);
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
