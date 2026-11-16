using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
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

        var admin = new Admin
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
        _ctx.SovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminPreference { Id = Guid.NewGuid(), AdminId = adminId });
        _ctx.SovereignRepo
            .GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AdminClubMembershipReadModel>());

        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        customFieldService
            .GetFieldsForSetupAsync("identity.admin", adminId, tenantId, Arg.Any<CancellationToken>())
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

        var dossierResult = await queryHandler.Handle(new GetAccountDossierQuery(), CancellationToken.None);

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
                Arg.Is<IReadOnlyDictionary<string, object?>>(d => d.ContainsKey("executive_department")),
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
        var admin = new Admin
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
        var admin = new Admin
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

        _ctx.SudoService
            .ValidateCurrentSessionElevationAsync(adminId, null, Arg.Any<CancellationToken>())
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
        await _ctx.NotificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(s => s.Contains("Verified Account Identifier Updated")),
                Arg.Is<string>(s => s.Contains("alex.executive@al-ahly.org") && s.Contains("alex.executive")),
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
}
