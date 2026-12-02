using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace CustomFields.Application.Tests.Services;

public sealed class SetupAccountCustomFieldServiceTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly IValueTypeHandlerRegistry _registry =
        Substitute.For<IValueTypeHandlerRegistry>();
    private readonly ILogger<SetupAccountCustomFieldService> _logger = Substitute.For<
        ILogger<SetupAccountCustomFieldService>
    >();

    private readonly SetupAccountCustomFieldService _service;
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();

    public SetupAccountCustomFieldServiceTests()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(c => c.Arg<string>());
        var textLogger = Substitute.For<ILogger<TextValueTypeHandler>>();
        var textHandler = new TextValueTypeHandler(localizer, textLogger);

        _registry
            .TryGet(CustomFieldValueType.Text, out Arg.Any<IValueTypeHandler>()!)
            .Returns(x =>
            {
                x[1] = textHandler;
                return true;
            });

        _service = new SetupAccountCustomFieldService(
            _definitions,
            _values,
            _unitOfWork,
            _registry,
            _logger
        );
    }

    [Fact]
    public async Task GetFieldsForSetupAsync_ReturnsActiveDefinitionsWithValues()
    {
        var fieldId = Guid.NewGuid();
        var definitions = new List<CustomField>
        {
            new()
            {
                Id = fieldId,
                Key = "nationality",
                LabelEn = "Nationality",
                ValueType = CustomFieldValueType.Text,
                IsRequired = true,
                Sensitivity = FieldSensitivity.Confidential,
                SortOrder = 1,
            },
        };

        var storedValues = new List<CustomFieldValue>
        {
            new()
            {
                Id = Guid.NewGuid(),
                CustomFieldId = fieldId,
                OwnerEntityId = _ownerId,
                TenantId = _tenantId,
                EntityTypeKey = "identity.admin",
                ValueText = "Egyptian",
            },
        };

        _definitions
            .GetActiveForTenantOrGlobalAsync(
                "identity.admin",
                _tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(definitions);
        _values
            .GetByOwnerIgnoringTenantAsync("identity.admin", _ownerId, Arg.Any<CancellationToken>())
            .Returns(storedValues);

        var result = await _service.GetFieldsForSetupAsync("identity.admin", _ownerId, _tenantId);

        result.Should().HaveCount(1);
        var field = result[0];
        field.Key.Should().Be("nationality");
        field.LabelEn.Should().Be("Nationality");
        field.IsRequired.Should().BeTrue();
        field.Sensitivity.Should().Be((int)FieldSensitivity.Confidential);
        field.CurrentValue.Should().Be("Egyptian");
    }

    [Fact]
    public async Task SaveFieldsFromSetupAsync_WhenRequiredFieldMissing_ReturnsValidationError()
    {
        var fieldId = Guid.NewGuid();
        var definitions = new List<CustomField>
        {
            new()
            {
                Id = fieldId,
                Key = "national_id",
                LabelEn = "National ID",
                ValueType = CustomFieldValueType.Text,
                IsRequired = true,
                Sensitivity = FieldSensitivity.Restricted,
            },
        };

        _definitions
            .GetActiveForTenantOrGlobalAsync(
                "identity.admin",
                _tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(definitions);
        _values
            .GetByOwnerIgnoringTenantAsync("identity.admin", _ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomFieldValue>());

        var values = new Dictionary<string, object?> { ["other_field"] = "value" };

        var result = await _service.SaveFieldsFromSetupAsync(
            "identity.admin",
            _ownerId,
            _tenantId,
            values
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Contain("National ID");
    }

    [Fact]
    public async Task SaveFieldsFromSetupAsync_WhenValid_AddsAndSavesValues()
    {
        var fieldId = Guid.NewGuid();
        var definitions = new List<CustomField>
        {
            new()
            {
                Id = fieldId,
                Key = "national_id",
                LabelEn = "National ID",
                ValueType = CustomFieldValueType.Text,
                IsRequired = true,
                Sensitivity = FieldSensitivity.Restricted,
            },
        };

        _definitions
            .GetActiveForTenantOrGlobalAsync(
                "identity.admin",
                _tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(definitions);
        _values
            .GetByOwnerIgnoringTenantAsync("identity.admin", _ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomFieldValue>());

        var values = new Dictionary<string, object?> { ["national_id"] = "1234567890" };

        var result = await _service.SaveFieldsFromSetupAsync(
            "identity.admin",
            _ownerId,
            _tenantId,
            values
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<CustomFieldValue>(v =>
                    v.CustomFieldId == fieldId
                    && v.OwnerEntityId == _ownerId
                    && v.ValueText == "1234567890"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
