using AstraFlow.Assertions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests verifying tenant isolation when linking external identity providers to admin and user accounts.
/// </summary>
public sealed class ExternalAccountLinkingTests
{
    private readonly IExternalLoginRepository _externalLoginRepo =
        Substitute.For<IExternalLoginRepository>();
    private readonly IIdentityProviderRepository _idpRepo =
        Substitute.For<IIdentityProviderRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserRepository _adminRepo = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _userRepo =
        Substitute.For<ICustomerAccountRepository>();

    /// <summary>
    /// Verifies admins cannot link external identity providers owned by a different tenant.
    /// </summary>
    [Fact]
    public async Task LinkAdminExternalAccount_ShouldFail_WhenIdpBelongsToDifferentTenant()
    {
        var adminId = Guid.NewGuid();
        var adminTenantId = Guid.NewGuid();
        var idpTenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "admin",
            TenantId = adminTenantId,
        };

        var idp = new IdentityProvider
        {
            Id = idpId,
            Name = "Corporate Okta",
            Slug = "corporate-okta",
            Protocol = "oidc",
            TenantId = idpTenantId,
            EnabledForAdmins = true,
        };

        _idpRepo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(idp);
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var handler = new LinkUserExternalAccountCommandHandler(
            _externalLoginRepo,
            _idpRepo,
            _unitOfWork,
            _adminRepo
        );

        var command = new LinkUserExternalAccountCommand(
            adminId,
            idpId,
            "Corporate Okta",
            "okta-sub-123",
            "admin@corp.com",
            "Corporate Admin"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Contain("belonging to another tenant");
    }

    /// <summary>
    /// Verifies admins can link external identity providers owned by their own tenant.
    /// </summary>
    [Fact]
    public async Task LinkAdminExternalAccount_ShouldSucceed_WhenIdpBelongsToSameTenant()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "admin",
            TenantId = tenantId,
        };

        var idp = new IdentityProvider
        {
            Id = idpId,
            Name = "Club Okta",
            Slug = "club-okta",
            Protocol = "oidc",
            TenantId = tenantId,
            EnabledForAdmins = true,
        };

        _idpRepo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(idp);
        _adminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _externalLoginRepo
            .GetByProviderAsync("Club Okta", "okta-sub-123", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);

        var handler = new LinkUserExternalAccountCommandHandler(
            _externalLoginRepo,
            _idpRepo,
            _unitOfWork,
            _adminRepo
        );

        var command = new LinkUserExternalAccountCommand(
            adminId,
            idpId,
            "Club Okta",
            "okta-sub-123",
            "admin@club.com",
            "Club Admin"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProviderName.Should().Be("Club Okta");
        result.Value.Email.Should().Be("admin@club.com");
        await _externalLoginRepo
            .Received(1)
            .AddAsync(Arg.Any<ExternalLogin>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies admins can link global external identity providers not scoped to a single tenant.
    /// </summary>
    [Fact]
    public async Task LinkAdminExternalAccount_ShouldSucceed_WhenIdpIsGlobal()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var idp = new IdentityProvider
        {
            Id = idpId,
            Name = "Google",
            Slug = "google",
            Protocol = "oauth2",
            TenantId = null, // Global built-in provider
            EnabledForAdmins = true,
        };

        _idpRepo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(idp);
        _externalLoginRepo
            .GetByProviderAsync("Google", "google-sub-456", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);

        var handler = new LinkUserExternalAccountCommandHandler(
            _externalLoginRepo,
            _idpRepo,
            _unitOfWork,
            _adminRepo
        );

        var command = new LinkUserExternalAccountCommand(
            adminId,
            idpId,
            "Google",
            "google-sub-456",
            "admin@gmail.com",
            "Google Admin"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProviderName.Should().Be("Google");
    }

    /// <summary>
    /// Verifies end users cannot link external identity providers owned by another tenant.
    /// </summary>
    [Fact]
    public async Task LinkUserExternalAccount_ShouldFail_WhenIdpBelongsToDifferentTenant()
    {
        var userId = Guid.NewGuid();
        var userTenantId = Guid.NewGuid();
        var idpTenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var user = new CustomerAccount
        {
            Id = userId,
            Username = "athlete",
            TenantId = userTenantId,
        };

        var idp = new IdentityProvider
        {
            Id = idpId,
            Name = "Rival Club Azure AD",
            Slug = "rival-club-azure",
            Protocol = "oidc",
            TenantId = idpTenantId,
            EnabledForCustomerAccounts = true,
        };

        _idpRepo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(idp);
        _userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var handler = new LinkCustomerAccountExternalAccountCommandHandler(
            _externalLoginRepo,
            _idpRepo,
            _unitOfWork,
            _userRepo
        );

        var command = new LinkCustomerAccountExternalAccountCommand(
            userId,
            idpId,
            "Rival Club Azure AD",
            "azure-sub-789",
            "athlete@rival.com",
            "Rival Athlete"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Contain("belonging to another tenant");
    }

    /// <summary>
    /// Verifies end users can link external identity providers owned by their own tenant.
    /// </summary>
    [Fact]
    public async Task LinkUserExternalAccount_ShouldSucceed_WhenIdpBelongsToSameTenant()
    {
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var idpId = Guid.NewGuid();

        var user = new CustomerAccount
        {
            Id = userId,
            Username = "athlete",
            TenantId = tenantId,
        };

        var idp = new IdentityProvider
        {
            Id = idpId,
            Name = "Academy Azure AD",
            Slug = "academy-azure",
            Protocol = "oidc",
            TenantId = tenantId,
            EnabledForCustomerAccounts = true,
        };

        _idpRepo.GetByIdAsync(idpId, Arg.Any<CancellationToken>()).Returns(idp);
        _userRepo.GetByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        _externalLoginRepo
            .GetByProviderAsync("Academy Azure AD", "azure-sub-789", Arg.Any<CancellationToken>())
            .Returns((ExternalLogin?)null);

        var handler = new LinkCustomerAccountExternalAccountCommandHandler(
            _externalLoginRepo,
            _idpRepo,
            _unitOfWork,
            _userRepo
        );

        var command = new LinkCustomerAccountExternalAccountCommand(
            userId,
            idpId,
            "Academy Azure AD",
            "azure-sub-789",
            "athlete@academy.com",
            "Academy Athlete"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ProviderName.Should().Be("Academy Azure AD");
    }
}
