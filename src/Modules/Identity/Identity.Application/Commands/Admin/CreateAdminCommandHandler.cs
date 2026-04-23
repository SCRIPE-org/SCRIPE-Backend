using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for create admin command — supports two modes:
/// 1. Email invitation (SendSetupEmail=true): Generates setup token, sends email, blocks login until activated
/// 2. Manual password (SendSetupEmail=false): Uses provided password, optionally forces change on first login
/// </summary>
public sealed class CreateAdminCommandHandler : ICommandHandler<CreateAdminCommand, string>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserGroupRepository _userGroupRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly IEmailQueue _emailQueue;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly ILogger<CreateAdminCommandHandler> _logger;
    private readonly ILocalizer _l;

    public CreateAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserGroupRepository userGroupRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ITenantPasswordValidator passwordValidator,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        IEmailQueue emailQueue,
        ITenantUrlResolver urlResolver,
        ILogger<CreateAdminCommandHandler> logger,
        ILocalizer localizer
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
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _emailQueue = emailQueue;
        _urlResolver = urlResolver;
        _logger = logger;
        _l = localizer;
    }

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

        // ===== ENFORCE TENANT SETTINGS =====

        // Only validate password against tenant policies in manual mode
        if (!request.SendSetupEmail)
        {
            var passwordResult = await _passwordValidator.ValidateAsync(
                request.Password!,
                request.TenantId,
                ct
            );
            if (passwordResult.IsFailure)
            {
                return Error.Validation(passwordResult.Error.Message);
            }
        }

        // 🔒 SECURITY: ENFORCE SCOPE & QUOTA
        if (request.TenantId.HasValue)
        {
            // 1. Verify Scope Access (Can I create in this tenant?)
            // System admins (TenantId=null) can create anywhere, but we still check data scope if restricted
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "admins.create",
                ct
            );

            // If accessibleTenantIds is null, it means ALL tenants (Super Admin with global scope)
            if (
                accessibleTenantIds != null
                && !accessibleTenantIds.Contains(request.TenantId.Value)
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }

            // 2. Block admin creation if tenant is suspended
            var targetTenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (targetTenant != null && targetTenant.IsSuspended)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, _l["auth.tenantSuspended"]);
            }
        }

        // ===== VALIDATE ALL ROLES EXIST =====

        var roleIds = new List<Guid>();
        if (request.RoleIds != null)
        {
            foreach (var encryptedRoleId in request.RoleIds)
            {
                var roleId = _idEncryption.Decrypt(encryptedRoleId);
                var role = await _roleRepository.GetByIdAsync(roleId, ct);
                if (role == null)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
                }
                roleIds.Add(roleId);
            }
        }

        // ===== VALIDATE ALL GROUPS EXIST =====

        var groupIds = new List<Guid>();
        if (request.UserGroupIds != null)
        {
            foreach (var encryptedGroupId in request.UserGroupIds)
            {
                var groupId = _idEncryption.Decrypt(encryptedGroupId);
                var group = await _userGroupRepository.GetByIdAsync(groupId, ct);
                if (group == null)
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("userGroup"));
                }
                groupIds.Add(groupId);
            }
        }

        // ===== VALIDATE USERNAME =====

        // Build tenant code prefix
        string prefix = "system";
        Identity.Domain.Entities.Tenant? resolvedTenant = null;
        if (request.TenantId.HasValue)
        {
            resolvedTenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (resolvedTenant != null)
                prefix = resolvedTenant.Code;
        }
        var username = $"{prefix}_{request.Username}";

        if (await _adminRepository.UsernameExistsAsync(username, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.username"] }]
            );
        }

        // ===== VALIDATE EMAIL UNIQUENESS (scoped to same tenant) =====

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var existingByEmail = await _adminRepository.GetByEmailAsync(request.Email, ct);
            if (existingByEmail != null && existingByEmail.TenantId == request.TenantId)
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l["validation.unique", new { field = _l["fields.email"] }]
                );
            }
        }

        try
        {
            await _unitOfWork.BeginTransactionAsync(ct);

            // 2. Re-check admin quota inside the transaction
            if (request.TenantId.HasValue)
            {
                var quotaResult = await _quotaService.CanCreateAdminAsync(
                    request.TenantId.Value,
                    ct
                );
                if (quotaResult.IsFailure)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                    return Error.Validation(quotaResult.Error.Message);
                }
            }

            // ===== CREATE ADMIN =====

            // Determine password hash and activation state based on mode
            string passwordHash;
            bool isAccountActivated;
            bool mustChangePassword;
            string? setupTokenHash = null;
            DateTime? setupTokenExpiry = null;
            string? rawSetupToken = null;

            if (request.SendSetupEmail)
            {
                // === EMAIL INVITATION MODE ===
                // Generate unknowable password (blocks login until account setup)
                var randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
                passwordHash = _passwordHasher.Hash(randomPassword);
                isAccountActivated = false;
                mustChangePassword = false; // They'll set their own password via setup link

                // Generate setup token
                rawSetupToken = GenerateSecureToken();
                setupTokenHash = HashToken(rawSetupToken);
                setupTokenExpiry = DateTime.UtcNow.AddHours(24);
            }
            else
            {
                // === MANUAL PASSWORD MODE ===
                passwordHash = _passwordHasher.Hash(request.Password!);
                isAccountActivated = true;
                mustChangePassword = request.MustChangePassword;
            }

            var admin = Identity.Domain.Entities.Admin.Create(
                id: Guid.NewGuid(),
                username: username,
                passwordHash: passwordHash,
                email: request.Email,
                tenantId: request.TenantId,
                isAccountActivated: isAccountActivated,
                mustChangePassword: mustChangePassword,
                firstName: request.FirstName,
                lastName: request.LastName,
                phoneNumber: request.PhoneNumber,
                notes: request.Notes,
                accountSetupTokenHash: setupTokenHash,
                accountSetupTokenExpiry: setupTokenExpiry,
                passwordLastChanged: request.SendSetupEmail ? null : DateTime.UtcNow
            );

            // ===== ASSIGN ALL ROLES =====

            foreach (var roleId in roleIds)
            {
                admin.AssignRole(roleId, request.TenantId, inheritToChildren: true);
            }

            // ===== ASSIGN ALL GROUPS =====
            foreach (var groupId in groupIds)
            {
                admin.AssignUserGroup(groupId);
            }

            await _adminRepository.AddAsync(admin, ct);
            await _unitOfWork.CommitTransactionAsync(ct);

            // Notify quota counter system of the new admin
            if (request.TenantId.HasValue)
                await _quotaService.OnResourceCreatedAsync(request.TenantId.Value, "admin", ct);

            // ===== QUEUE SETUP EMAIL (after commit, resilient background processing) =====
            if (request.SendSetupEmail && rawSetupToken != null && !string.IsNullOrWhiteSpace(request.Email))
            {
                try
                {
                    var setupPath = $"setup-account?token={Uri.EscapeDataString(rawSetupToken)}";
                    string accountSetupUrl;

                    if (resolvedTenant != null)
                    {
                        // Tenant admin — use tenant-specific URL
                        accountSetupUrl = await _urlResolver.GetTenantUrlAsync(
                            resolvedTenant.Id, resolvedTenant.Code, setupPath, ct);
                    }
                    else
                    {
                        // System admin — use platform root URL
                        accountSetupUrl = _urlResolver.GetPlatformUrl(setupPath);
                    }

                    var tenantName = resolvedTenant?.Name ?? "NEXORA Platform";

                    await _emailQueue.QueueEmailAsync(
                        new EmailMessage(
                            To: request.Email.Trim().ToLowerInvariant(),
                            Subject: "Account setup",
                            Body: string.Empty,
                            IsHtml: true,
                            TemplateName: "AccountSetup",
                            TemplateData: new Dictionary<string, string>
                            {
                                { "TenantName", tenantName },
                                { "Username", username },
                                { "SetupUrl", accountSetupUrl },
                                { "ExpiryHours", "24" },
                            }
                        ),
                        ct
                    );

                    _logger.LogInformation(
                        "Queued account setup email to {Email} for admin {AdminId}",
                        request.Email, admin.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Failed to queue account setup email to {Email} for admin {AdminId}",
                        request.Email, admin.Id);
                }
            }

            return _idEncryption.Encrypt(admin.Id);
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
