using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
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
using static Communication.Application.Tests.MessageTemplateOwnershipTests;

namespace Communication.Application.Tests;

/// <summary>
/// Covers Clone, Publish, and Archive template ownership guards, quota/key-collision checks,
/// and strict encrypted ID decryption via <see cref="IIdEncryptionService"/>.
/// </summary>
public sealed class MessageTemplateCloneAndLifecycleOwnershipTests
{
    public sealed class CloneTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
        private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

        private CloneMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _idEncryption, _currentUser, _featureChecker);

        [Fact]
        public async Task Handle_ScopesCloneToCallersOwnTenant_WhenCloningAGlobalSource()
        {
            var sourceId = Guid.NewGuid();
            var source = MakeTemplate(tenantId: null);
            source.Id = sourceId;
            _idEncryption.TryDecrypt("enc-id").Returns(sourceId);
            _repo.GetByIdAsync(sourceId, Arg.Any<CancellationToken>()).Returns(source);
            var callerTenantId = Guid.NewGuid();
            _currentUser.TenantId.Returns(callerTenantId);
            _featureChecker
                .GetLimitAsync(
                    callerTenantId,
                    "Communication.EmailTemplates.MaxPerTenant",
                    Arg.Any<CancellationToken>()
                )
                .Returns(-1);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("cloned-enc-id");

            var result = await CreateHandler()
                .Handle(new CloneMessageTemplateCommand("enc-id", null), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == callerTenantId),
                    Arg.Any<CancellationToken>()
                );
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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
            _currentUser.IsSuperAdmin.Returns(true);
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
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_BlocksClone_WhenNullTenantCallerIsNotSuperAdmin()
        {
            var sourceId = Guid.NewGuid();
            _idEncryption.TryDecrypt("enc-id").Returns(sourceId);
            _currentUser.TenantId.Returns((Guid?)null);
            _currentUser.IsSuperAdmin.Returns(false);

            var result = await CreateHandler()
                .Handle(new CloneMessageTemplateCommand("enc-id", null), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    public sealed class PublishArchiveTests
    {
        private readonly IMessageTemplateRepository _templateRepository =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IMessageTemplateVersionRepository _versionRepository =
            Substitute.For<IMessageTemplateVersionRepository>();
        private readonly ICommunicationUnitOfWork _unitOfWork =
            Substitute.For<ICommunicationUnitOfWork>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        [Fact]
        public async Task Publish_Blocks_TenantScopedCaller_PublishingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-template-id").Returns(templateId);
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());
            var logger = Substitute.For<ILogger<PublishMessageTemplateCommandHandler>>();
            var handler = new PublishMessageTemplateCommandHandler(
                _templateRepository,
                _versionRepository,
                _unitOfWork,
                _idEncryption,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new PublishMessageTemplateCommand("enc-template-id"),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _versionRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }

        [Fact]
        public async Task Publish_Allows_TenantScopedCaller_PublishingOwnTemplate_WithEncryptedId()
        {
            var templateId = Guid.NewGuid();
            var tenantId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: tenantId);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-template-id").Returns(templateId);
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
                _idEncryption,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new PublishMessageTemplateCommand("enc-template-id"),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            await _versionRepository
                .Received(1)
                .AddAsync(
                    Arg.Any<Communication.Domain.Entities.MessageTemplateVersion>(),
                    Arg.Any<CancellationToken>()
                );
            await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Archive_Blocks_TenantScopedCaller_ArchivingGlobalTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-template-id").Returns(templateId);
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());
            var logger = Substitute.For<ILogger<ArchiveMessageTemplateCommandHandler>>();
            var handler = new ArchiveMessageTemplateCommandHandler(
                _templateRepository,
                _unitOfWork,
                _idEncryption,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new ArchiveMessageTemplateCommand("enc-template-id"),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            template.IsActive.Should().BeTrue();
        }

        [Fact]
        public async Task Archive_Allows_PlatformLevelCaller_ArchivingGlobalTemplate_WithEncryptedId()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-template-id").Returns(templateId);
            _templateRepository
                .GetByIdAsync(templateId, Arg.Any<CancellationToken>())
                .Returns(template);
            _currentUser.TenantId.Returns((Guid?)null);
            _currentUser.IsSuperAdmin.Returns(true);
            var logger = Substitute.For<ILogger<ArchiveMessageTemplateCommandHandler>>();
            var handler = new ArchiveMessageTemplateCommandHandler(
                _templateRepository,
                _unitOfWork,
                _idEncryption,
                logger,
                _currentUser
            );

            var result = await handler.Handle(
                new ArchiveMessageTemplateCommand("enc-template-id"),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
            template.IsActive.Should().BeFalse();
            await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }
}
