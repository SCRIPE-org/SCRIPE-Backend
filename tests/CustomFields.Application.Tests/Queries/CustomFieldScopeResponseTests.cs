using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class CustomFieldScopeResponseTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICustomFieldScopePolicy _scopePolicy =
        Substitute.For<ICustomFieldScopePolicy>();

    [Fact]
    public async Task List_ShouldProjectContextSpecificInheritanceAndManageability_ForEverySourceEntity()
    {
        var global = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            IsGloballyAvailable = true,
        };
        var tenant = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            IsGloballyAvailable = false,
        };
        var entities = new List<Entity> { global, tenant };
        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns((entities, 2));
        _mapper
            .Map<List<CustomFieldListResponse>>(entities)
            .Returns(
                new List<CustomFieldListResponse> { ListResponse("global"), ListResponse("tenant") }
            );
        _scopePolicy
            .ResolveExistingScope(global)
            .Returns(
                new CustomFieldScopeDecision(CustomFieldScope.Global, null, true, false, true)
            );
        _scopePolicy
            .ResolveExistingScope(tenant)
            .Returns(
                new CustomFieldScopeDecision(
                    CustomFieldScope.Tenant,
                    tenant.TenantId,
                    false,
                    true,
                    false
                )
            );
        var handler = new GetCustomFieldsQueryHandler(_repository, _mapper, _scopePolicy);

        var result = await handler.Handle(new GetCustomFieldsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].Scope.Should().Be(CustomFieldScope.Global);
        result.Value.Items[0].IsGlobal.Should().BeTrue();
        result.Value.Items[0].IsInherited.Should().BeTrue();
        result.Value.Items[0].CanManage.Should().BeFalse();
        result.Value.Items[1].Scope.Should().Be(CustomFieldScope.Tenant);
        result.Value.Items[1].IsGlobal.Should().BeFalse();
        result.Value.Items[1].IsInherited.Should().BeFalse();
        result.Value.Items[1].CanManage.Should().BeTrue();
    }

    [Fact]
    public async Task Detail_ShouldProjectAllScopeAffordances_FromTheLoadedSourceEntity()
    {
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            TenantId = null,
            IsGloballyAvailable = false,
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _mapper.Map<CustomFieldResponse>(entity).Returns(DetailResponse());
        _scopePolicy
            .ResolveExistingScope(entity)
            .Returns(
                new CustomFieldScopeDecision(
                    CustomFieldScope.PlatformOnly,
                    null,
                    false,
                    true,
                    false
                )
            );
        var handler = new GetCustomFieldByIdQueryHandler(
            _repository,
            _fieldDefinitions,
            _idEncryption,
            _mapper,
            _localizer,
            _scopePolicy
        );

        var result = await handler.Handle(
            new GetCustomFieldByIdQuery("enc-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Scope.Should().Be(CustomFieldScope.PlatformOnly);
        result.Value.IsGlobal.Should().BeFalse();
        result.Value.IsInherited.Should().BeFalse();
        result.Value.CanManage.Should().BeTrue();
    }

    private static CustomFieldListResponse ListResponse(string id) =>
        new(
            id,
            "contacts.person",
            "key",
            "Label",
            null,
            CustomFieldValueType.Text,
            false,
            0,
            true,
            DateTime.UtcNow,
            false
        );

    private static CustomFieldResponse DetailResponse() =>
        new(
            "enc-id",
            "contacts.person",
            "key",
            "Label",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            null,
            0,
            true,
            DateTime.UtcNow,
            null
        );
}
