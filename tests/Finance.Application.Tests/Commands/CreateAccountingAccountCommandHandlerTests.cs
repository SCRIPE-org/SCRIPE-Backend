using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using NSubstitute;
using Microsoft.EntityFrameworkCore;
using Finance.Application.Authorization;

namespace Finance.Application.Tests.Commands;

public sealed class CreateAccountingAccountCommandHandlerTests
{
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid legalId = Guid.NewGuid();
    private readonly IAccountingAccountRepository repository = Substitute.For<IAccountingAccountRepository>();
    private readonly IIdEncryptionService ids = Substitute.For<IIdEncryptionService>();
    private readonly IFinanceUnitOfWork unitOfWork = Substitute.For<IFinanceUnitOfWork>();
    private readonly ILocalizer localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly ILegalEntityReader legalEntities = Substitute.For<ILegalEntityReader>();
    private readonly IOperationalScopeAccessResolver scope = Substitute.For<IOperationalScopeAccessResolver>();

    private CreateAccountingAccountCommandHandler CreateHandler() =>
        new(repository, ids, unitOfWork, localizer, user, legalEntities, new FinanceOperationalScopeGuard(user, scope));

    private CreateAccountingAccountCommand ValidCommand(Guid? parentId = null) =>
        new("1000", "Cash", "نقدية", "legal-id", parentId?.ToString(), 1, 1, true);

    private void AllowCreate()
    {
        user.EffectiveTenantId.Returns(tenantId);
        user.HasPermission("finance.accounts.create").Returns(true);
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(true);
        legalEntities.GetByIdAsync(tenantId, legalId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result<LegalEntitySummary>.Success(new LegalEntitySummary(legalId, tenantId, "Company", true))));
        ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        ids.TryDecrypt("legal-id").Returns(legalId);
    }

    [Fact]
    public async Task CreatesAccountWithinValidatedTenantAndEntity()
    {
        AllowCreate();
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        Assert.True(result.IsSuccess);
        await repository.Received(1).AddAsync(Arg.Is<AccountingAccount>(x => x != null && x.TenantId == tenantId && x.LegalEntityId == legalId), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RejectsAccountWhenPermissionIsMissing()
    {
        user.EffectiveTenantId.Returns(tenantId);
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task RejectsBranchScopedActorWithoutTenantWideAccess()
    {
        AllowCreate();
        scope.HasTenantWideScopeAsync(tenantId, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(false);
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task RejectsParentFromAnotherTenant()
    {
        AllowCreate();
        var parentId = Guid.NewGuid();
        ids.TryDecrypt(parentId.ToString()).Returns(parentId);
        repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = parentId, TenantId = Guid.NewGuid(), LegalEntityId = legalId,
            AccountType = 1, IsActive = true, IsPostable = false,
        });
        var result = await CreateHandler().Handle(ValidCommand(parentId), CancellationToken.None);
        Assert.True(result.IsFailure);
        repository.Received(1).DiscardTreeGuard(tenantId, legalId);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(6, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 3)]
    public async Task RejectsUnknownAccountingClassifications(int type, int balance)
    {
        AllowCreate();
        var result = await CreateHandler().Handle(ValidCommand() with { AccountType = type, NormalBalance = balance }, CancellationToken.None);
        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ConcurrentDuplicateCodeReturnsConflictAndClearsTrackedState()
    {
        AllowCreate();
        var error = new DbUpdateException("unique index");
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(error));
        unitOfWork.IsUniqueConstraintViolation(error, FinanceUniqueConstraint.AccountingAccountCode).Returns(true);
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        Assert.True(result.IsFailure);
        unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Fact]
    public async Task ConcurrentHierarchyMutationReturnsConflictAndClearsTrackedState()
    {
        AllowCreate();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(new DbUpdateConcurrencyException()));
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);
        Assert.True(result.IsFailure);
        await repository.Received(1).TouchTreeGuardAsync(tenantId, legalId, Arg.Any<CancellationToken>());
        unitOfWork.Received(1).DiscardTrackedChangesAfterFailedSave();
    }

    [Theory]
    [InlineData("", "Cash", "نقدية")]
    [InlineData("   ", "Cash", "نقدية")]
    [InlineData("1000", "   ", "نقدية")]
    [InlineData("1000", "Cash", "   ")]
    public async Task RejectsBlankRequiredTextFields(string code, string nameEn, string nameAr)
    {
        AllowCreate();
        var result = await CreateHandler().Handle(
            ValidCommand() with { Code = code, NameEn = nameEn, NameAr = nameAr },
            CancellationToken.None);
        Assert.True(result.IsFailure);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task RejectsParentWithDifferentAccountTypeOrPostableParent()
    {
        AllowCreate();
        var parentId = Guid.NewGuid();
        ids.TryDecrypt(parentId.ToString()).Returns(parentId);
        repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = parentId, TenantId = tenantId, LegalEntityId = legalId,
            AccountType = 2, IsActive = true, IsPostable = false,
        });
        var typeMismatch = await CreateHandler().Handle(ValidCommand(parentId), CancellationToken.None);
        Assert.True(typeMismatch.IsFailure);

        repository.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(new AccountingAccount
        {
            Id = parentId, TenantId = tenantId, LegalEntityId = legalId,
            AccountType = 1, IsActive = true, IsPostable = true,
        });
        var postableParent = await CreateHandler().Handle(ValidCommand(parentId), CancellationToken.None);
        Assert.True(postableParent.IsFailure);
    }
}
