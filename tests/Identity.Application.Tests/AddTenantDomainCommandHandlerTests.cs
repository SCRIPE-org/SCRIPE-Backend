using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.TenantDomain;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class AddTenantDomainCommandHandlerTests
{
    private readonly ITenantRepository _tenantRepo = Substitute.For<ITenantRepository>();
    private readonly ITenantDomainRepository _domainRepo =
        Substitute.For<ITenantDomainRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly TenancySettings _settings = new()
    {
        PlatformDomain = "scripe.org",
        CnameTarget = "admin.scripe.org",
        TokenPrefix = "scr_",
    };

    private readonly AddTenantDomainCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();

    public AddTenantDomainCommandHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(_tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-domain-id");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _l[Arg.Any<string>()].Returns("error");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("error");

        // Default caller is tenant admin
        _currentUser.TenantId.Returns(_tenantId);

        // Default tenant exists
        _tenantRepo
            .GetByIdAsync(_tenantId, ct: Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = _tenantId, Name = "Test Tenant" });

        // Feature enabled by default
        _featureChecker
            .IsEnabledAsync(_tenantId, "Tenancy.CustomDomain.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        _featureChecker
            .GetLimitAsync(_tenantId, "Tenancy.MaxCustomDomains", Arg.Any<CancellationToken>())
            .Returns(10);

        _domainRepo.CountCustomDomainsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(0);

        _domainRepo
            .DomainExistsAsync(Arg.Any<string>(), ct: Arg.Any<CancellationToken>())
            .Returns(false);

        _handler = new AddTenantDomainCommandHandler(
            _tenantRepo,
            _domainRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _currentUser,
            _l,
            Microsoft.Extensions.Options.Options.Create(_settings)
        );
    }

    [Fact]
    public async Task Handle_ShouldAllowWwwSubdomain_AndPersistSuccessfully()
    {
        // Act: add www.seif.com (the exact issue user experienced)
        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "www.seif.com"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Domain.Should().Be("www.seif.com");
        result.Value.VerificationToken.Should().StartWith("scr_");

        await _domainRepo
            .Received(1)
            .AddAsync(
                Arg.Is<TenantDomain>(d => d.Domain == "www.seif.com" && d.TenantId == _tenantId),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowApexDomain_AndPersistSuccessfully()
    {
        // Act: add apex domain seif.com
        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "seif.com"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Domain.Should().Be("seif.com");
    }

    [Fact]
    public async Task Handle_ShouldNormalizeDomain_WhenProtocolAndPathProvided()
    {
        // Act: input with https:// and trailing /
        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "https://portal.seif.com/dashboard/"),
            CancellationToken.None
        );

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Domain.Should().Be("portal.seif.com");
    }

    [Fact]
    public async Task Handle_ShouldRejectPlatformDomain_AndPlatformSubdomains()
    {
        // Act 1: try adding platform domain itself
        var result1 = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "scripe.org"),
            CancellationToken.None
        );

        // Act 2: try adding a platform subdomain
        var result2 = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "admin.scripe.org"),
            CancellationToken.None
        );

        // Assert
        result1.IsSuccess.Should().BeFalse();
        result1.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        result2.IsSuccess.Should().BeFalse();
        result2.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldRejectInvalidDomainFormat()
    {
        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "invalid_domain..com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldRejectWhenDomainAlreadyExists()
    {
        _domainRepo
            .DomainExistsAsync("alreadytaken.com", ct: Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "alreadytaken.com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task Handle_ShouldRejectWhenQuotaExceeded()
    {
        _featureChecker
            .GetLimitAsync(_tenantId, "Tenancy.MaxCustomDomains", Arg.Any<CancellationToken>())
            .Returns(2);
        _domainRepo.CountCustomDomainsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(2);

        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "third-domain.com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldAllowRedirectDomain_With308PermanentRedirectByDefault()
    {
        _domainRepo
            .GetByDomainAsync("seif.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    Domain = "seif.com",
                    Type = "custom",
                    IsActive = true,
                }
            );

        var result = await _handler.Handle(
            new AddTenantDomainCommand(
                "encrypted-tenant-id",
                "www.seif.com",
                RedirectTo: "seif.com"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Domain.Should().Be("www.seif.com");
        result.Value.RedirectTo.Should().Be("seif.com");
        result.Value.RedirectStatusCode.Should().Be(308);

        await _domainRepo
            .Received(1)
            .AddAsync(
                Arg.Is<TenantDomain>(d =>
                    d.Domain == "www.seif.com"
                    && d.RedirectTo == "seif.com"
                    && d.RedirectStatusCode == 308
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldSupportCustomRedirectStatusCode_Like301Or307()
    {
        _domainRepo
            .GetByDomainAsync("seif.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    Domain = "seif.com",
                    Type = "custom",
                    IsActive = true,
                }
            );

        var result = await _handler.Handle(
            new AddTenantDomainCommand(
                "encrypted-tenant-id",
                "www.seif.com",
                RedirectTo: "seif.com",
                RedirectStatusCode: 301
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.RedirectStatusCode.Should().Be(301);
    }

    [Fact]
    public async Task Handle_ShouldRejectSelfRedirect()
    {
        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "seif.com", RedirectTo: "seif.com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldRejectCircularRedirect()
    {
        _domainRepo
            .GetByDomainAsync("seif.com", Arg.Any<CancellationToken>())
            .Returns(
                new TenantDomain
                {
                    Id = Guid.NewGuid(),
                    Domain = "seif.com",
                    RedirectTo = "www.seif.com",
                    TenantId = _tenantId,
                }
            );

        var result = await _handler.Handle(
            new AddTenantDomainCommand(
                "encrypted-tenant-id",
                "www.seif.com",
                RedirectTo: "seif.com"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldResurrectSoftDeletedDomain()
    {
        var softDeleted = new TenantDomain
        {
            Id = Guid.NewGuid(),
            Domain = "reclaim.com",
            TenantId = _tenantId,
            IsDeleted = true,
            DeletedAt = DateTime.UtcNow.AddDays(-5),
            IsVerified = true,
        };

        _domainRepo
            .DomainExistsAsync("reclaim.com", ct: Arg.Any<CancellationToken>())
            .Returns(false);
        _domainRepo
            .GetAnyByDomainAsync("reclaim.com", Arg.Any<CancellationToken>())
            .Returns(softDeleted);

        var result = await _handler.Handle(
            new AddTenantDomainCommand("encrypted-tenant-id", "reclaim.com"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Domain.Should().Be("reclaim.com");
        result.Value.IsVerified.Should().BeFalse();
        softDeleted.IsDeleted.Should().BeFalse();
        softDeleted.DeletedAt.Should().BeNull();
        softDeleted.IsVerified.Should().BeFalse();
        _domainRepo.Received(1).Update(softDeleted);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
