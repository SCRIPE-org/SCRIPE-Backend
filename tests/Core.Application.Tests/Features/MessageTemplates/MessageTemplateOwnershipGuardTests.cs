using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using NSubstitute;

namespace Core.Application.Tests.Features.MessageTemplates;

/// <summary>
/// Closes a leftover instance of this session's null-tenant ownership-guard bypass
/// (<c>if (_currentUser.TenantId.HasValue &amp;&amp; row.TenantId != _currentUser.TenantId)</c>,
/// no else branch) found in <see cref="UpdateMessageTemplateCommandHandler"/>,
/// <see cref="DeleteMessageTemplateCommandHandler"/>, and
/// <see cref="ResetMessageTemplateDesignCommandHandler"/> while wiring FLS Tier 2 Wave 5.
///
/// These three handlers live in <c>Core.Application/Features/MessageTemplates</c>, outside every
/// module's own <c>Commands/</c> folder -- exactly the scope gap the original write-path finding
/// (§10) flagged as never having been audited. The morning's fix covered every module folder by
/// name; this file was missed because it isn't under any of them. No test existed for any of these
/// three handlers before this file.
/// </summary>
public sealed class MessageTemplateOwnershipGuardTests
{
    private readonly IMessageTemplateRepository _repo =
        Substitute.For<IMessageTemplateRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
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
            _unitOfWork,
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
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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
            _unitOfWork,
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
            _unitOfWork,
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
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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
            _unitOfWork,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new DeleteMessageTemplateCommand(EncodedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).DeleteAsync(template, Arg.Any<CancellationToken>());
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
            _unitOfWork,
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
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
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
            _unitOfWork,
            _idEncryption,
            _currentUser
        );

        var result = await handler.Handle(
            new ResetMessageTemplateDesignCommand(EncodedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        template.DesignVariables.Should().NotBe("custom");
    }
}
