using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class ManualSetupAdminCommandHandlerTests
{
    private const string EncryptedId = "encrypted-admin-id";
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IAccountRevocationCache _revocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions =
        Substitute.For<IAuditHubSubscriptionRegistry>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ManualSetupAdminCommandHandler _handler;

    public ManualSetupAdminCommandHandlerTests()
    {
        _idEncryption.TryDecrypt(EncryptedId).Returns(_adminId);
        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.reset_password", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        _handler = new ManualSetupAdminCommandHandler(
            _adminRepository,
            _idEncryption,
            _passwordHasher,
            _passwordValidator,
            _unitOfWork,
            _dataScopeService,
            _auditService,
            _refreshTokenRepository,
            _revocationCache,
            _auditHubSubscriptions,
            _localizer
        );
    }

    [Fact]
    public async Task Handle_ShouldRevokeAuditSubscriptions_WhenCutoffCacheFailsAfterSetupIsSaved()
    {
        var admin = new Admin
        {
            Id = _adminId,
            Username = "admin",
            Email = "admin@example.com",
            PasswordHash = "old-hash",
            IsAccountActivated = false,
            AdminRoles = [],
        };
        _adminRepository.GetWithRolesAsync(_adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _passwordHasher.Hash("NewPassword@123").Returns("new-hash");
        _revocationCache
            .MarkRevokedAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Cache unavailable")));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(
                new ManualSetupAdminCommand(
                    EncryptedId,
                    "NewPassword@123",
                    "NewPassword@123",
                    MustChangePassword: true
                ),
                CancellationToken.None
            )
        );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _auditHubSubscriptions.Received(1).RequestAdminRevocation(_adminId);
    }
}
