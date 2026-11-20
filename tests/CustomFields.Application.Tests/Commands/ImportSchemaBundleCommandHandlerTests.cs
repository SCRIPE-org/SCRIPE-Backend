using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.SchemaPortability;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

public sealed class ImportSchemaBundleCommandHandlerTests
{
    private const string SafeMessage =
        "Schema portability is temporarily unavailable while its scope contract is upgraded.";

    private readonly IFieldGroupRepository _groups = Substitute.For<IFieldGroupRepository>();
    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _definitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _versions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _options = Substitute.For<IFieldOptionRepository>();
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder =
        Substitute.For<IFieldDefinitionBundleBuilder>();
    private readonly IValueTypeHandlerRegistry _valueTypes =
        Substitute.For<IValueTypeHandlerRegistry>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ImportSchemaBundleCommandHandler _sut;

    public ImportSchemaBundleCommandHandlerTests()
    {
        _localizer[SchemaPortabilityContainment.MessageKey].Returns(SafeMessage);
        _sut = new ImportSchemaBundleCommandHandler(
            _groups,
            _fields,
            _definitions,
            _versions,
            _options,
            _bundleBuilder,
            _valueTypes,
            _entityTypes,
            _currentUser,
            _unitOfWork,
            _localizer
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnStableConflictBeforeInspectingAValidBundle()
    {
        var bundle = new SchemaBundle(SchemaBundle.CurrentFormatVersion, null, [], []);

        await AssertContainedAsync(bundle);
    }

    [Fact]
    public async Task Handle_ShouldReturnTheSameConflictBeforeInspectingANullBundle()
    {
        await AssertContainedAsync(null!);
    }

    [Fact]
    public async Task Handle_ShouldReturnTheSameConflictBeforeShapeOrVersionValidation()
    {
        var malformed = new SchemaBundle(int.MaxValue, "untrusted", null!, null!);

        await AssertContainedAsync(malformed);
    }

    private async Task AssertContainedAsync(SchemaBundle bundle)
    {
        var result = await _sut.Handle(
            new ImportSchemaBundleCommand(bundle),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(SchemaPortabilityContainment.ErrorCode);
        result.Error.Message.Should().Be(SafeMessage);

        _groups.ReceivedCalls().Should().BeEmpty();
        _fields.ReceivedCalls().Should().BeEmpty();
        _definitions.ReceivedCalls().Should().BeEmpty();
        _versions.ReceivedCalls().Should().BeEmpty();
        _options.ReceivedCalls().Should().BeEmpty();
        _bundleBuilder.ReceivedCalls().Should().BeEmpty();
        _valueTypes.ReceivedCalls().Should().BeEmpty();
        _entityTypes.ReceivedCalls().Should().BeEmpty();
        _currentUser.ReceivedCalls().Should().BeEmpty();
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
    }
}
