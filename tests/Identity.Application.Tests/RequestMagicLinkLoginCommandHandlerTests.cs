using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class RequestMagicLinkLoginCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ITenantUrlResolver _tenantUrlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly RequestMagicLinkLoginCommandHandler _handler;

    public RequestMagicLinkLoginCommandHandlerTests()
    {
        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);

        _handler = new RequestMagicLinkLoginCommandHandler(
            _adminRepository,
            _emailSender,
            _idEncryption,
            _tenantUrlResolver,
            Substitute.For<ILogger<RequestMagicLinkLoginCommandHandler>>()
        );
    }

    [Fact]
    public async Task Handle_ShouldUseTenantUrlResolver_WhenSingleAdminBelongsToTenant()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "coach",
            Email = "coach@acme.test",
            TenantId = tenantId,
            Tenant = new Tenant
            {
                Id = tenantId,
                Code = "ACME",
                Name = "Acme Club",
                IsActive = true,
            },
            IsActive = true,
            IsAccountActivated = true,
        };

        _idEncryption.TryDecrypt("enc-acme").Returns(tenantId);
        _adminRepository
            .GetByEmailForPasswordResetAsync(
                "coach@acme.test",
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);
        _tenantUrlResolver
            .GetTenantUrlAsync(
                tenantId,
                "ACME",
                Arg.Is<string>(p => p.StartsWith("magic-link?token=", StringComparison.Ordinal)),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => $"https://acme.scripe.org/{ci.ArgAt<string>(2)}");

        IDictionary<string, string>? sentData = null;
        _emailSender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    "coach@acme.test",
                    "MagicLinkLogin",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => sentData = ci.ArgAt<IDictionary<string, string>>(2));

        var result = await _handler.Handle(
            new RequestMagicLinkLoginCommand("Coach@Acme.Test", "enc-acme"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
        sentData.Should().NotBeNull();
        sentData!.ContainsKey("Token").Should().BeFalse();
        sentData["MagicLinkUrl"].Should().StartWith("https://acme.scripe.org/magic-link?token=");
        _tenantUrlResolver.DidNotReceive().GetPlatformUrl(Arg.Any<string>());
    }

    [Fact]
    public async Task Handle_ShouldUsePlatformUrl_ForPlatformAdmin()
    {
        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "root",
            Email = "root@scripe.test",
            TenantId = null,
            IsActive = true,
            IsAccountActivated = true,
        };

        _adminRepository
            .FindByEmailAcrossTenantsAsync("root@scripe.test", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { platformAdmin });
        _tenantUrlResolver
            .GetPlatformUrl(
                Arg.Is<string>(p => p.StartsWith("magic-link?token=", StringComparison.Ordinal))
            )
            .Returns(ci => $"https://scripe.org/{ci.Arg<string>()}");

        IDictionary<string, string>? sentData = null;
        _emailSender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    "root@scripe.test",
                    "MagicLinkLogin",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => sentData = ci.ArgAt<IDictionary<string, string>>(2));

        var result = await _handler.Handle(
            new RequestMagicLinkLoginCommand("root@scripe.test"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
        sentData.Should().NotBeNull();
        sentData!["MagicLinkUrl"].Should().StartWith("https://scripe.org/magic-link?token=");
        await _tenantUrlResolver
            .DidNotReceiveWithAnyArgs()
            .GetTenantUrlAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldStayEnumerationSafe_WhenTenantIdIsMalformedOrAccountUnknown()
    {
        _idEncryption.TryDecrypt("not-a-valid-token").Returns((Guid?)null);

        var badTenantResult = await _handler.Handle(
            new RequestMagicLinkLoginCommand("someone@example.test", "not-a-valid-token"),
            CancellationToken.None
        );

        badTenantResult.IsSuccess.Should().BeTrue();
        badTenantResult.Value.Sent.Should().BeTrue();
        await _emailSender
            .DidNotReceiveWithAnyArgs()
            .SendTemplatedEmailAsync(default!, default!, default!, default);
        await _adminRepository
            .DidNotReceiveWithAnyArgs()
            .UpdateMagicLinkTokenAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldSuppressEmail_WithinResendCooldown()
    {
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "fast-clicker",
            Email = "fast@example.test",
            TenantId = null,
            IsActive = true,
            IsAccountActivated = true,
            // Issued 10 seconds ago → still within 60-second cooldown
            MagicLinkTokenExpiry = DateTime.UtcNow.Add(
                RequestMagicLinkLoginCommandHandler.TokenTtl - TimeSpan.FromSeconds(10)
            ),
        };
        _adminRepository
            .FindByEmailAcrossTenantsAsync("fast@example.test", Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { admin });

        var result = await _handler.Handle(
            new RequestMagicLinkLoginCommand("fast@example.test"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Sent.Should().BeTrue();
        await _emailSender
            .DidNotReceiveWithAnyArgs()
            .SendTemplatedEmailAsync(default!, default!, default!, default);
        await _adminRepository
            .DidNotReceiveWithAnyArgs()
            .UpdateMagicLinkTokenAsync(default!, default!, default, default);
    }
}
