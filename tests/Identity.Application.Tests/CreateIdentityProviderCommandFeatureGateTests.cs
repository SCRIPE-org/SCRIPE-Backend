using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.IdentityProvider;
using NSubstitute;
using TestCommon.Helpers;

namespace Identity.Application.Tests;

/// <summary>
/// Regression coverage for SF-7: Identity.IdentityProviders.Enabled (the plan feature
/// flag meant to gate SSO-provider creation) was never enforced server-side —
/// CreateIdentityProviderCommand had no IRequireFeature, so any tenant could register
/// SAML/OIDC identity providers regardless of edition entitlement, widening SF-1's
/// cross-tenant SSO-impersonation blast radius. The command now implements
/// IRequireFeature, so FeatureCheckBehavior (the shared AstraFlow pipeline gate) must
/// block it for a tenant whose edition lacks the feature.
/// </summary>
public sealed class CreateIdentityProviderCommandFeatureGateTests
{
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private static readonly Guid TenantId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    public CreateIdentityProviderCommandFeatureGateTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
    }

    [Fact]
    public void Command_ShouldDeclareIdentityProvidersFeatureGate()
    {
        CreateCommand().RequiredFeatureName.Should().Be("Identity.IdentityProviders.Enabled");
    }

    [Fact]
    public async Task Handle_ShouldBlock_WhenIdentityProvidersFeatureDisabledForTenant()
    {
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.IsSuperUser.Returns(false);
        _featureChecker
            .IsEnabledAsync(
                TenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var behavior = CreateBehavior();
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();

        var result = await behavior.Handle(CreateCommand(), next, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await next.DidNotReceive()();
    }

    [Fact]
    public async Task Handle_ShouldCallNext_WhenIdentityProvidersFeatureEnabledForTenant()
    {
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.IsSuperUser.Returns(false);
        _featureChecker
            .IsEnabledAsync(
                TenantId,
                "Identity.IdentityProviders.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var behavior = CreateBehavior();
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next().Returns(Result.Success("provider-token"));

        var result = await behavior.Handle(CreateCommand(), next, CancellationToken.None);

        result.ShouldBeSuccess().Should().Be("provider-token");
        await next.Received(1)();
    }

    [Fact]
    public async Task Handle_ShouldBypassFeatureCheck_ForSystemProtectedUser()
    {
        _currentUser.IsSystemProtectedUser.Returns(true);

        var behavior = CreateBehavior();
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next().Returns(Result.Success("provider-token"));

        var result = await behavior.Handle(CreateCommand(), next, CancellationToken.None);

        result.ShouldBeSuccess().Should().Be("provider-token");
        await next.Received(1)();
        await _featureChecker
            .DidNotReceive()
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private FeatureCheckBehavior<CreateIdentityProviderCommand, Result<string>> CreateBehavior() =>
        new(_featureChecker, _currentUser, _localizer);

    private static CreateIdentityProviderCommand CreateCommand() =>
        new(
            Name: "Test IdP",
            Slug: "test-idp",
            Protocol: "oidc",
            Authority: "https://idp.test",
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
}
