using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


/// <summary>
/// Handles the execution of the <see cref="UpdateMyAdminSettings"/> command.
/// </summary>
public sealed class UpdateMyAdminSettingsCommandHandler
    : IRequestHandler<UpdateMyAdminSettingsCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateMyAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMyAdminSettingsCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        admin.UpdateAdminSettings(request.AdminSettingsJson);
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
