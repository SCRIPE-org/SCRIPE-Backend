using AstraFlow.Mapper;
using CustomFields.Application.DTOs;
using CustomFields.Application.Mapping;

namespace CustomFields.Application.Tests.Mapping;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class CustomFieldScopeMappingTests
{
    private readonly IMapper _mapper;

    public CustomFieldScopeMappingTests()
    {
        var codec = Substitute.For<ISecureIdCodec>();
        codec.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _mapper = new AstraFlowObjectMapper(
            new IObjectMappingRule[] { new CustomFieldMappingRule(new SecureIdMapper(codec)) }
        );
    }

    [Theory]
    [InlineData(true, false, CustomFieldScope.Tenant)]
    [InlineData(false, false, CustomFieldScope.PlatformOnly)]
    [InlineData(false, true, CustomFieldScope.Global)]
    public void Map_ShouldDeriveScopeAndDeprecatedIsGlobal_FromTheSourceColumns(
        bool hasTenant,
        bool isGloballyAvailable,
        CustomFieldScope expectedScope
    )
    {
        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = hasTenant ? Guid.NewGuid() : null,
            IsGloballyAvailable = isGloballyAvailable,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt size",
        };

        var detail = _mapper.Map<CustomFieldResponse>(entity);
        var list = _mapper.Map<CustomFieldListResponse>(entity);

        detail.Scope.Should().Be(expectedScope);
        list.Scope.Should().Be(expectedScope);
        detail.IsGlobal.Should().Be(expectedScope == CustomFieldScope.Global);
        list.IsGlobal.Should().Be(expectedScope == CustomFieldScope.Global);
        detail.IsInherited.Should().BeFalse();
        detail.CanManage.Should().BeFalse();
        list.IsInherited.Should().BeFalse();
        list.CanManage.Should().BeFalse();
    }
}
