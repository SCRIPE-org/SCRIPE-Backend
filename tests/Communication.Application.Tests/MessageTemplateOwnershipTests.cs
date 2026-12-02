using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// Covers tenant ownership, global override creation, and <see cref="IMessageTemplateRepository.SaveChangesAsync"/>
/// persistence on Create, Update, and Delete message template handlers.
/// </summary>
public sealed class MessageTemplateOwnershipTests
{
    internal static MessageTemplate MakeTemplate(Guid? tenantId) =>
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

    public sealed class CreateTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private CreateMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _idEncryption, _featureChecker, _currentUser);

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

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == tenantId),
                    Arg.Any<CancellationToken>()
                );
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AllowsTenantScopedCaller_ToOverrideExistingGlobalTemplateKey()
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
            // GetByKeyAsync falls back to the global (TenantId == null) template when no tenant override exists yet
            _repo
                .GetByKeyAsync("welcome_email", "en", tenantId, Arg.Any<CancellationToken>())
                .Returns(MakeTemplate(tenantId: null));
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-override-id");

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            result.Value.Should().Be("encrypted-override-id");
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t =>
                        t.TenantId == tenantId && t.Key == "welcome_email"
                    ),
                    Arg.Any<CancellationToken>()
                );
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_CreatesGlobalTemplate_ForPlatformLevelCaller()
        {
            _currentUser.TenantId.Returns((Guid?)null);
            _repo
                .GetByKeyAsync("welcome_email", "en", null, Arg.Any<CancellationToken>())
                .Returns((MessageTemplate?)null);
            _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo
                .Received(1)
                .AddAsync(
                    Arg.Is<MessageTemplate>(t => t.TenantId == null),
                    Arg.Any<CancellationToken>()
                );
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
            await _featureChecker
                .DidNotReceiveWithAnyArgs()
                .GetLimitAsync(default, default!, default);
        }
    }

    public sealed class UpdateTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private UpdateMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _idEncryption, _currentUser);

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
            var template = MakeTemplate(tenantId: null);
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.Error.Type.Should().Be(ErrorType.NotFound);
            await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_Blocks_TenantScopedCaller_MutatingAnotherTenantsTemplate()
        {
            var templateId = Guid.NewGuid();
            var template = MakeTemplate(tenantId: Guid.NewGuid());
            template.Id = templateId;
            _idEncryption.TryDecrypt("enc-id").Returns(templateId);
            _repo.GetByIdAsync(templateId, Arg.Any<CancellationToken>()).Returns(template);
            _currentUser.TenantId.Returns(Guid.NewGuid());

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
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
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
            _currentUser.IsSuperAdmin.Returns(true);

            var result = await CreateHandler().Handle(Command(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    public sealed class DeleteTests
    {
        private readonly IMessageTemplateRepository _repo =
            Substitute.For<IMessageTemplateRepository>();
        private readonly IIdEncryptionService _idEncryption =
            Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

        private DeleteMessageTemplateCommandHandler CreateHandler() =>
            new(_repo, _idEncryption, _currentUser);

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
            _currentUser.IsSuperAdmin.Returns(true);

            var result = await CreateHandler()
                .Handle(new DeleteMessageTemplateCommand("enc-id"), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            await _repo.Received(1).DeleteAsync(template, Arg.Any<CancellationToken>());
            await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }
}
