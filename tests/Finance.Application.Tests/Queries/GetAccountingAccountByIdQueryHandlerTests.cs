using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Assertions;
using NSubstitute;
using Finance.Application.Queries;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Finance.Application.Authorization;

namespace Finance.Application.Tests.Queries;

using Entity = Finance.Domain.Entities.AccountingAccount;

public sealed class GetAccountingAccountByIdQueryHandlerTests
{
    private readonly IAccountingAccountRepository _repository = Substitute.For<IAccountingAccountRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly GetAccountingAccountByIdQueryHandler _handler;

    public GetAccountingAccountByIdQueryHandlerTests()
    {
        _user.EffectiveTenantId.Returns(_tenantId);
        _user.HasPermission("finance.accounts.view").Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(_tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        _handler = new GetAccountingAccountByIdQueryHandler(_repository, _idEncryption, _mapper, _l, _user, new FinanceOperationalScopeGuard(_user, scope));
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetAccountingAccountByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };
        var expectedResponse = new AccountingAccountResponse(
            query.Id,
            default!,
            default!,
            default!,
            default!,
            default!,
            default!,
            default!,
            default!,
            DateTime.UtcNow,
            null);

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _mapper.Map<AccountingAccountResponse>(existingEntity).Returns(expectedResponse);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldRejectOtherTenant()
    {
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("other").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(new Entity { Id = id, TenantId = Guid.NewGuid() });
        var result = await _handler.Handle(new GetAccountingAccountByIdQuery("other"), CancellationToken.None);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetAccountingAccountByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetAccountingAccountByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
