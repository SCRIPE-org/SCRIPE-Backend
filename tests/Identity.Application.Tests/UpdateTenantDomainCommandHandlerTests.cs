using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.TenantDomain;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class UpdateTenantDomainCommandHandlerTests
{
    private readonly ITenantDomainRepository _domainRepo =
        Substitute.For<ITenantDomainRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly UpdateTenantDomainCommandHandler _handler;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _domainId = Guid.NewGuid();

    public UpdateTenantDomainCommandHandlerTests()
    {
        _idEncryption.TryDecrypt("encrypted-tenant-id").Returns(_tenantId);
        _idEncryption.TryDecrypt("encrypted-domain-id").Returns(_domainId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-domain-id");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _l[Arg.Any<string>()].Returns("error");

        _currentUser.TenantId.Returns(_tenantId);

        _handler = new UpdateTenantDomainCommandHandler(
            _domainRepo,
            _unitOfWork,
            _idEncryption,
            _currentUser,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateRedirect_Successfully()
    {
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "www.seif.com",
            Type = "custom",
            IsVerified = true,
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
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
            new UpdateTenantDomainCommand(
                "encrypted-tenant-id",
                "encrypted-domain-id",
                domain.RowVersion!,
                "seif.com",
                301
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        domain.RedirectTo.Should().Be("seif.com");
        domain.RedirectStatusCode.Should().Be(301);

        _domainRepo.Received(1).Update(domain);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldClearRedirect_WhenRedirectToNull()
    {
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "www.seif.com",
            Type = "custom",
            RedirectTo = "seif.com",
            RedirectStatusCode = 308,
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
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
            new UpdateTenantDomainCommand(
                "encrypted-tenant-id",
                "encrypted-domain-id",
                domain.RowVersion!,
                null,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        domain.RedirectTo.Should().BeNull();
        domain.RedirectStatusCode.Should().BeNull();
        _domainRepo.Received(1).Update(domain);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectSelfRedirect()
    {
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "seif.com",
            Type = "custom",
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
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
            new UpdateTenantDomainCommand(
                "encrypted-tenant-id",
                "encrypted-domain-id",
                domain.RowVersion!,
                "seif.com",
                308
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_ShouldReturnConcurrencyConflict_WhenRowVersionStale()
    {
        var domain = new TenantDomain
        {
            Id = _domainId,
            TenantId = _tenantId,
            Domain = "www.seif.com",
            Type = "custom",
        };
        _domainRepo.GetByIdAsync(_domainId, ct: Arg.Any<CancellationToken>()).Returns(domain);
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
            new UpdateTenantDomainCommand(
                "encrypted-tenant-id",
                "encrypted-domain-id",
                new byte[] { 1 },
                "seif.com",
                301
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
