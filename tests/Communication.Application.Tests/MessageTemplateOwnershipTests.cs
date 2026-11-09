using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Communication.Application.Abstractions;
using Communication.Application.Commands.Templates;
using Communication.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// Covers the ownership guard added to the MessageTemplates write handlers
/// (Create/Update/Delete/Clone/Publish/Archive): a global (TenantId == null) or
/// another tenant's template must never be mutable by an ordinary tenant-scoped
/// admin, and TenantId is always derived server-side from the caller — never
/// trusted from a client-supplied value.
/// </summary>
public sealed class MessageTemplateOwnershipTests
{
    private static MessageTemplate MakeTemplate(Guid? tenantId) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = "welcome_email",
            Channel = MessageChannel.Email,
            Subject = "Welcome",
            Body = "Hello {{ name }}",
            Language = "en",
            IsActive = true,
            TenantId = tenantId,
            Version = 1,
        };

    // ─── Create: TenantId is always derived from the caller, never client-supplied ───

    public sealed class CreateTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private CreateMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _unitOfWork, _idEncryption, _featureChecker, _currentUser);

        private static CreateMessageTemplateCommand Command() =>
            new(
                Key: "welcome_email",
                Channel: "Email",
                Subject: "Welcome",
                Body: "Hello {{ name }}",
                Language: "en",
                IsActive: true,
                Description: null,
                PlaceholderSchema: null,
                DesignVariables: null,
                Category: null,
                Tags: null
            );

        [Fact]
        public async Task Handle_ScopesNewTemplateToCallersOwnTenant_ForTenantScopedCaller()
        {
            var tenantId = Guid.NewGuid();
            _currentUser.TenantId.Returns(tenantId);
            _featureChecker
                .GetLimitAsync(
                    tenantId,
                    "Communication.EmailTemplates.MaxPerTenant",
                    Arg.Any<CancellationToken>()
                )
                .Returns(-1);
            _repo
                .GetAllAsync(1, 1, tenantId: tenantId, ct: Arg.Any<CancellationToken>())
                .Returns((new System.Collections.Generic.List<MessageTemplate>(), 0));
            _repo
                .GetByKeyAsync("welcome_email", "en", tenantId, Arg.Any<CancellationToken>())
                .Returns((MessageTemplate?)null);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

            var handler = CreateHandler();
            var result = await handler.Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == tenantId),
                    Arg.Any<CancellationToken>()
                );
        }

        [Fact]
        public async Task Handle_CreatesGlobalTemplate_ForPlatformLevelCaller()
        {
            _currentUser.TenantId.Returns((Guid?)null);
            _repo
                .GetByKeyAsync("welcome_email", "en", null, Arg.Any<CancellationToken>())
                .Returns((MessageTemplate?)null);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

            var handler = CreateHandler();
            var result = await handler.Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == null),
                    Arg.Any<CancellationToken>()
                );
            // Platform-level callers are never quota-checked against a concrete tenant bucket.
            await _featureChecker
                .DidNotReceiveWithAnyArgs()
                .GetLimitAsync(default, default!, default);
        }
    }

    // ─── Update ────────────────────────────────────────────────────────────────

    public sealed class UpdateTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private UpdateMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _unitOfWork, _idEncryption, _currentUser);

        private static UpdateMessageTemplateCommand Command() =>
            new(
                Id: "enc-id",
                Subject: "Updated",
                Body: "Updated body",
                IsActive: true,
                Description: null,
                PlaceholderSchema: null,
                DesignVariables: null,
                Category: null,
                Tags: null
            );

        [Fact]
        public async Task Handle_Blocks_TenantScopedCaller_MutatingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null); // global
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid()); // ordinary tenant admin

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_Blocks_TenantScopedCaller_MutatingAnotherTenantsTemplate()
        {
            var templateId = Guid.NewGuid();
            var otherTenantId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: otherTenantId);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid()); // a different tenant than the template's owner

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
        }

        [Fact]
        public async Task Handle_Allows_TenantScopedCaller_MutatingOwnTenantsTemplate()
        {
            var templateId = Guid.NewGuid();
            var tenantId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: tenantId);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(tenantId);

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_Allows_PlatformLevelCaller_MutatingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns((Guid?)null);
            _currentUser.IsSuperAdmin.Returns(true); // platform-level caller, not merely tenant-less

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    // ─── Delete ────────────────────────────────────────────────────────────────

    public sealed class DeleteTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private DeleteMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _unitOfWork, _idEncryption, _currentUser);

        [Fact]
        public async Task Handle_Blocks_TenantScopedCaller_DeletingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());

            var result = await CreateHandler()
                .Handle(new DeleteMessageTemplateCommand("enc-id"), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _repo
                .DidNotReceive()
                .DeleteAsync(Arg.Any<MessageTemplate>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_Allows_PlatformLevelCaller_DeletingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns((Guid?)null);
            _currentUser.IsSuperAdmin.Returns(true); // platform-level caller, not merely tenant-less

            var result = await CreateHandler()
                .Handle(new DeleteMessageTemplateCommand("enc-id"), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo.Received(1).DeleteAsync(template, Arg.Any<CancellationToken>());
        }
    }

    // ─── Clone: never silently mints a new global template from a tenant caller ─

    public sealed class CloneTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private CloneMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _unitOfWork, _idEncryption, _currentUser);

        [Fact]
        public async Task Handle_ScopesCloneToCallersOwnTenant_WhenCloningAGlobalSource()
        {
            var sourceId = Guid.NewGuid();
            var source = MakeTemplate(tenantId: null); // global source, readable by everyone
            source.Id = sourceId;
            _idEncryption.TryDecrypt("enc-id").Returns(sourceId);
            _repo.GetByIdAsync(sourceId, Arg.Any<CancellationToken>()).Returns(source);
            var callerTenantId = Guid.NewGuid();
            _currentUser.TenantId.Returns(callerTenantId);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("cloned-enc-id");

            var result = await CreateHandler()
                .Handle(new CloneMessageTemplateCommand("enc-id", null), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            // The clone must be owned by the caller's own tenant, never inherit the
            // global source's null TenantId — otherwise any tenant admin could mint
            // new platform-wide global templates via Clone.
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == callerTenantId),
                    Arg.Any<CancellationToken>()
                );
        }

        [Fact]
        public async Task Handle_ClonesAsGlobal_ForPlatformLevelCaller()
        {
            var sourceId = Guid.NewGuid();
            var source = MakeTemplate(tenantId: null);
            source.Id = sourceId;
            _idEncryption.TryDecrypt("enc-id").Returns(sourceId);
            _repo.GetByIdAsync(sourceId, Arg.Any<CancellationToken>()).Returns(source);
            _currentUser.TenantId.Returns((Guid?)null);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("cloned-enc-id");

            var result = await CreateHandler()
                .Handle(new CloneMessageTemplateCommand("enc-id", null), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == null),
                    Arg.Any<CancellationToken>()
                );
        }
    }

    // ─── Publish / Archive (Communication.Application) ──────────────────────────

    public sealed class PublishArchiveTests
    {
        private readonly IMessageTemplateRepository _templateRepository =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IMessageTemplateVersionRepository _versionRepository =
            Substitute.For<IMessageTemplateVersionRepository>();
        private readonly ICommunicationUnitOfWork _unitOfWork =
            Substitute.For<ICommunicationUnitOfWork>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        [Fact]
        public async Task Publish_Blocks_TenantScopedCaller_PublishingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());
            var logger = Substitute.For<ILogger<PublishMessageTemplateCommandHandler>>();
            var handler = new PublishMessageTemplateCommandHandler(
                _templateRepository,
                _versionRepository,
                _unitOfWork,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new PublishMessageTemplateCommand(templateId.ToString()),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _versionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }

        [Fact]
        public async Task Publish_Allows_TenantScopedCaller_PublishingOwnTemplate()
        {
            var templateId = Guid.NewGuid();
            var tenantId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: tenantId);
            template.Id = templateId;
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _versionRepository
                .GetLatestVersionAsync(templateId, Arg.Any<CancellationToken>())
                .Returns((Communication.Domain.Entities.MessageTemplateVersion?)null);
            _currentUser.TenantId.Returns(tenantId);
            var logger = Substitute.For<ILogger<PublishMessageTemplateCommandHandler>>();
            var handler = new PublishMessageTemplateCommandHandler(
                _templateRepository,
                _versionRepository,
                _unitOfWork,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new PublishMessageTemplateCommand(templateId.ToString()),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            await _versionRepository
                .Received(1)
                .AddAsync(
                    Arg.Any<Communication.Domain.Entities.MessageTemplateVersion>(),
                    Arg.Any<CancellationToken>()
                );
        }

        [Fact]
        public async Task Archive_Blocks_TenantScopedCaller_ArchivingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());
            var logger = Substitute.For<ILogger<ArchiveMessageTemplateCommandHandler>>();
            var handler = new ArchiveMessageTemplateCommandHandler(
                _templateRepository,
                _unitOfWork,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new ArchiveMessageTemplateCommand(templateId.ToString()),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            template.IsActive.Should().BeTrue("the global template must be left untouched");
        }

        [Fact]
        public async Task Archive_Allows_PlatformLevelCaller_ArchivingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns((Guid?)null);
            _currentUser.IsSuperAdmin.Returns(true); // platform-level caller, not merely tenant-less
            var logger = Substitute.For<ILogger<ArchiveMessageTemplateCommandHandler>>();
            var handler = new ArchiveMessageTemplateCommandHandler(
                _templateRepository,
                _unitOfWork,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new ArchiveMessageTemplateCommand(templateId.ToString()),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            template.IsActive.Should().BeFalse();
        }
    }
}
