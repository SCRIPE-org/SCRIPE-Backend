using AstraFlow.Assertions;
using Communication.Application.Abstractions;
using Communication.Application.Commands.Templates;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WorkManagement.Application.Abstractions;
using WorkManagement.Application.Commands;
using WorkManagement.Domain.Enums;
using WorkManagement.Domain.Interfaces;

namespace AuthorizationGates.Tests;

using WorkItem = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// Refusal coverage for the four handlers whose null-tenant ownership guard was split by this
/// morning's security fix: the old <c>TenantId.HasValue &amp;&amp; mismatch</c> shape skipped the
/// check entirely for a caller with no tenant claim, which let ANY platform-context caller through
/// unconditionally, not just a Super Admin. The fixed shape adds an explicit
/// <c>else if (!IsSuperAdmin)</c> branch, and each of these four handlers is where that branch now
/// lives with no test proving it fires.
///
/// <para>
/// <b>Why these four land here and not in their own module's test project.</b> Each returns
/// <c>Error.NotFound</c> for this refusal, not <c>Error.Forbidden</c> -- same reasoning as
/// <c>FieldVisibilityRuleCrudTests</c>'s two ownership tests: a Forbidden response would confirm a
/// platform-owned row exists, so the guard is deliberately shaped to look identical to "no such
/// row". <see cref="AuthorizationRefusalCoverageTests"/>'s scanner only flags a type as
/// <c>ProducesRefusal</c> when it sees <c>Error.Forbidden</c>/<c>Forbid()</c>, so all four are
/// scope-only entries from the scanner's point of view -- real refusals, on a path the scanner
/// cannot see, inventoried in <c>ScopeOnlyDecisions</c> rather than claimed through
/// <see cref="AuthorizationRefusalAttribute"/>.
/// </para>
///
/// <para>
/// Each pair below drives the same handler twice against an identical platform-owned
/// (<c>TenantId == null</c>) row: once with a non-admin caller (must be refused as NotFound, and
/// must leave the row untouched) and once with the identical caller except <c>IsSuperAdmin</c>
/// true (must reach success) -- proving the branch turns on the caller's authority and not, say,
/// an accident of a null check that would let anyone with no tenant through. The sibling branch
/// (an ordinary tenant-scoped caller mismatched against the row's real tenant) is untouched by
/// this morning's fix and already has its own test in each handler's existing suite.
/// </para>
/// </summary>
public sealed class CommunicationAndWorkManagementOwnershipRefusalTests
{
    // ── Archive template ───────────────────────────────────────────────────────

