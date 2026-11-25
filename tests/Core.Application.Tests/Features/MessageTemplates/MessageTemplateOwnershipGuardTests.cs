using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using NSubstitute;

namespace Core.Application.Tests.Features.MessageTemplates;

/// <summary>
/// Verifies null-tenant ownership guards and <see cref="IMessageTemplateRepository.SaveChangesAsync"/>
/// persistence across <see cref="UpdateMessageTemplateCommandHandler"/>,
/// <see cref="DeleteMessageTemplateCommandHandler"/>, and
/// <see cref="ResetMessageTemplateDesignCommandHandler"/>.
/// </summary>
public sealed class MessageTemplateOwnershipGuardTests
{
    private readonly IMessageTemplateRepository _repo =
        Substitute.For<IMessageTemplateRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private static readonly Guid TemplateId = Guid.NewGuid();
    private const string EncodedId = "encoded-template-id";

    private MessageTemplate GlobalTemplate() =>
        new()
        {
            Id = TemplateId,
            Key = "welcome_email",
            Body = "Hello",
            TenantId = null,
        };

    public MessageTemplateOwnershipGuardTests()
    {
        _idEncryption.TryDecrypt(EncodedId).Returns(TemplateId);
    }

    // ── UpdateMessageTemplateCommandHandler ──────────────────────────────────────

    [Fact]
    public async Task Update_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var template = GlobalTemplate();
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        var handler = new UpdateMessageTemplateCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new UpdateMessageTemplateCommand(
                EncodedId,
                "x",
                "y",
                true,
                null,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        template.Body.Should().Be("Hello");
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_ShouldSucceed_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var template = GlobalTemplate();
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var handler = new UpdateMessageTemplateCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new UpdateMessageTemplateCommand(
                EncodedId,
                "x",
                "y",
                true,
                null,
                null,
                null,
                null,
                null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        template.Body.Should().Be("y");
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── DeleteMessageTemplateCommandHandler ──────────────────────────────────────

    [Fact]
    public async Task Delete_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var template = GlobalTemplate();
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        var handler = new DeleteMessageTemplateCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new DeleteMessageTemplateCommand(EncodedId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        await _repo
            .DidNotReceive()
            .DeleteAsync(Arg.Any<MessageTemplate>(), Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_ShouldSucceed_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var template = GlobalTemplate();
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var handler = new DeleteMessageTemplateCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new DeleteMessageTemplateCommand(EncodedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).DeleteAsync(template, Arg.Any<CancellationToken>());
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── ResetMessageTemplateDesignCommandHandler ─────────────────────────────────

    [Fact]
    public async Task ResetDesign_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var template = GlobalTemplate();
        template.DesignVariables = "custom";
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);
        var handler = new ResetMessageTemplateDesignCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new ResetMessageTemplateDesignCommand(EncodedId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        template.DesignVariables.Should().Be("custom");
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetDesign_ShouldSucceed_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var template = GlobalTemplate();
        template.DesignVariables = "custom";
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(template);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        var handler = new ResetMessageTemplateDesignCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new ResetMessageTemplateDesignCommand(EncodedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        template.DesignVariables.Should().NotBe("custom");
        template.DesignVariables.Should().Contain("© {{CurrentYear}} SCRIPE.");
        template.DesignVariables.Should().NotContain("Â©");
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
