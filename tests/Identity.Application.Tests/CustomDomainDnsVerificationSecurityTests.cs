using System.Net;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Queries.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies custom-domain DNS TXT ownership enforcement (blocking dangling-CNAME hijacking),
/// strict ASCII FQDN validation, same-tenant redirect boundaries, lifecycle guards, and
/// pre-authentication domain resolution fail-closed behavior.
/// </summary>
public sealed class CustomDomainDnsVerificationSecurityTests
{
    private sealed class StubDohHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(responder(request));
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/dns-json"),
        };

    [Fact]
    public async Task DnsVerificationService_ShouldRejectCnameOnlyWithoutExactTxtOwnershipProof()
    {
        var handler = new StubDohHandler(req =>
        {
            var query = req.RequestUri!.Query;
            if (query.Contains("type=TXT", StringComparison.Ordinal))
                return JsonResponse("""{"Status":0,"Answer":[]}""");
            return JsonResponse(
                """{"Status":0,"Answer":[{"name":"victim.example.com","type":5,"TTL":300,"data":"admin.scripe.org."}]}"""
            );
        });

        var svc = new DnsVerificationService(
            new HttpClient(handler),
            NullLogger<DnsVerificationService>.Instance
        );

        var result = await svc.VerifyDomainAsync(
            "victim.club.org",
            "scr_expectedToken123",
            "_scr-verify",
            "admin.scripe.org"
        );

        result.IsVerified.Should().BeFalse();
        result.TxtRecordFound.Should().BeFalse();
        result.CnameRecordFound.Should().BeTrue();
    }

    [Fact]
    public async Task DnsVerificationService_ShouldRequireExactCaseSensitiveTxtToken_AndRejectSubstring()
    {
        var handler = new StubDohHandler(req =>
        {
            var query = req.RequestUri!.Query;
            if (query.Contains("type=TXT", StringComparison.Ordinal))
                return JsonResponse(
                    """{"Status":0,"Answer":[{"name":"_scr-verify.club.org","type":16,"TTL":300,"data":"\"prefix-scr_expectedToken123-suffix\""}]}"""
                );
            return JsonResponse("""{"Status":0,"Answer":[]}""");
        });

        var svc = new DnsVerificationService(
            new HttpClient(handler),
            NullLogger<DnsVerificationService>.Instance
        );

        var substringResult = await svc.VerifyDomainAsync(
            "club.org",
            "scr_expectedToken123",
            "_scr-verify",
            "admin.scripe.org"
        );
        substringResult.IsVerified.Should().BeFalse();

        var exactHandler = new StubDohHandler(req =>
        {
            var query = req.RequestUri!.Query;
            if (query.Contains("type=TXT", StringComparison.Ordinal))
                return JsonResponse(
                    """{"Status":0,"Answer":[{"name":"_scr-verify.club.org","type":16,"TTL":300,"data":"\"scr_expected\" \"Token123\""}]}"""
                );
            return JsonResponse("""{"Status":0,"Answer":[]}""");
        });
        var exactSvc = new DnsVerificationService(
            new HttpClient(exactHandler),
            NullLogger<DnsVerificationService>.Instance
        );

        var exactResult = await exactSvc.VerifyDomainAsync(
            "club.org",
            "scr_expectedToken123",
            "_scr-verify",
            "admin.scripe.org"
        );
        exactResult.IsVerified.Should().BeTrue();
        exactResult.TxtRecordFound.Should().BeTrue();
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("acme.localhost")]
    [InlineData("printer.local")]
    [InlineData("service.internal")]
    [InlineData("pаypal.com")] // Cyrillic 'а' homograph
    [InlineData("123.456")]
    public void TenantDomain_IsValidDomain_ShouldRejectHomographsIpLiteralsAndInternalDomains(
        string candidate
    )
    {
        TenantDomain.IsValidDomain(candidate).Should().BeFalse();
    }

    [Fact]
    public async Task AddTenantDomain_ShouldRejectExternalOpenRedirectAndConfiguredAuthHost()
    {
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var enc = Substitute.For<IIdEncryptionService>();
        var features = Substitute.For<IFeatureChecker>();
        var currentUser = Substitute.For<ICurrentUser>();
        var l = Substitute.For<ILocalizer>();
        enc.TryDecrypt("enc-t").Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        tenantRepo
            .GetByIdAsync(tenantId, ct: Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = tenantId, Name = "Club" });
        features
            .IsEnabledAsync(tenantId, "Tenancy.CustomDomain.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        features
            .GetLimitAsync(tenantId, "Tenancy.MaxCustomDomains", Arg.Any<CancellationToken>())
            .Returns(5);
        l[Arg.Any<string>()].Returns("err");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["OpenIddict:Issuer"] = "https://idp.partner.net/",
                }
            )
            .Build();

        var handler = new AddTenantDomainCommandHandler(
            tenantRepo,
            domainRepo,
            uow,
            enc,
            features,
            currentUser,
            l,
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings
                {
                    PlatformDomain = "scripe.org",
                    CnameTarget = "admin.scripe.org",
                }
            ),
            configuration: config
        );

        var openRedirect = await handler.Handle(
            new AddTenantDomainCommand(
                "enc-t",
                "portal.club.org",
                RedirectTo: "phishing.attacker.org"
            ),
            CancellationToken.None
        );
        openRedirect.IsFailure.Should().BeTrue();
        openRedirect.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var reservedIdp = await handler.Handle(
            new AddTenantDomainCommand("enc-t", "idp.partner.net"),
            CancellationToken.None
        );
        reservedIdp.IsFailure.Should().BeTrue();
        reservedIdp.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task VerifyAndResolveDomain_ShouldProtectAutoDomain_RejectDisabled_AndHideStatusReason()
    {
        var tenantId = Guid.NewGuid();
        var domainId = Guid.NewGuid();
        var domainRepo = Substitute.For<ITenantDomainRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var enc = Substitute.For<IIdEncryptionService>();
        var dns = Substitute.For<IDnsVerificationService>();
        var l = Substitute.For<ILocalizer>();
        enc.TryDecrypt("enc-t").Returns(tenantId);
        enc.TryDecrypt("enc-d").Returns(domainId);
        enc.Encrypt(Arg.Any<Guid>()).Returns("enc");
        l.NotFound(Arg.Any<string>()).Returns("Not found");

        var autoDomain = new TenantDomain
        {
            Id = domainId,
            TenantId = tenantId,
            Domain = "club.admin.scripe.org",
            Type = "auto",
            IsVerified = true,
            IsActive = true,
        };
        domainRepo.GetByIdAsync(domainId, ct: Arg.Any<CancellationToken>()).Returns(autoDomain);

        var verifyHandler = new VerifyTenantDomainCommandHandler(
            domainRepo,
            uow,
            enc,
            dns,
            l,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings())
        );
        var verifyAuto = await verifyHandler.Handle(
            new VerifyTenantDomainCommand("enc-t", "enc-d"),
            CancellationToken.None
        );
        verifyAuto.IsSuccess.Should().BeTrue();
        verifyAuto.Value.IsVerified.Should().BeTrue();
        await dns.DidNotReceiveWithAnyArgs()
            .VerifyDomainAsync(default!, default!, default!, default!, default);

        var suspendedTenant = new Tenant
        {
            Id = tenantId,
            Code = "club",
            Name = "Club",
            IsActive = true,
            IsSuspended = true,
            SuspensionReason = "Internal billing fraud hold #999",
        };
        domainRepo
            .GetByDomainAsync("disabled.club.org", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "disabled.club.org",
                    Type = "custom",
                    IsVerified = true,
                    IsActive = false,
                    Tenant = suspendedTenant,
                }
            );
        domainRepo
            .GetByDomainAsync("active.club.org", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Domain = "active.club.org",
                    Type = "custom",
                    IsVerified = true,
                    IsActive = true,
                    Tenant = suspendedTenant,
                }
            );

        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);
        var resolveHandler = new ResolveTenantByDomainQueryHandler(
            Substitute.For<ITenantRepository>(),
            domainRepo,
            Substitute.For<ICustomizationRepository>(),
            Substitute.For<ISecurityPolicyService>(),
            enc,
            l,
            prodEnv
        );

        var disabledRes = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery("disabled.club.org.", null),
            CancellationToken.None
        );
        disabledRes.IsFailure.Should().BeTrue();

        var localhostProdRes = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery("club.localhost", null),
            CancellationToken.None
        );
        localhostProdRes.IsFailure.Should().BeTrue();

        var activeRes = await resolveHandler.Handle(
            new ResolveTenantByDomainQuery("active.club.org.", null),
            CancellationToken.None
        );
        activeRes.IsSuccess.Should().BeTrue();
        activeRes.Value.Status.Should().Be("suspended");
        activeRes.Value.StatusReason.Should().BeNull();
    }
}
