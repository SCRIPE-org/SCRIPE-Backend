using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Policies;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Security;

public sealed class CreateCustomFieldKeyGateTests
{
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IValueTypeHandlerRegistry _registry =
        Substitute.For<IValueTypeHandlerRegistry>();
    private readonly ICustomFieldScopePolicy _scopePolicy =
        Substitute.For<ICustomFieldScopePolicy>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IFieldGroupRepository _fieldGroups = Substitute.For<IFieldGroupRepository>();
    private readonly IFieldRestrictionQuery _fieldRestrictions =
        Substitute.For<IFieldRestrictionQuery>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ITenantEncryptionKeyRepository _tenantKeys =
        Substitute.For<ITenantEncryptionKeyRepository>();
    private readonly IKeyManagementProvider _platformKeyProvider =
        Substitute.For<IKeyManagementProvider>();

    private readonly CreateCustomFieldValidator _validator;

    public CreateCustomFieldKeyGateTests()
    {
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(1));
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        _entityTypes.IsRegistered(Arg.Any<string>()).Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(
                    _localizer,
                    Microsoft
                        .Extensions
                        .Logging
                        .Abstractions
                        .NullLogger<TextValueTypeHandler>
                        .Instance
                ),
            }
        );

        _repository
            .KeyExistsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _validator = new CreateCustomFieldValidator(
            _entityTypes,
            _registry,
            _scopePolicy,
            _featureChecker,
            _repository,
            _idEncryption,
            sets: null,
            setVersions: null,
            items: null,
            _fieldGroups,
            _fieldRestrictions,
            _localizer,
            _tenantKeys,
            _platformKeyProvider
        );
    }

    [Fact]
    public async Task ValidateAsync_WhenFieldIsConfidential_AndTenantKeyNotActive_ShouldReturnError()
    {
        var tenantId = Guid.NewGuid();
        _scopePolicy
            .ResolveCreateScope(Arg.Any<CustomFieldScope?>(), Arg.Any<bool?>())
            .Returns(
                Result<CustomFieldScopeDecision>.Success(
                    new CustomFieldScopeDecision(
                        CustomFieldScope.Tenant,
                        tenantId,
                        false,
                        false,
                        false
                    )
                )
            );

        _tenantKeys
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns((CustomFieldTenantEncryptionKey?)null);

        var request = new CreateCustomFieldCommand(
            "contacts.person",
            "ssn",
            "SSN",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            Sensitivity: FieldSensitivity.Confidential
        );

        var result = await _validator.ValidateAsync(request, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED");
    }

    [Fact]
    public async Task ValidateAsync_WhenFieldIsConfidential_AndTenantKeyIsActive_ShouldSucceed()
    {
        var tenantId = Guid.NewGuid();
        _scopePolicy
            .ResolveCreateScope(Arg.Any<CustomFieldScope?>(), Arg.Any<bool?>())
            .Returns(
                Result<CustomFieldScopeDecision>.Success(
                    new CustomFieldScopeDecision(
                        CustomFieldScope.Tenant,
                        tenantId,
                        false,
                        false,
                        false
                    )
                )
            );

        var activeKey = new CustomFieldTenantEncryptionKey
        {
            TenantId = tenantId,
            TenantCode = "TENANT_OK",
            Status = EncryptionKeyStatus.Active,
            ActiveVersion = 1,
            EncryptedTenantSecret = "encSecret123",
        };
        _tenantKeys.GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(activeKey);

        var request = new CreateCustomFieldCommand(
            "contacts.person",
            "ssn",
            "SSN",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            Sensitivity: FieldSensitivity.Confidential
        );

        var result = await _validator.ValidateAsync(request, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }
}
