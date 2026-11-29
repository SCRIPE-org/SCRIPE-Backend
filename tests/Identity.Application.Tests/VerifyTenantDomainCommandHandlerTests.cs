using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.TenantDomain;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class VerifyTenantDomainCommandHandlerTests
{
    private readonly ITenantDomainRepository _domainRepo =
        Substitute.For<ITenantDomainRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IDnsVerificationService _dnsVerifier =
        Substitute.For<IDnsVerificationService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly TenancySettings _settings = new()
    {
        PlatformDomain = "scripe.org",
        CnameTarget = "admin.scripe.org",
        VerificationPrefix = "_scr-verify",
        TokenPrefix = "scr_",
    };

    private readonly VerifyTenantDomainCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _domainId = Guid.NewGuid();

    public VerifyTenantDomainCommandHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-domain-id").Returns(_domainId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-domain-id");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _l[Arg.Any<string>()].Returns("error");

        var options = Microsoft.Extensions.Options.Options.Create(_settings);
        _handler = new VerifyTenantDomainCommandHandler(
            _domainRepo,
            _unitOfWork,
            _idEncryption,
            _dnsVerifier,
            _l,
            options
        );
    }

    [Fact]
    public async Task Handle_InvalidTenantId_ReturnsNotFound()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad-tenant").Returns((Guid?)null);
        var command = new VerifyTenantDomainCommand("bad-tenant", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_DomainNotFound_ReturnsNotFound()
    {
        // Arrange
        _domainRepo
            .GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>())
            .Returns((TenantDomain?)null);
        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_DomainBelongsToOtherTenant_ReturnsNotFound()
    {
        // Arrange
        var otherTenantId = Guid.NewGuid();
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = otherTenantId,
            Domain = "acme.com",
            IsVerified = false,
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_DomainAlreadyVerified_DnsSuccess_MaintainsVerifiedState()
    {
        // Arrange
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "acme.com",
            Type = "custom",
            IsActive = true,
            VerificationToken = "scr_12345",
            IsVerified = true,
            VerifiedAt = DateTime.UtcNow.AddDays(-1),
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
        _dnsVerifier
            .VerifyDomainAsync(
                domain.Domain,
                domain.VerificationToken,
                _settings.VerificationPrefix,
                _settings.CnameTarget,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(true, true, false, "scr_12345", null));

        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsVerified.Should().BeTrue();
        await _dnsVerifier
            .Received(1)
            .VerifyDomainAsync(
                domain.Domain,
                domain.VerificationToken,
                _settings.VerificationPrefix,
                _settings.CnameTarget,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_DomainAlreadyVerified_DnsRecordsRemoved_RevertsToUnverified()
    {
        // Arrange
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "acme.com",
            Type = "custom",
            IsActive = true,
            VerificationToken = "scr_12345",
            IsVerified = true,
            VerifiedAt = DateTime.UtcNow.AddDays(-1),
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
        _dnsVerifier
            .VerifyDomainAsync(
                domain.Domain,
                domain.VerificationToken,
                _settings.VerificationPrefix,
                _settings.CnameTarget,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(false, false, false, null, "Record not found"));

        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsVerified.Should().BeFalse();
        domain.IsVerified.Should().BeFalse();
        domain.VerifiedAt.Should().BeNull();
        _domainRepo.Received(1).Update(domain);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DnsVerificationFails_DomainRemainsUnverified()
    {
        // Arrange
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "acme.com",
            Type = "custom",
            IsActive = true,
            VerificationToken = "scr_12345",
            IsVerified = false,
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);

        _dnsVerifier
            .VerifyDomainAsync(
                domain.Domain,
                domain.VerificationToken,
                _settings.VerificationPrefix,
                _settings.CnameTarget,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(false, false, false, null, "Record not found"));

        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsVerified.Should().BeFalse();
        domain.IsVerified.Should().BeFalse();
        domain.VerifiedAt.Should().BeNull();
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_DnsVerificationSucceeds_DomainBecomesVerified()
    {
        // Arrange
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "acme.com",
            Type = "custom",
            IsActive = true,
            VerificationToken = "scr_12345",
            IsVerified = false,
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);

        _dnsVerifier
            .VerifyDomainAsync(
                domain.Domain,
                domain.VerificationToken,
                _settings.VerificationPrefix,
                _settings.CnameTarget,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DnsVerificationResult(true, true, false, "scr_12345", null));

        var command = new VerifyTenantDomainCommand("encrypted-tenant-id", "encrypted-domain-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsVerified.Should().BeTrue();
        domain.IsVerified.Should().BeTrue();
        domain.VerifiedAt.Should().NotBeNull();
        _domainRepo.Received(1).Update(domain);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
