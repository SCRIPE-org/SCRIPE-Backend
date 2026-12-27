using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.IdentityProvider;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class CreateIdentityProviderCommandHandlerTests
{
    private readonly IIdentityProviderRepository _repository =
        Substitute.For<IIdentityProviderRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    private readonly CreateIdentityProviderCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public CreateIdentityProviderCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _currentUser.TenantId.Returns(_tenantId);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(ci.Arg<CancellationToken>())
            );
        _handler = new CreateIdentityProviderCommandHandler(
            _repository,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _localizer,
            _quotaService,
            _featureChecker
        );
    }

    private static CreateIdentityProviderCommand CreateCommand() =>
        new(
            Name: "Okta",
            Slug: "okta",
            Protocol: "oidc",
            Authority: "https://okta.example.com",
            AuthorizationEndpoint: null,
            TokenEndpoint: null,
            UserInformationEndpoint: null,
            ClientId: "client-id",
            ClientSecret: "client-secret",
            Scopes: "openid profile email",
            RedirectUri: null,
            SamlIdpEntityId: null,
            SamlSsoUrl: null,
            SamlCertificate: null,
            ClaimMappingJson: null,
            EnabledForOperationalUsers: true,
            EnabledForCustomerAccounts: false,
            IconUrl: null,
            ButtonColor: null,
            ButtonLabel: null,
            DisplayOrder: 0
        );

    /// <summary>
    /// Regression test for SF-7: creating an SSO identity provider must be blocked when the
    /// tenant's current plan/edition does not have Identity.IdentityProviders.Enabled. The
    /// identity_providers.create permission is only re-synced to roles at subscription-change
    /// time (RequiredFeature matching), not re-checked per request, so a role that already
    /// holds it (e.g. a custom role, or one not yet re-synced after a downgrade) must still be
    /// stopped here.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReturnForbidden_AndNeverCreateProvider_WhenSsoFeatureIsDisabled()
    {
        _featureChecker
            .IsEnabledAsync(
                _tenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _handler.Handle(CreateCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
        await _quotaService
            .DidNotReceiveWithAnyArgs()
            .CanCreateIdentityProviderAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldCreateProvider_WhenSsoFeatureIsEnabledAndQuotaAllows()
    {
        _featureChecker
            .IsEnabledAsync(
                _tenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _quotaService
            .CanCreateIdentityProviderAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _repository
            .SlugExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _idEncryption.EncryptString(Arg.Any<string>()).Returns("encrypted-secret");
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-provider-id");

        var result = await _handler.Handle(CreateCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-provider-id");
        await _repository
            .Received(1)
            .AddAsync(
                Arg.Any<Identity.Domain.Entities.IdentityProvider>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipFeatureAndQuotaChecks_ForPlatformUserWithNoTenant()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _repository
            .SlugExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _idEncryption.EncryptString(Arg.Any<string>()).Returns("encrypted-secret");
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-provider-id");

        var result = await _handler.Handle(CreateCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _quotaService
            .DidNotReceiveWithAnyArgs()
            .CanCreateIdentityProviderAsync(default, default);
    }
}
