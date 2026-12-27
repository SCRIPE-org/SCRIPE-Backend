using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.ValidateOidcTokenPrincipal;

/// <summary>
/// Re-validates the live database status of an OIDC principal (User or CustomerAccount), its owning tenant,
/// and the calling <c>OAuthApplication</c> during <c>/connect/token</c> code/refresh exchanges.
/// </summary>
public sealed class ValidateOidcTokenPrincipalQueryHandler
    : IRequestHandler<ValidateOidcTokenPrincipalQuery, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IOAuthApplicationRepository _oauthApplicationRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="ValidateOidcTokenPrincipalQueryHandler"/>.
    /// </summary>
    public ValidateOidcTokenPrincipalQueryHandler(
        IUserRepository userRepository,
        ICustomerAccountRepository customerAccountRepository,
        ITenantRepository tenantRepository,
        IOAuthApplicationRepository oauthApplicationRepository,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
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

        if (request.IsOperationalUser)
        {
            var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(request.SubjectId, ct);
            if (operationalUser is null || operationalUser.IsDeleted || !operationalUser.IsActive || !operationalUser.IsAccountActivated)
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            if (operationalUser.LockoutEnd.HasValue && operationalUser.LockoutEnd > now)
            {
                return Result.Failure(
                    Error.Unauthorized(
                        ErrorCodes.AccountLocked,
                        AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                            _l,
                            operationalUser.LockoutEnd
                        )
                    )
                );
            }

            if (operationalUser.TenantId.HasValue)
            {
                if (
                    (
                        operationalUser.Tenant is not null
                        && (
                            operationalUser.Tenant.IsSuspended
                            || !operationalUser.Tenant.IsActive
                            || operationalUser.Tenant.IsDeleted
                        )
                    ) || !await _tenantRepository.IsActiveTenantAsync(operationalUser.TenantId.Value, ct)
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

            principalTenantId = operationalUser.TenantId;
        }
        else
        {
            var customerAccount = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                request.SubjectId,
                ct
            );
            if (
                customerAccount is null
                || customerAccount.IsDeleted
                || !customerAccount.IsActive
                || !customerAccount.IsAccountActivated
            )
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }

            if (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > now)
            {
                return Result.Failure(
                    Error.Unauthorized(
                        ErrorCodes.AccountLocked,
                        AccountLockoutRecordingHelper.FormatAccountLockedMessage(
                            _l,
                            customerAccount.LockoutEnd
                        )
                    )
                );
            }

            if (
                customerAccount.TenantId == Guid.Empty
                || (
                    customerAccount.Tenant is not null
                    && (
                        customerAccount.Tenant.IsSuspended
                        || !customerAccount.Tenant.IsActive
                        || customerAccount.Tenant.IsDeleted
                    )
                )
                || !await _tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, ct)
            )
            {
                return Result.Failure(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.tenantSuspended"])
                );
            }

            principalTenantId = customerAccount.TenantId;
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
