using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Application.SchemaPortability;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

public sealed class ExportSchemaQueryHandlerTests
{
    private const string SafeMessage =
        "Schema portability is temporarily unavailable while its scope contract is upgraded.";

    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _definitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldGroupRepository _groups = Substitute.For<IFieldGroupRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICustomFieldRestrictionResolver _restrictions =
        Substitute.For<ICustomFieldRestrictionResolver>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ExportSchemaQueryHandler _sut;

    public ExportSchemaQueryHandlerTests()
    {
        _localizer[SchemaPortabilityContainment.MessageKey].Returns(SafeMessage);
        _sut = new ExportSchemaQueryHandler(
            _fields,
            _definitions,
            _groups,
            _entityTypes,
            _restrictions,
            _localizer
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("contacts.person")]
    [InlineData("unregistered-and-untrusted")]
    public async Task Handle_ShouldReturnStableConflictBeforeValidationOrRepositoryAccess(
        string? entityTypeKey
    )
    {
        var result = await _sut.Handle(
            new ExportSchemaQuery(entityTypeKey),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(SchemaPortabilityContainment.ErrorCode);
        result.Error.Message.Should().Be(SafeMessage);

        _fields.ReceivedCalls().Should().BeEmpty();
        _definitions.ReceivedCalls().Should().BeEmpty();
        _groups.ReceivedCalls().Should().BeEmpty();
        _entityTypes.ReceivedCalls().Should().BeEmpty();
        _restrictions.ReceivedCalls().Should().BeEmpty();
    }
}
