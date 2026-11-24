using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for create admin command — supports two modes:
/// 1. Email invitation (SendSetupEmail=true): Generates setup token, sends email, blocks login until activated
/// 2. Manual password (SendSetupEmail=false): Uses provided password, optionally forces change on first login
/// </summary>
public sealed partial class CreateAdminCommandHandler
    : IRequestHandler<CreateAdminCommand, Result<string>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserGroupRepository _userGroupRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly TenancySettings _tenancySettings;
    private readonly ILogger<CreateAdminCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IEmailQueue? _emailQueue;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateAdminCommandHandler"/> class.
    /// </summary>
    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserGroupRepository userGroupRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ITenantPasswordValidator passwordValidator,
        IPasswordMutationService passwordMutationService,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IOptions<TenancySettings> tenancySettings,
        ILogger<CreateAdminCommandHandler> logger,
        ILocalizer localizer,
        IEmailQueue? emailQueue = null
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userGroupRepository = userGroupRepository;
        _tenantRepository = tenantRepository;
        _passwordHasher = passwordHasher;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _passwordValidator = passwordValidator;
        _passwordMutationService = passwordMutationService;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _tenancySettings = tenancySettings.Value;
        _logger = logger;
        _l = localizer;
        _emailQueue = emailQueue;
    }

    /// <summary>
    /// Validates inputs, enforces scope and role/group guards, provisions the admin, and schedules a setup email.
    /// </summary>
    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // ===== VALIDATE AT LEAST ONE ROLE OR GROUP =====

        if (
            (request.RoleIds == null || request.RoleIds.Count == 0)
            && (request.UserGroupIds == null || request.UserGroupIds.Count == 0)
        )
        {
            return Error.Validation(ErrorCodes.Required, _l["validation.atLeastOneRoleOrGroup"]);
        }

        if (request.SendSetupEmail && string.IsNullOrWhiteSpace(request.Email))
        {
            return Error.Validation(
                ErrorCodes.Required,
                _l["validation.required", new { field = _l["fields.email"] }]
            );
        }

        // ===== ENFORCE TENANT SETTINGS =====

        var validationResult = await ValidateScopeAndAssignmentsAsync(request, ct);
        if (validationResult.IsFailure)
            return validationResult.Error;

        var (roleIds, groupIds, username, resolvedTenant) = validationResult.Value;

        // Only validate password against tenant policies in manual mode
        if (!request.SendSetupEmail)
        {
            var passwordContext = new PasswordValidationContext(
                TenantId: request.TenantId,
                Email: request.Email,
                Username: username,
                FirstName: request.FirstName,
                LastName: request.LastName,
                TenantName: resolvedTenant?.Name,
                TenantCode: resolvedTenant?.Code
            );
            var passwordResult =
                await _passwordValidator.ValidateAsync(
                    request.Password!,
                    request.TenantId,
                    passwordContext,
                    ct
                )
                ?? await _passwordValidator.ValidateAsync(
                    request.Password!,
                    request.TenantId,
                    ct
                );
            if (passwordResult.IsFailure)
            {
                return Error.Validation(passwordResult.Error.Code, passwordResult.Error.Message);
            }
        }

        var persistResult = await PersistAdminInTransactionAsync(
            request,
            roleIds,
            groupIds,
            username,
            ct
        );
        if (persistResult.IsFailure)
            return persistResult.Error;

        var (encryptedAdminId, admin, rawSetupToken) = persistResult.Value;

        // Notify quota counter system of the new admin (outside transaction, after commit)
        if (request.TenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(request.TenantId.Value, "admin", ct);

        if (
            request.SendSetupEmail
            && rawSetupToken != null
            && !string.IsNullOrWhiteSpace(request.Email)
        )
        {
            await QueueSetupEmailAsync(
                request.Email,
                username,
                admin.Id,
                rawSetupToken,
                resolvedTenant,
                ct
            );
        }

        return encryptedAdminId;
    }
}
