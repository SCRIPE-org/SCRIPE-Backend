using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// ORG-NART-14 &amp; OSEC-15 regression tests verifying real OrgCore branch resolution across Account
/// Context/Dossier/Governance, fail-closed refusal of stale/revoked branches, zero membership-as-branch
/// conflation, and tamper-resistant <see cref="UpdateAccountDossierCommandHandler"/> branch validation.
/// </summary>
public sealed class AccountBranchScopeParityTests
{
    private readonly SovereignAccountTestContext _ctx = new();
    private readonly IBranchOperationsReader _branchReader =
        Substitute.For<IBranchOperationsReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    [Fact]
    public async Task ResolverGovernanceAndDossier_ShouldExposeOnlyAuthorizedOrgCoreBranches_AndDropRevokedBranch()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var authorizedBranchId = Guid.NewGuid();
        var revokedBranchId = Guid.NewGuid();

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "branch.operator",
            Email = "branch@ahly.test",
            PasswordHash = "hash",
            ActiveBranchName = "Revoked Branch",
            Tenant = new Tenant { Id = tenantId, Name = "Al-Ahly Sporting Club" },
        };

        _ctx.CurrentUser.Id.Returns(adminId);
        _ctx.CurrentUser.IsAuthenticated.Returns(true);
        _ctx.CurrentUser.TenantId.Returns(tenantId);
        _ctx.AdminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _ctx.SovereignRepo.GetClubMembershipsAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new AdminClubMembershipReadModel(
                    Guid.NewGuid(),
                    tenantId,
                    "Membership Club Name That Must Not Be A Branch",
                    "club",
                    "enterprise",
                    "Operator",
                    true,
                    DateTime.UtcNow
                ),
            ]);
        _branchReader
            .GetActiveByTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns([
                new BranchOperationsSummary(
                    authorizedBranchId,
                    tenantId,
                    "Maadi Campus",
                    "Africa/Cairo"
                ),
                new BranchOperationsSummary(
                    revokedBranchId,
                    tenantId,
                    "Revoked Branch",
                    "Africa/Cairo"
                ),
            ]);
        _scopeResolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([authorizedBranchId]));

        var resolver = new AccountPrincipalContextResolver(
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.CurrentUser,
            _branchReader,
            _scopeResolver
        );

        var principal = await resolver.ResolveAsync(admin, CancellationToken.None);
        Assert.Null(principal.ActiveBranchId);
        Assert.Null(principal.ActiveBranchName);
        var onlyOption = Assert.Single(principal.AvailableBranches);
        Assert.Equal("Maadi Campus", onlyOption.BranchName);
        Assert.Equal(_ctx.IdEncryption.Encrypt(authorizedBranchId), onlyOption.BranchId);
        Assert.False(onlyOption.IsCurrent);

        var govHandler = new GetAccountGovernanceQueryHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.Mapper,
            _ctx.Localizer,
            branchReader: _branchReader,
            scopeAccessResolver: _scopeResolver
        );
        var governance = await govHandler.Handle(
            new GetAccountGovernanceQuery(),
            CancellationToken.None
        );
        Assert.True(governance.IsSuccess);
        Assert.Null(governance.Value.ActiveBranchName);
        Assert.Equal(["Maadi Campus"], governance.Value.AllowedBranches);

        var dossierHandler = new GetAccountDossierQueryHandler(
            _ctx.CurrentUser,
            _ctx.AdminRepo,
            _ctx.SovereignRepo,
            _ctx.IdEncryption,
            _ctx.Mapper,
            _ctx.Localizer,
            principalResolver: resolver,
            branchReader: _branchReader,
            scopeAccessResolver: _scopeResolver
        );
        var dossier = await dossierHandler.Handle(
            new GetAccountDossierQuery(),
            CancellationToken.None
        );
        Assert.True(dossier.IsSuccess);
        Assert.Null(dossier.Value.ActiveBranchName);
    }

    [Fact]
    public async Task UpdateAccountDossier_ShouldRefusePlatformForeignUnauthorizedOrTamperedBranch_AndPersistAuthorizedBranch()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var allowedBranchId = Guid.NewGuid();
        var deniedBranchId = Guid.NewGuid();
        var foreignBranchId = Guid.NewGuid();

        var platformAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            Username = "platform.root",
            Email = "root@scripe.test",
            PasswordHash = "hash",
        };
        var tenantAdmin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "tenant.op",
            Email = "op@scripe.test",
            PasswordHash = "hash",
            FirstName = "Omar",
            LastName = "Nabil",
        };

        _ctx.AdminRepo.GetByIdAsync(platformAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(platformAdmin);
        _ctx.AdminRepo.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(tenantAdmin);

        _branchReader
            .GetActiveByIdAsync(tenantId, allowedBranchId, Arg.Any<CancellationToken>())
            .Returns(
                new BranchOperationsSummary(allowedBranchId, tenantId, "Zamalek HQ", "Africa/Cairo")
            );
        _branchReader
            .GetActiveByIdAsync(tenantId, deniedBranchId, Arg.Any<CancellationToken>())
            .Returns(
                new BranchOperationsSummary(
                    deniedBranchId,
                    tenantId,
                    "Nasr City Branch",
                    "Africa/Cairo"
                )
            );
        _branchReader
            .GetActiveByIdAsync(tenantId, foreignBranchId, Arg.Any<CancellationToken>())
            .Returns(Error.NotFound("Not found"));

        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                allowedBranchId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                tenantId,
                deniedBranchId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new UpdateAccountDossierCommandHandler(
            _ctx.AdminRepo,
            _ctx.UnitOfWork,
            _ctx.AuditService,
            _ctx.Localizer,
            idEncryption: _ctx.IdEncryption,
            branchReader: _branchReader,
            scopeAccessResolver: _scopeResolver,
            currentUser: _ctx.CurrentUser
        );

        var platAttempt = await handler.Handle(
            new UpdateAccountDossierCommand(platformAdmin.Id, null, null, null)
            {
                ActiveBranchId = _ctx.IdEncryption.Encrypt(allowedBranchId),
            },
            CancellationToken.None
        );
        Assert.True(platAttempt.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, platAttempt.Error.Code);

        var foreignAttempt = await handler.Handle(
            new UpdateAccountDossierCommand(adminId, null, null, null)
            {
                ActiveBranchId = _ctx.IdEncryption.Encrypt(foreignBranchId),
            },
            CancellationToken.None
        );
        Assert.True(foreignAttempt.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, foreignAttempt.Error.Code);

        var unauthorizedAttempt = await handler.Handle(
            new UpdateAccountDossierCommand(adminId, null, null, null)
            {
                ActiveBranchId = _ctx.IdEncryption.Encrypt(deniedBranchId),
            },
            CancellationToken.None
        );
        Assert.True(unauthorizedAttempt.IsFailure);
        Assert.Equal(ErrorCodes.Forbidden, unauthorizedAttempt.Error.Code);

        var mismatchedNameAttempt = await handler.Handle(
            new UpdateAccountDossierCommand(
                adminId,
                null,
                null,
                null,
                ActiveBranchName: "Spoofed Name"
            )
            {
                ActiveBranchId = _ctx.IdEncryption.Encrypt(allowedBranchId),
            },
            CancellationToken.None
        );
        Assert.True(mismatchedNameAttempt.IsFailure);
        Assert.Equal(ErrorCodes.ValidationFailed, mismatchedNameAttempt.Error.Code);

        var validAttempt = await handler.Handle(
            new UpdateAccountDossierCommand(adminId, null, null, null)
            {
                ActiveBranchId = _ctx.IdEncryption.Encrypt(allowedBranchId),
            },
            CancellationToken.None
        );
        Assert.True(validAttempt.IsSuccess);
        Assert.Equal("Zamalek HQ", tenantAdmin.ActiveBranchName);
        await _ctx.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
