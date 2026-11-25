using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using NSubstitute;

namespace Core.Application.Tests.Features.MessageTemplates;

/// <summary>
/// Verifies blanket field-level security restriction enforcement in front of
/// <see cref="UpdateMessageTemplateCommandHandler"/> and <see cref="IMessageTemplateRepository.SaveChangesAsync"/>.
/// </summary>
public sealed class UpdateMessageTemplateFieldRestrictionTests
{
    private readonly IMessageTemplateRepository _repo =
        Substitute.For<IMessageTemplateRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly UpdateMessageTemplateCommandHandler _handler;

    private static readonly Guid TemplateId = Guid.NewGuid();
    private const string EncodedId = "encoded-template-id";
    private readonly MessageTemplate _template;

    public UpdateMessageTemplateFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _idEncryption.TryDecrypt(EncodedId).Returns(TemplateId);

        _template = new MessageTemplate
        {
            Id = TemplateId,
            Key = "welcome_email",
            Body = "Hello",
            Subject = "Welcome",
        };
        _repo.GetByIdAsync(TemplateId, Arg.Any<CancellationToken>()).Returns(_template);

        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);

        _handler = new UpdateMessageTemplateCommandHandler(
            _repo,
            _idEncryption,
            _currentUser
        );
    }

    private static UpdateMessageTemplateCommand BuildCommand() =>
        new(EncodedId, "New Subject", "New body", true, "desc", null, null, null, null);

    private static IRestrictedFieldsResolver BuildResolver(params string[] restrictedFields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync("messagetemplates", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
        return resolver;
    }

    private FieldRestrictionEnforcementBehavior<UpdateMessageTemplateCommand, Result> BuildBehavior(
        IRestrictedFieldsResolver resolver
    ) => new(resolver, _localizer);

    [Fact]
    public void Command_ImplementsBlanketRestrictedWrite_ForMessageTemplatesResource()
    {
        var command = BuildCommand();

        command.Should().BeAssignableTo<IBlanketRestrictedWrite>();
        ((IBlanketRestrictedWrite)command).RestrictableResource.Should().Be("messagetemplates");
    }

    [Fact]
    public async Task Handle_NothingRestrictedOnMessageTemplates_BehavesExactlyAsBefore()
    {
        var resolver = BuildResolver();
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        RequestHandlerDelegate<Result> next = () =>
            _handler.Handle(command, CancellationToken.None);

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _template.Subject.Should().Be("New Subject");
        _template.Body.Should().Be("New body");
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AnyFieldRestrictedOnMessageTemplates_ReturnsForbidden_AndTemplateIsUnchanged()
    {
        var resolver = BuildResolver("SomeUnrelatedRestrictedField");
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var handlerWasCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            handlerWasCalled = true;
            return _handler.Handle(command, CancellationToken.None);
        };

        var result = await behavior.Handle(command, next, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);

        handlerWasCalled.Should().BeFalse();
        _template.Subject.Should().Be("Welcome");
        _template.Body.Should().Be("Hello");
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RestrictionOnADifferentResource_IsUnaffected()
    {
        var resolver = BuildResolver();
        resolver
            .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["Email"], StringComparer.OrdinalIgnoreCase))
            );
        var behavior = BuildBehavior(resolver);
        var command = BuildCommand();

        var result = await behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _template.Subject.Should().Be("New Subject");
    }
}
