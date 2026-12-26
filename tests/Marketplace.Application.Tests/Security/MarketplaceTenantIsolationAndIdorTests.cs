using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Application.Queries;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using NSubstitute;

namespace Marketplace.Application.Tests.Security;

/// <summary>
/// Regression tests verifying tenant/developer ownership checks (D4 <see cref="ErrorType.NotFound"/>
/// on cross-tenant lookups and mutations), <c>developerprofile.StripeConnectAccountId</c> FLS and
/// permission gating, and platform-admin review/payout scoping across Marketplace handlers.
/// </summary>
public sealed class MarketplaceTenantIsolationAndIdorTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private static ICurrentUser CreateUser(
        Guid? tenantId,
        bool isSystemProtectedAdmin = false,
        bool canViewPayouts = false,
        bool restrictStripeConnect = false
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.ContextTenantId.Returns((Guid?)null);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        user.HasPermission("developerpayouts.view").Returns(canViewPayouts);
        user.RestrictedFields.Returns(
            restrictStripeConnect
                ? new Dictionary<string, List<string>>
                {
                    ["developerprofile"] = [nameof(DeveloperProfile.StripeConnectAccountId)],
                }
                : new Dictionary<string, List<string>>()
        );
        return user;
    }

    private static IIdEncryptionService CreateEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");
        return enc;
    }

    private static DeveloperProfile CreateProfile(
        Guid tenantId,
        string stripeAccount = "acct_test"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            DeveloperName = "Dev Co",
            Website = "https://dev.example.test",
            SupportEmail = "support@dev.example.test",
            Bio = "Bio",
            StripeConnectAccountId = stripeAccount,
        };

    [Fact]
    public async Task UpdateDeveloperProfile_CrossTenantAndTenantless_ReturnNotFoundWithoutPersisting()
    {
        var victim = CreateProfile(TenantA);
        var repo = Substitute.For<IDeveloperProfileRepository>();
        var uow = Substitute.For<IMarketplaceUnitOfWork>();
        repo.GetByIdAsync(victim.Id, Arg.Any<CancellationToken>()).Returns(victim);
        var cmd = new UpdateDeveloperProfileCommand(
            victim.Id,
            "Evil",
            "https://evil.test",
            "e@x",
            "x"
        );

        foreach (
            var caller in new[]
            {
                CreateUser(TenantB),
                CreateUser(null),
                CreateUser(null, isSystemProtectedAdmin: true),
            }
        )
        {
            var handler = new UpdateDeveloperProfileCommandHandler(repo, caller, uow);
            var res = await handler.Handle(cmd, CancellationToken.None);
            res.IsFailure.Should().BeTrue();
            res.Error.Type.Should().Be(ErrorType.NotFound);
        }

        victim.DeveloperName.Should().Be("Dev Co");
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var ownerHandler = new UpdateDeveloperProfileCommandHandler(repo, CreateUser(TenantA), uow);
        var ok = await ownerHandler.Handle(cmd, CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        victim.DeveloperName.Should().Be("Evil");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetDeveloperProfileById_EnforcesTenantIsolationAndStripeConnectGating()
    {
        var profile = CreateProfile(TenantA, "acct_live_secret");
        var repo = Substitute.For<IDeveloperProfileRepository>();
        repo.GetByIdAsync(profile.Id, Arg.Any<CancellationToken>()).Returns(profile);
        var enc = CreateEncryption();

        var cross = await new GetDeveloperProfileByIdQueryHandler(
            repo,
            enc,
            CreateUser(TenantB)
        ).Handle(new GetDeveloperProfileByIdQuery(profile.Id), CancellationToken.None);
        cross.IsFailure.Should().BeTrue();
        cross.Error.Type.Should().Be(ErrorType.NotFound);

        var ownerNoPerm = await new GetDeveloperProfileByIdQueryHandler(
            repo,
            enc,
            CreateUser(TenantA, canViewPayouts: false)
        ).Handle(new GetDeveloperProfileByIdQuery(profile.Id), CancellationToken.None);
        ownerNoPerm.IsSuccess.Should().BeTrue();
        ownerNoPerm.Value.StripeConnectAccountId.Should().BeNull();

        var ownerFls = await new GetDeveloperProfileByIdQueryHandler(
            repo,
            enc,
            CreateUser(TenantA, canViewPayouts: true, restrictStripeConnect: true)
        ).Handle(new GetDeveloperProfileByIdQuery(profile.Id), CancellationToken.None);
        ownerFls.IsSuccess.Should().BeTrue();
        ownerFls.Value.StripeConnectAccountId.Should().BeNull();

        var ownerOk = await new GetDeveloperProfileByIdQueryHandler(
            repo,
            enc,
            CreateUser(TenantA, canViewPayouts: true)
        ).Handle(new GetDeveloperProfileByIdQuery(profile.Id), CancellationToken.None);
        ownerOk.IsSuccess.Should().BeTrue();
        ownerOk.Value.StripeConnectAccountId.Should().Be("acct_live_secret");

        var platformAdmin = await new GetDeveloperProfileByIdQueryHandler(
            repo,
            enc,
            CreateUser(null, isSystemProtectedAdmin: true)
        ).Handle(new GetDeveloperProfileByIdQuery(profile.Id), CancellationToken.None);
        platformAdmin.IsSuccess.Should().BeTrue();
        platformAdmin.Value.StripeConnectAccountId.Should().Be("acct_live_secret");
    }

    [Fact]
    public async Task GetDeveloperProfileByTenant_CrossTenantAndTenantless_ReturnNotFoundWithoutQueryingRepo()
    {
        var profile = CreateProfile(TenantA, "acct_live_secret");
        var repo = Substitute.For<IDeveloperProfileRepository>();
        repo.GetByTenantIdAsync(TenantA, Arg.Any<CancellationToken>()).Returns(profile);
        var enc = CreateEncryption();

        var cross = await new GetDeveloperProfileByTenantQueryHandler(
            repo,
            enc,
            CreateUser(TenantB)
        ).Handle(new GetDeveloperProfileByTenantQuery(TenantA), CancellationToken.None);
        cross.IsFailure.Should().BeTrue();
        cross.Error.Type.Should().Be(ErrorType.NotFound);

        var anon = await new GetDeveloperProfileByTenantQueryHandler(
            repo,
            enc,
            CreateUser(null)
        ).Handle(new GetDeveloperProfileByTenantQuery(TenantA), CancellationToken.None);
        anon.IsFailure.Should().BeTrue();
        anon.Error.Type.Should().Be(ErrorType.NotFound);
        await repo.DidNotReceive()
            .GetByTenantIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        var ownerNoPerm = await new GetDeveloperProfileByTenantQueryHandler(
            repo,
            enc,
            CreateUser(TenantA)
        ).Handle(new GetDeveloperProfileByTenantQuery(TenantA), CancellationToken.None);
        ownerNoPerm.IsSuccess.Should().BeTrue();
        ownerNoPerm.Value.StripeConnectAccountId.Should().BeNull();
    }

    [Fact]
    public async Task GetDeveloperProfiles_ScopesToCallerTenant_AndRejectsTenantlessNonAdmin()
    {
        var repo = Substitute.For<IDeveloperProfileRepository>();
        repo.GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>(), Arg.Any<Guid?>())
            .Returns((new List<DeveloperProfile>(), 0));
        var enc = CreateEncryption();

        var tenantRes = await new GetDeveloperProfilesQueryHandler(
            repo,
            enc,
            CreateUser(TenantA)
        ).Handle(new GetDeveloperProfilesQuery(1, 20, null), CancellationToken.None);
        tenantRes.IsSuccess.Should().BeTrue();
        await repo.Received(1).GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>(), TenantA);

        var denied = await new GetDeveloperProfilesQueryHandler(repo, enc, CreateUser(null)).Handle(
            new GetDeveloperProfilesQuery(1, 20, null),
            CancellationToken.None
        );
        denied.IsFailure.Should().BeTrue();
        denied.Error.Type.Should().Be(ErrorType.Forbidden);

        var platformRes = await new GetDeveloperProfilesQueryHandler(
            repo,
            enc,
            CreateUser(null, isSystemProtectedAdmin: true)
        ).Handle(new GetDeveloperProfilesQuery(1, 20, null), CancellationToken.None);
        platformRes.IsSuccess.Should().BeTrue();
        await repo.Received(1).GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>(), null);
    }

    [Fact]
    public async Task GetDeveloperPayouts_CrossTenantReturnsNotFoundWithoutQueryingPayouts()
    {
        var profile = CreateProfile(TenantA);
        var devRepo = Substitute.For<IDeveloperProfileRepository>();
        var payoutRepo = Substitute.For<IDeveloperPayoutRepository>();
        devRepo.GetByIdAsync(profile.Id, Arg.Any<CancellationToken>()).Returns(profile);
        payoutRepo
            .GetPagedByDeveloperAsync(profile.Id, 1, 20, Arg.Any<CancellationToken>())
            .Returns((new List<DeveloperPayout>(), 0));
        var enc = CreateEncryption();

        var cross = await new GetDeveloperPayoutsQueryHandler(
            payoutRepo,
            devRepo,
            enc,
            CreateUser(TenantB)
        ).Handle(new GetDeveloperPayoutsQuery(profile.Id, 1, 20), CancellationToken.None);
        cross.IsFailure.Should().BeTrue();
        cross.Error.Type.Should().Be(ErrorType.NotFound);
        await payoutRepo
            .DidNotReceive()
            .GetPagedByDeveloperAsync(
                Arg.Any<Guid>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );

        var owner = await new GetDeveloperPayoutsQueryHandler(
            payoutRepo,
            devRepo,
            enc,
            CreateUser(TenantA)
        ).Handle(new GetDeveloperPayoutsQuery(profile.Id, 1, 20), CancellationToken.None);
        owner.IsSuccess.Should().BeTrue();
        await payoutRepo
            .Received(1)
            .GetPagedByDeveloperAsync(profile.Id, 1, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAppSubmissions_AndById_EnforceOwningDeveloperTenantIsolation()
    {
        var profileA = CreateProfile(TenantA);
        var listingA = new AppListing
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = profileA.Id,
            DeveloperProfile = profileA,
            Name = "App A",
        };
        var submissionA = new AppSubmission
        {
            Id = Guid.NewGuid(),
            AppListingId = listingA.Id,
            AppListing = listingA,
            PluginVersionId = Guid.NewGuid(),
            Status = SubmissionStatus.Submitted,
            SubmittedAt = DateTime.UtcNow,
        };
        var devRepo = Substitute.For<IDeveloperProfileRepository>();
        var subRepo = Substitute.For<IAppSubmissionRepository>();
        devRepo.GetByTenantIdAsync(TenantA, Arg.Any<CancellationToken>()).Returns(profileA);
        devRepo
            .GetByTenantIdAsync(TenantB, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);
        // Mirror StrictTenant EF/DB-RLS platform scope where GetByIdAsync returns null when CurrentTenantId is null.
        devRepo
            .GetByIdAsync(profileA.Id, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);
        subRepo
            .GetByIdWithDetailsAsync(submissionA.Id, Arg.Any<CancellationToken>())
            .Returns(submissionA);
        subRepo
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>(), Arg.Any<Guid?>())
            .Returns(([submissionA], 1));
        var enc = CreateEncryption();

        var listA = await new GetAppSubmissionsQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(TenantA)
        ).Handle(new GetAppSubmissionsQuery(1, 20, null), CancellationToken.None);
        listA.IsSuccess.Should().BeTrue();
        await subRepo
            .Received(1)
            .GetPagedAsync(1, 20, null, Arg.Any<CancellationToken>(), profileA.Id);

        var listB = await new GetAppSubmissionsQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(TenantB)
        ).Handle(new GetAppSubmissionsQuery(1, 20, null), CancellationToken.None);
        listB.IsSuccess.Should().BeTrue();
        listB.Value.Items.Should().BeEmpty();

        var anonList = await new GetAppSubmissionsQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(null)
        ).Handle(new GetAppSubmissionsQuery(1, 20, null), CancellationToken.None);
        anonList.IsFailure.Should().BeTrue();
        anonList.Error.Type.Should().Be(ErrorType.Forbidden);

        var crossDetail = await new GetAppSubmissionByIdQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(TenantB)
        ).Handle(new GetAppSubmissionByIdQuery(submissionA.Id), CancellationToken.None);
        crossDetail.IsFailure.Should().BeTrue();
        crossDetail.Error.Type.Should().Be(ErrorType.NotFound);

        var anonDetail = await new GetAppSubmissionByIdQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(null)
        ).Handle(new GetAppSubmissionByIdQuery(submissionA.Id), CancellationToken.None);
        anonDetail.IsFailure.Should().BeTrue();
        anonDetail.Error.Type.Should().Be(ErrorType.NotFound);

        // DeveloperProfile navigation is intentionally not joined by GetByIdWithDetailsAsync
        listingA.DeveloperProfile = null!;
        var ownerDetail = await new GetAppSubmissionByIdQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(TenantA)
        ).Handle(new GetAppSubmissionByIdQuery(submissionA.Id), CancellationToken.None);
        ownerDetail.IsSuccess.Should().BeTrue();

        var platformDetail = await new GetAppSubmissionByIdQueryHandler(
            subRepo,
            devRepo,
            enc,
            CreateUser(null, isSystemProtectedAdmin: true)
        ).Handle(new GetAppSubmissionByIdQuery(submissionA.Id), CancellationToken.None);
        platformDetail.IsSuccess.Should().BeTrue();
        await devRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitAppForReview_CrossTenantReturnsNotFound_AndDoesNotPersist()
    {
        var profileA = CreateProfile(TenantA);
        var profileB = CreateProfile(TenantB);
        var listingA = new AppListing
        {
            Id = Guid.NewGuid(),
            DeveloperProfileId = profileA.Id,
            Name = "App A",
        };
        var listingRepo = Substitute.For<IAppListingRepository>();
        var subRepo = Substitute.For<IAppSubmissionRepository>();
        var taskRepo = Substitute.For<IAppReviewTaskRepository>();
        var devRepo = Substitute.For<IDeveloperProfileRepository>();
        var scanner = Substitute.For<ISecurityScanService>();
        var uow = Substitute.For<IMarketplaceUnitOfWork>();
        var events = Substitute.For<IDomainEventPublisher>();
        listingRepo.GetByIdAsync(listingA.Id, Arg.Any<CancellationToken>()).Returns(listingA);
        devRepo.GetByTenantIdAsync(TenantA, Arg.Any<CancellationToken>()).Returns(profileA);
        devRepo.GetByTenantIdAsync(TenantB, Arg.Any<CancellationToken>()).Returns(profileB);
        var cmd = new SubmitAppForReviewCommand(listingA.Id, Guid.NewGuid(), null);

        var cross = await new SubmitAppForReviewCommandHandler(
            listingRepo,
            subRepo,
            taskRepo,
            devRepo,
            CreateUser(TenantB),
            scanner,
            uow,
            events
        ).Handle(cmd, CancellationToken.None);
        cross.IsFailure.Should().BeTrue();
        cross.Error.Type.Should().Be(ErrorType.NotFound);
        await subRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<AppSubmission>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var owner = await new SubmitAppForReviewCommandHandler(
            listingRepo,
            subRepo,
            taskRepo,
            devRepo,
            CreateUser(TenantA),
            scanner,
            uow,
            events
        ).Handle(cmd, CancellationToken.None);
        owner.IsSuccess.Should().BeTrue();
        await subRepo.Received(1).AddAsync(Arg.Any<AppSubmission>(), Arg.Any<CancellationToken>());
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PlatformOnlyVerificationAndSubmissionReview_RejectTenantAdmins_AndAllowPlatformAdmin()
    {
        var profile = CreateProfile(TenantA);
        var submission = new AppSubmission
        {
            Id = Guid.NewGuid(),
            AppListingId = Guid.NewGuid(),
            Status = SubmissionStatus.Submitted,
            ReviewTask = new AppReviewTask { Id = Guid.NewGuid() },
        };
        var devRepo = Substitute.For<IDeveloperProfileRepository>();
        var subRepo = Substitute.For<IAppSubmissionRepository>();
        var taskRepo = Substitute.For<IAppReviewTaskRepository>();
        var listingRepo = Substitute.For<IAppListingRepository>();
        var uow = Substitute.For<IMarketplaceUnitOfWork>();
        var events = Substitute.For<IDomainEventPublisher>();
        devRepo.GetByIdAsync(profile.Id, Arg.Any<CancellationToken>()).Returns(profile);
        subRepo
            .GetByIdWithDetailsAsync(submission.Id, Arg.Any<CancellationToken>())
            .Returns(submission);
        listingRepo
            .GetByIdAsync(submission.AppListingId, Arg.Any<CancellationToken>())
            .Returns(new AppListing { Id = submission.AppListingId });
        var tenantAdmin = CreateUser(TenantA, isSystemProtectedAdmin: false);
        var platformAdmin = CreateUser(null, isSystemProtectedAdmin: true);

        (
            await new VerifyDeveloperCommandHandler(devRepo, tenantAdmin, uow).Handle(
                new VerifyDeveloperCommand(profile.Id),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await new ApproveSubmissionCommandHandler(
                subRepo,
                taskRepo,
                listingRepo,
                tenantAdmin,
                uow,
                events
            ).Handle(new ApproveSubmissionCommand(submission.Id, "ok"), CancellationToken.None)
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await new RejectSubmissionCommandHandler(
                subRepo,
                taskRepo,
                tenantAdmin,
                uow,
                events
            ).Handle(new RejectSubmissionCommand(submission.Id, "no"), CancellationToken.None)
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await new RequestRevisionsCommandHandler(subRepo, taskRepo, tenantAdmin, uow).Handle(
                new RequestRevisionsCommand(submission.Id, "fix"),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        (
            await new VerifyDeveloperCommandHandler(devRepo, platformAdmin, uow).Handle(
                new VerifyDeveloperCommand(profile.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await new ApproveSubmissionCommandHandler(
                subRepo,
                taskRepo,
                listingRepo,
                platformAdmin,
                uow,
                events
            ).Handle(new ApproveSubmissionCommand(submission.Id, "ok"), CancellationToken.None)
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task GlobalCategoryMutations_RejectTenantAdmins_AndAllowPlatformAdmin()
    {
        var category = new AppCategory
        {
            Id = Guid.NewGuid(),
            Slug = "analytics",
            NameEn = "Analytics",
            NameAr = "تحليلات",
        };
        var repo = Substitute.For<IAppCategoryRepository>();
        var uow = Substitute.For<IMarketplaceUnitOfWork>();
        repo.GetByIdAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);
        var tenantAdmin = CreateUser(TenantA, isSystemProtectedAdmin: false);
        var platformAdmin = CreateUser(null, isSystemProtectedAdmin: true);

        (
            await new CreateAppCategoryCommandHandler(repo, tenantAdmin, uow).Handle(
                new CreateAppCategoryCommand("New", "جديد", "new-slug", "tag", "desc", 1),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await new UpdateAppCategoryCommandHandler(repo, tenantAdmin, uow).Handle(
                new UpdateAppCategoryCommand(
                    category.Id,
                    "New",
                    "جديد",
                    "analytics",
                    "tag",
                    "desc",
                    1
                ),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        (
            await new DeleteAppCategoryCommandHandler(repo, tenantAdmin, uow).Handle(
                new DeleteAppCategoryCommand(category.Id),
                CancellationToken.None
            )
        )
            .Error.Type.Should()
            .Be(ErrorType.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        (
            await new CreateAppCategoryCommandHandler(repo, platformAdmin, uow).Handle(
                new CreateAppCategoryCommand("New", "جديد", "new-slug", "tag", "desc", 1),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await new UpdateAppCategoryCommandHandler(repo, platformAdmin, uow).Handle(
                new UpdateAppCategoryCommand(
                    category.Id,
                    "New",
                    "جديد",
                    "analytics",
                    "tag",
                    "desc",
                    1
                ),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await new DeleteAppCategoryCommandHandler(repo, platformAdmin, uow).Handle(
                new DeleteAppCategoryCommand(category.Id),
                CancellationToken.None
            )
        )
            .IsSuccess.Should()
            .BeTrue();
    }

    [Fact]
    public async Task DeleteAppReview_CrossTenantAndTenantless_ReturnNotFound_OwnerAndPlatformSucceed()
    {
        var review = new AppReview
        {
            Id = Guid.NewGuid(),
            AppListingId = Guid.NewGuid(),
            TenantId = TenantA,
            Rating = 5,
        };
        var reviewRepo = Substitute.For<IAppReviewRepository>();
        var listingRepo = Substitute.For<IAppListingRepository>();
        var uow = Substitute.For<IMarketplaceUnitOfWork>();
        reviewRepo.GetByIdAsync(review.Id, Arg.Any<CancellationToken>()).Returns(review);
        listingRepo
            .GetByIdAsync(review.AppListingId, Arg.Any<CancellationToken>())
            .Returns(new AppListing { Id = review.AppListingId });
        reviewRepo
            .CalculateRatingAsync(review.AppListingId, Arg.Any<CancellationToken>())
            .Returns((0m, 0));

        foreach (var caller in new[] { CreateUser(TenantB), CreateUser(null) })
        {
            var res = await new DeleteAppReviewCommandHandler(
                reviewRepo,
                listingRepo,
                caller,
                uow
            ).Handle(new DeleteAppReviewCommand(review.Id), CancellationToken.None);
            res.IsFailure.Should().BeTrue();
            res.Error.Type.Should().Be(ErrorType.NotFound);
        }

        reviewRepo.DidNotReceive().Delete(Arg.Any<AppReview>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        (
            await new DeleteAppReviewCommandHandler(
                reviewRepo,
                listingRepo,
                CreateUser(TenantA),
                uow
            ).Handle(new DeleteAppReviewCommand(review.Id), CancellationToken.None)
        )
            .IsSuccess.Should()
            .BeTrue();
        (
            await new DeleteAppReviewCommandHandler(
                reviewRepo,
                listingRepo,
                CreateUser(null, isSystemProtectedAdmin: true),
                uow
            ).Handle(new DeleteAppReviewCommand(review.Id), CancellationToken.None)
        )
            .IsSuccess.Should()
            .BeTrue();
    }
}
