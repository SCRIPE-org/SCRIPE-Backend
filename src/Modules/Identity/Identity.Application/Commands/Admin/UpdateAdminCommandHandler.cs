using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for UpdateAdminCommand
/// </summary>
public sealed class UpdateAdminCommandHandler : IRequestHandler<UpdateAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    public UpdateAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateAdminCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            var adminTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.GetValueOrDefault())
                .ToList();

            // If admin has no tenant roles (Global) and I am restricted -> Hidden
            if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            // If admin has tenant roles, I must have access to at least one
            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            // If global admin and I am restricted -> Hidden
            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        if (request.FirstName != null)
            admin.FirstName = request.FirstName;

        if (request.LastName != null)
            admin.LastName = request.LastName;

        if (request.PhoneNumber != null)
            admin.PhoneNumber = request.PhoneNumber;

        if (request.Email != null)
            admin.Email = request.Email;

        if (request.Notes != null)
            admin.Notes = request.Notes;

        if (request.IsActive.HasValue)
            admin.IsActive = request.IsActive.Value;

        // GetWithRolesAsync's projection is .AsNoTracking() — the mutations above are on a
        // detached instance EF isn't watching. Without this, SaveChangesAsync silently no-ops.
        //
        // Tenant/AdminRoles were only needed for the scope/policy checks above — DbSet.Update()
        // walks the full entity graph and tries to re-attach them, but they're already tracked
        // elsewhere in this DbContext scope (confirmed live: caused ENTITY_OPERATION_CONFLICT
        // on Tenant). Clear them first so only the Admin row itself gets attached.
        admin.Tenant = null;
        admin.AdminRoles = [];
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
