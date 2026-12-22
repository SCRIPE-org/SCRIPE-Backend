using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Queries.Account;
using Identity.Application.Queries.IdentityContext;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Unit tests covering Account Dossier reads, custom-field validation, and identifier updates.
/// </summary>
public sealed class SovereignAccountDossierAndPlanTests
{
    private readonly SovereignAccountTestContext _ctx = new();

    /// <summary>
    /// Verifies Dossier read/update roundtrip with dynamic custom fields and concurrency token exposure.
    /// </summary>
    [Fact]
    public async Task GetAccountDossier_And_UpdateAccountDossier_ShouldReadAndSaveDynamicCustomFields()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _ctx.CurrentUser.Id.Returns(adminId);

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "admin.ahly",
            Email = "admin@ahly.com",
            FirstName = "Mahmoud",
            LastName = "El-Khatib",
            PasswordHash = "hash",
            IsAccountActivated = true,
        };
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new UserPreference { Id = Guid.NewGuid(), AdminId = adminId });
        _ctx.SovereignRepo.GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AdminClubMembershipReadModel>());

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .GetFieldsForSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<SetupCustomFieldDto>
                {
                    new(
                        "executive_department",
                        "Executive Department",
                        "الإدارة التنفيذية",
                        null,
                        null,
                        "text",
                        false,
                        0,
                        null,
                        null,
                        1,
                        "Commercial Operations"
                    ),
                }
            );
        customFieldService
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<IReadOnlyDictionary<string, object?>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var queryHandler = new GetAccountDossierQueryHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.Mapper,
            _ctx.Localizer,
            customFieldService
        );

        var dossierResult = await queryHandler.Handle(
            new GetAccountDossierQuery(),
            CancellationToken.None
        );

        Assert.True(dossierResult.IsSuccess);
        Assert.True(dossierResult.Value.IsEmailVerified);
        Assert.Equal(admin.RowVersion, dossierResult.Value.RowVersion);
        Assert.Contains(dossierResult.Value.CustomFields, f => f.Key == "executive_department");

        var updateHandler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.Cache,
            customFieldService
        );
        var updateResult = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Mahmoud",
                LastName: "El-Khatib",
                PhoneNumber: "+201000000001",
                CustomFields: new Dictionary<string, object?>
                {
                    ["executive_department"] = "Executive Board & Strategy",
                }
            ),
            CancellationToken.None
        );

        Assert.True(updateResult.IsSuccess);
        await customFieldService
            .Received(1)
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Is<IReadOnlyDictionary<string, object?>>(d =>
                    d.ContainsKey("executive_department")
                ),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies Dossier updates fail cleanly when required custom field validation fails.
    /// </summary>
    [Fact]
    public async Task UpdateAccountDossier_ShouldFail_WhenRequiredCustomFieldValidationFails()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "admin.ahly",
            Email = "admin@ahly.com",
            FirstName = "Mahmoud",
            LastName = "El-Khatib",
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .SaveFieldsFromSetupAsync(
                "identity.admin",
                adminId,
                tenantId,
                Arg.Any<IReadOnlyDictionary<string, object?>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure(
                    new Error(
                        "CustomFields.Required",
                        "Required custom field 'executive_department' cannot be empty.",
                        ErrorType.Validation
                    )
                )
            );

        var updateHandler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.Cache,
            customFieldService
        );

        var result = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Mahmoud",
                LastName: "El-Khatib",
                PhoneNumber: "+201000000001",
                CustomFields: new Dictionary<string, object?> { ["executive_department"] = "" }
            ),
            CancellationToken.None
        );

        Assert.True(result.IsFailure);
        Assert.Equal("CustomFields.Required", result.Error.Code);
    }

    /// <summary>
    /// Verifies changing email or username updates dossier identity fields and sends a security notification.
    /// </summary>
    [Fact]
    public async Task UpdateAccountDossier_ShouldUpdateEmailAndUsername_AndDispatchSecurityNotification()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "alex.morgan",
            Email = "alex.morgan@al-ahly.org",
            FirstName = "Alex",
            LastName = "Morgan",
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var unElevatedHandler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.Cache,
            customFieldService: null,
            notificationService: _ctx.NotificationService
        );

        var blockedResult = await unElevatedHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Alex",
                LastName: "Morgan",
                PhoneNumber: "+20 100 555 0199",
                Email: "alex.executive@al-ahly.org",
                Username: "alex.executive"
            ),
            CancellationToken.None
        );

        Assert.True(blockedResult.IsFailure);
        Assert.Equal("Identity.SudoRequired", blockedResult.Error.Code);

        _ctx.SudoService.ValidateCurrentSessionElevationAsync(
                adminId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    IsValid: true,
                    FailureCode: null,
                    FailureMessage: null,
                    MethodUsed: "totp",
                    ExpiresAtUtc: DateTime.UtcNow.AddMinutes(15)
                )
            );

        var updateHandler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.Cache,
            customFieldService: null,
            notificationService: _ctx.NotificationService,
            sudoService: _ctx.SudoService
        );

        var result = await updateHandler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                FirstName: "Alex",
                LastName: "Morgan",
                PhoneNumber: "+20 100 555 0199",
                Email: "alex.executive@al-ahly.org",
                Username: "alex.executive"
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Equal("alex.executive@al-ahly.org", admin.Email);
        Assert.Equal("alex.executive", admin.Username);
        await _ctx
            .NotificationService.Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Verified Account Identifier Updated")),
                Arg.Is<string>(s =>
                    s.Contains("alex.executive@al-ahly.org") && s.Contains("alex.executive")
                ),
                NotificationType.Warning,
                NotificationTarget.User,
                adminId,
                tenantId,
                NotificationCategory.Security,
                "/account/dossier",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies duplicate email or username returns Conflict before database commit
    /// and verifies OTP code when <see cref="IOtpService"/> is configured.
    /// </summary>
    [Fact]
    public async Task UpdateAccountDossier_ShouldRejectDuplicatesAndVerifyOtp_WhenIdentityChanges()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "alex.morgan",
            Email = "alex.morgan@al-ahly.org",
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SudoService.ValidateCurrentSessionElevationAsync(
                adminId,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SudoValidationOutcome(
                    IsValid: true,
                    FailureCode: null,
                    FailureMessage: null,
                    MethodUsed: "totp",
                    ExpiresAtUtc: DateTime.UtcNow.AddMinutes(15)
                )
            );

        var otpService = Substitute.For<IOtpService>();
        var handler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            _ctx.Cache,
            customFieldService: null,
            notificationService: _ctx.NotificationService,
            sudoService: _ctx.SudoService,
            otpService: otpService
        );

        _ctx.AdminRepo.GetByEmailAsync("taken@al-ahly.org", tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Email = "taken@al-ahly.org",
                    Username = "other",
                    PasswordHash = "x",
                }
            );

        var emailConflict = await handler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                null,
                null,
                null,
                Email: "taken@al-ahly.org",
                VerificationOtpCode: "123456"
            ),
            CancellationToken.None
        );
        Assert.True(emailConflict.IsFailure);
        Assert.Equal("Identity.EmailAlreadyExists", emailConflict.Error.Code);

        _ctx.AdminRepo.UsernameExistsAsync("taken.user", adminId, Arg.Any<CancellationToken>())
            .Returns(true);

        var usernameConflict = await handler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                null,
                null,
                null,
                Username: "taken.user",
                VerificationOtpCode: "123456"
            ),
            CancellationToken.None
        );
        Assert.True(usernameConflict.IsFailure);
        Assert.Equal("Identity.UsernameAlreadyExists", usernameConflict.Error.Code);

        otpService
            .VerifyOtpAsync(
                "alex.morgan@al-ahly.org",
                "000000",
                OtpPurpose.EmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(false, "Invalid verification code", 2));

        var badOtp = await handler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                null,
                null,
                null,
                Username: "new.handle",
                VerificationOtpCode: "000000"
            ),
            CancellationToken.None
        );
        Assert.True(badOtp.IsFailure);
        Assert.Equal("Identity.InvalidVerificationOtp", badOtp.Error.Code);

        otpService
            .VerifyOtpAsync(
                "alex.new@al-ahly.org",
                "654321",
                OtpPurpose.EmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));

        var okResult = await handler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                null,
                null,
                null,
                Email: "alex.new@al-ahly.org",
                VerificationOtpCode: "654321"
            ),
            CancellationToken.None
        );
        Assert.True(okResult.IsSuccess);
        Assert.Equal("alex.new@al-ahly.org", admin.Email);
    }

    /// <summary>
    /// Verifies <see cref="SendAccountDossierVerificationCommandHandler"/> resolves the authenticated
    /// administrator directly and supports both current-email and target-email verification OTPs.
    /// </summary>
    [Fact]
    public async Task SendAccountDossierVerification_ShouldSendOtpForAdminAndRejectDuplicateTargetEmail()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "alex.morgan",
            Email = "alex.morgan@al-ahly.org",
            FirstName = "Alex",
            IsActive = true,
            IsAccountActivated = true,
            PasswordHash = "hash",
        };
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var otpService = Substitute.For<IOtpService>();
        otpService
            .CanSendOtpAsync(
                Arg.Any<string>(),
                OtpPurpose.EmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpSendCheckResult(true, null, null, 3));
        otpService
            .GenerateOtpAsync(
                null,
                adminId,
                "alex.morgan@al-ahly.org",
                null,
                OtpPurpose.EmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns("654321");

        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);

        var handler = new SendAccountDossierVerificationCommandHandler(
            _ctx.AdminRepo,
            otpService,
            emailSender,
            _ctx.Localizer,
            Substitute.For<ILogger<SendAccountDossierVerificationCommandHandler>>()
        );

        // Username mode uses admin's real DB email even when account is already activated/verified.
        var usernameOtpResult = await handler.Handle(
            new SendAccountDossierVerificationCommand(adminId, TargetEmail: null, Mode: "username"),
            CancellationToken.None
        );
        Assert.True(usernameOtpResult.IsSuccess);
        Assert.True(usernameOtpResult.Value.Sent);
        await emailSender
            .Received(1)
            .SendTemplatedEmailAsync(
                "alex.morgan@al-ahly.org",
                "EmailVerification",
                Arg.Is<IDictionary<string, string>>(d => d["Code"] == "654321"),
                Arg.Any<CancellationToken>()
            );

        // Email mode rejects duplicate email owned by another admin in same workspace.
        _ctx.AdminRepo.GetByEmailAsync("taken@al-ahly.org", tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Email = "taken@al-ahly.org",
                    Username = "other",
                    PasswordHash = "x",
                }
            );

        var duplicateTargetResult = await handler.Handle(
            new SendAccountDossierVerificationCommand(
                adminId,
                TargetEmail: "taken@al-ahly.org",
                Mode: "email"
            ),
            CancellationToken.None
        );
        Assert.True(duplicateTargetResult.IsFailure);
        Assert.Equal("Identity.EmailAlreadyExists", duplicateTargetResult.Error.Code);
    }

    [Fact]
    public void NeutralIdentityContractAliases_ExposeAndPreferNeutralFieldsWithBackwardsCompat()
    {
        var dossier = new AccountDossierDto(
            AdminId: "enc-admin",
            Username: "ops.lead",
            Email: "ops@acme.io",
            IsEmailVerified: true,
            FirstName: "Laila",
            LastName: "Hassan",
            PhoneNumber: null,
            ProfileImageUrl: null,
            StaffCode: "EMP-12",
            Bio: null,
            ClubAffiliation: "Acme Logistics",
            ActiveBranchName: "HQ",
            IsAvailableForOperations: true,
            OperatingTimezone: "UTC",
            CreatedAtUtc: DateTime.UtcNow,
            LastLoginAtUtc: null,
            ClubMemberships:
            [
                new AccountClubMembershipDto(
                    "m1",
                    "t1",
                    "Acme Logistics",
                    "acme",
                    "enterprise-core",
                    "Admin",
                    true,
                    DateTime.UtcNow
                ),
            ],
            CustomFields: []
        );

        Assert.Equal("Acme Logistics", dossier.OrganizationAffiliation);
        Assert.Same(dossier.ClubMemberships, dossier.OrganizationMemberships);

        var dossierJson = JsonSerializer.Serialize(dossier);
        Assert.Contains("\"OrganizationAffiliation\":\"Acme Logistics\"", dossierJson);
        Assert.Contains("\"ClubAffiliation\":\"Acme Logistics\"", dossierJson);
        Assert.Contains("\"OrganizationMemberships\":", dossierJson);
        Assert.Contains("\"ClubMemberships\":", dossierJson);

        var adminResp = new UserResponse(
            "a1",
            "ops",
            "Laila",
            "Hassan",
            null,
            "ops@acme.io",
            null,
            true,
            null,
            DateTime.UtcNow,
            null,
            null,
            [],
            [],
            "t1",
            "Acme",
            false,
            false,
            true,
            false,
            ClubAffiliation: "Acme Corp"
        );
        Assert.Equal("Acme Corp", adminResp.OrganizationAffiliation);

        var dossierUpdateReq = new UpdateAccountDossierRequest(
            FirstName: "Laila",
            LastName: "Hassan",
            PhoneNumber: null,
            ClubAffiliation: "Legacy Corp"
        )
        {
            OrganizationAffiliation = "Neutral Corp",
        };
        Assert.Equal("Neutral Corp", dossierUpdateReq.ResolveOrganizationAffiliation());

        var legacyOnlyReq = new UpdateAccountDossierRequest(
            FirstName: "Laila",
            LastName: "Hassan",
            PhoneNumber: null,
            ClubAffiliation: "Legacy Only"
        );
        Assert.Equal("Legacy Only", legacyOnlyReq.ResolveOrganizationAffiliation());

        var settingsResp = new TenantSettingsResponse
        {
            VenueOperatorScopeMode = VenueOperatorScopeMode.Restricted,
        };
        Assert.Equal(VenueOperatorScopeMode.Restricted, settingsResp.OperationalScopeMode);

        var settingsReq = new UpdateTenantSettingsRequest
        {
            VenueOperatorScopeMode = VenueOperatorScopeMode.TenantWide,
            OperationalScopeMode = VenueOperatorScopeMode.Restricted,
        };
        Assert.Equal(VenueOperatorScopeMode.Restricted, settingsReq.ResolveOperationalScopeMode());
    }

    [Fact]
    public async Task DeviceLifecycleHandlers_SupportNonAdminPrincipalWithoutSyntheticAdminClaim()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.IsAdmin.Returns(false);
        currentUser.ClaimTenantId.Returns(tenantId);

        var devicesRepo = Substitute.For<IDeviceRegistrationRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        DeviceRegistration? persisted = null;
        devicesRepo
            .AddAsync(Arg.Do<DeviceRegistration>(d => persisted = d), Arg.Any<CancellationToken>())
            .Returns(ci => ci.Arg<DeviceRegistration>());

        var registerHandler = new RegisterDeviceCommandHandler(devicesRepo, uow, currentUser, ids);
        var regResult = await registerHandler.Handle(
            new RegisterDeviceCommand("dev-001", "Pixel 9", "Android", "push-tok"),
            CancellationToken.None
        );

        Assert.True(regResult.IsSuccess);
        Assert.NotNull(persisted);
        Assert.Null(persisted!.UserId);
        Assert.Equal(userId, persisted.CustomerAccountId);

        devicesRepo
            .GetActiveForCustomerAccountAsync(userId, Arg.Any<CancellationToken>())
            .Returns([persisted]);

        var queryHandler = new GetRegisteredDevicesQueryHandler(devicesRepo, currentUser, ids);
        var listResult = await queryHandler.Handle(
            new GetRegisteredDevicesQuery(),
            CancellationToken.None
        );

        Assert.True(listResult.IsSuccess);
        Assert.Single(listResult.Value);
        await devicesRepo
            .DidNotReceive()
            .GetActiveForAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
