using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.ValidateOidcTokenPrincipal;

/// <summary>
/// Re-validates the live database status of an OIDC principal (Admin or User), its owning tenant,
/// and the calling <c>OAuthApplication</c> during <c>/connect/token</c> code/refresh exchanges.
/// </summary>
public sealed class ValidateOidcTokenPrincipalQueryHandler
    : IRequestHandler<ValidateOidcTokenPrincipalQuery, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IOAuthApplicationRepository _oauthApplicationRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="ValidateOidcTokenPrincipalQueryHandler"/>.
    /// </summary>
    public ValidateOidcTokenPrincipalQueryHandler(
        IAdminRepository adminRepository,
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository tenantRepository,
        IOAuthApplicationRepository oauthApplicationRepository,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _customerAccountRepository = customerAccountRepository;
        _tenantRepository = tenantRepository;
        _oauthApplicationRepository = oauthApplicationRepository;
        _l = localizer;
    }

    /// <inheritdoc />
    public async Task<Result> Handle(ValidateOidcTokenPrincipalQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        Guid? principalTenantId;

        if (request.IsAdmin)
        {
            var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(request.SubjectId, ct);
            if (admin is null || admin.IsDeleted || !admin.IsActive || !admin.IsAccountActivated)
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            if (admin.LockoutEnd.HasValue && admin.LockoutEnd > now)
            {
                return Result.Failure(
                    Error.Unauthorized(
                        ErrorCodes.AccountLocked,
                        AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                            _l,
                            admin.LockoutEnd
                        )
                    )
                );
            }

            if (admin.TenantId.HasValue)
            {
                if (
                    (
                        admin.Tenant is not null
                        && (
                            admin.Tenant.IsSuspended
                            || !admin.Tenant.IsActive
                            || admin.Tenant.IsDeleted
                        )
                    ) || !await _tenantRepository.IsActiveTenantAsync(admin.TenantId.Value, ct)
                )
                {
                    return Result.Failure(
                        Error.Unauthorized(
                            ErrorCodes.AccountDeactivated,
                            _l["auth.tenantSuspended"]
                        )
                    );
                }
            }

            principalTenantId = admin.TenantId;
        }
        else
        {
            var user = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                request.SubjectId,
                ct
            );
            if (user is null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            if (user.LockoutEnd.HasValue && user.LockoutEnd > now)
            {
                return Result.Failure(
                    Error.Unauthorized(
                        ErrorCodes.AccountLocked,
                        AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                            _l,
                            user.LockoutEnd
                        )
                    )
                );
            }

            if (
                user.TenantId == Guid.Empty
                || (
                    user.Tenant is not null
                    && (user.Tenant.IsSuspended || !user.Tenant.IsActive || user.Tenant.IsDeleted)
                )
                || !await _tenantRepository.IsActiveTenantAsync(user.TenantId, ct)
            )
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
                );
            }

            principalTenantId = user.TenantId;
        }

        if (!string.IsNullOrWhiteSpace(request.ClientId))
        {
            var app = await _oauthApplicationRepository.GetByClientIdIgnoreFiltersAsync(
                request.ClientId,
                ct
            );
            if (
                app is null
                || app.IsDeleted
                || !app.IsActive
                || (app.TenantId.HasValue && app.TenantId != principalTenantId)
            )
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }
        }

        return Result.Success();
    }
}