    [Fact]
    public async Task ArchiveMessageTemplate_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, currentUser, _, template) = BuildArchiveHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var result = await handler.Handle(
            new ArchiveMessageTemplateCommand(template.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        template.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task ArchiveMessageTemplate_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, currentUser, _, template) = BuildArchiveHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var result = await handler.Handle(
            new ArchiveMessageTemplateCommand(template.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        template.IsActive.Should().BeFalse();
    }

    private static (
        ArchiveMessageTemplateCommandHandler Handler,
        ICurrentUser CurrentUser,
        ICommunicationUnitOfWork UnitOfWork,
        MessageTemplate Template
    ) BuildArchiveHandler()
    {
        var templateRepo = Substitute.For<IMessageTemplateRepository>();
        var unitOfWork = Substitute.For<ICommunicationUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();

        // A platform-owned (TenantId == null) template. That is the case this guard exists for --
        // an ordinary tenant-scoped caller is refused by the sibling branch two lines above it,
        // which is already covered by MessageTemplateOwnershipTests.PublishArchiveTests.
        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = "welcome_email",
            Channel = MessageChannel.Email,
            Subject = "Welcome",
            Body = "Hello {{ name }}",
            Language = "en",
            IsActive = true,
            TenantId = null,
            Version = 1,
        };
        templateRepo.GetByIdAsync(template.Id, Arg.Any<CancellationToken>()).Returns(template);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(template.Id.ToString()).Returns(template.Id);

        var handler = new ArchiveMessageTemplateCommandHandler(
            templateRepo,
            unitOfWork,
            idEncryption,
            NullLogger<ArchiveMessageTemplateCommandHandler>.Instance,
            currentUser
        );

        return (handler, currentUser, unitOfWork, template);
    }

    // ── Publish template ───────────────────────────────────────────────────────

    [Fact]
    public async Task PublishMessageTemplate_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, currentUser, versionRepo, template) = BuildPublishHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var result = await handler.Handle(
            new PublishMessageTemplateCommand(template.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        template
            .Version.Should()
            .Be(
                1,
                "a refused caller must not publish a new version of the platform-owned template"
            );
        await versionRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task PublishMessageTemplate_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, currentUser, versionRepo, template) = BuildPublishHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var result = await handler.Handle(
            new PublishMessageTemplateCommand(template.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        template.Version.Should().Be(2);
        await versionRepo
            .Received(1)
            .AddAsync(Arg.Any<MessageTemplateVersion>(), Arg.Any<CancellationToken>());
    }

    private static (
        PublishMessageTemplateCommandHandler Handler,
        ICurrentUser CurrentUser,
        IMessageTemplateVersionRepository VersionRepo,
        MessageTemplate Template
    ) BuildPublishHandler()
    {
        var templateRepo = Substitute.For<IMessageTemplateRepository>();
        var versionRepo = Substitute.For<IMessageTemplateVersionRepository>();
        var unitOfWork = Substitute.For<ICommunicationUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();

        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = "welcome_email",
            Channel = MessageChannel.Email,
            Subject = "Welcome",
            Body = "Hello {{ name }}",
            Language = "en",
            IsActive = true,
            TenantId = null,
            Version = 1,
        };
        templateRepo.GetByIdAsync(template.Id, Arg.Any<CancellationToken>()).Returns(template);
        // An existing version 1 is already published, so a successful call through the gate
        // must mint version 2 -- proving the write path actually ran, not just that VersionNumber
        // happened to already equal the handler's floor value for a template with no history.
        versionRepo
            .GetLatestVersionAsync(template.Id, Arg.Any<CancellationToken>())
            .Returns(
                new MessageTemplateVersion
                {
                    Id = Guid.NewGuid(),
                    TemplateId = template.Id,
                    VersionNumber = 1,
                }
            );
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(template.Id.ToString()).Returns(template.Id);

        var handler = new PublishMessageTemplateCommandHandler(
            templateRepo,
            versionRepo,
            unitOfWork,
            idEncryption,
            NullLogger<PublishMessageTemplateCommandHandler>.Instance,
            currentUser
        );

        return (handler, currentUser, versionRepo, template);
    }

    // ── Delete work item ───────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteWorkItem_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, currentUser, repository, _, entity) = BuildDeleteHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var result = await handler.Handle(
            new DeleteWorkItemCommand(entity.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        repository.DidNotReceive().Delete(Arg.Any<WorkItem>());
    }

    [Fact]
    public async Task DeleteWorkItem_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, currentUser, repository, unitOfWork, entity) = BuildDeleteHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var result = await handler.Handle(
            new DeleteWorkItemCommand(entity.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        repository.Received(1).Delete(entity);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static (
        DeleteWorkItemCommandHandler Handler,
        ICurrentUser CurrentUser,
        IWorkItemRepository Repository,
        IWorkManagementUnitOfWork UnitOfWork,
        WorkItem Entity
    ) BuildDeleteHandler()
    {
        var repository = Substitute.For<IWorkItemRepository>();
        var idEncryption = new FakeIdEncryptionService();
        var unitOfWork = Substitute.For<IWorkManagementUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();

        // A system-level (TenantId == null) task -- the case this guard exists for. An ordinary
        // tenant-scoped caller hitting a mismatched tenant is the sibling branch, already covered
        // by DeleteWorkItemCommandHandlerTests.Handle_ShouldReturnNotFound_WhenTenantPrincipalDeletesSystemLevelTask.
        var entity = new WorkItem
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            Title = "Global task",
        };
        repository.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);

        var handler = new DeleteWorkItemCommandHandler(
            repository,
            idEncryption,
            unitOfWork,
            currentUser,
            new PassthroughLocalizer()
        );

        return (handler, currentUser, repository, unitOfWork, entity);
    }

    // ── Update work item ───────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateWorkItem_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, currentUser, unitOfWork, entity) = BuildUpdateHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(false);

        var result = await handler.Handle(UpdateCommand(entity.Id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        entity
            .Title.Should()
            .Be("Global task", "a refused caller must not edit the platform-owned task");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateWorkItem_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, currentUser, unitOfWork, entity) = BuildUpdateHandler();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSuperAdmin.Returns(true);

        var result = await handler.Handle(UpdateCommand(entity.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        entity.Title.Should().Be("Updated title");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // AssignedToId is deliberately null: it is orthogonal to the ownership guard under test, and
    // leaving it null skips the IAdminReader/ICustomerAccountReader resolution branch entirely, so the two
    // reader substitutes below never need to be armed.
    private static UpdateWorkItemCommand UpdateCommand(Guid id) =>
        new(
            Id: id.ToString(),
            Title: "Updated title",
            Description: null,
            Status: WorkItemStatus.Todo,
            Priority: WorkItemPriority.Normal,
            DueAt: null,
            AssignedToId: null,
            IsActive: true
        );

    private static (
        UpdateWorkItemCommandHandler Handler,
        ICurrentUser CurrentUser,
        IWorkManagementUnitOfWork UnitOfWork,
        WorkItem Entity
    ) BuildUpdateHandler()
    {
        var repository = Substitute.For<IWorkItemRepository>();
        var idEncryption = new FakeIdEncryptionService();
        var unitOfWork = Substitute.For<IWorkManagementUnitOfWork>();
        var adminReader = Substitute.For<IAdminReader>();
        var customerAccountReader = Substitute.For<ICustomerAccountReader>();
        var currentUser = Substitute.For<ICurrentUser>();

        // Same shape as the delete handler above: a system-level task is the case this guard
        // exists for.
        var entity = new WorkItem
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            Title = "Global task",
        };
        repository.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);

        var handler = new UpdateWorkItemCommandHandler(
            repository,
            idEncryption,
            unitOfWork,
            adminReader,
            customerAccountReader,
            currentUser,
            new PassthroughLocalizer()
        );

        return (handler, currentUser, unitOfWork, entity);
    }
}
