using AstraFlow.Assertions;
using AstraFlow.Mapper;
using CustomFields.Application.DTOs;
using CustomFields.Application.Mapping;
using CustomFields.Domain.Entities;
using NSubstitute;

namespace CustomFields.Application.Tests.Mapping;

/// <summary>
/// Fix round 1 -- closes a gap the review flagged as unverified: every other test in this
/// module substitutes <see cref="IMapper"/>, so nothing exercised the REAL AstraFlow mapper
/// pipeline for the list shape <c>GetFieldGroupsQueryHandler</c> actually calls
/// (<c>Map&lt;List&lt;FieldGroupResponse&gt;&gt;</c>). <see cref="FieldGroupMappingRule"/>
/// only declares the single-element pair (<c>FieldGroup -&gt; FieldGroupResponse</c>) --
/// this proves the real <see cref="AstraFlowObjectMapper"/> can still resolve and map a
/// LIST of that pair by mapping each element through the declared rule, the same idiom
/// already in production for CustomFieldMappingRule/GetCustomFieldsQueryHandler.
/// </summary>
public sealed class FieldGroupMappingRuleTests
{
    private readonly ISecureIdCodec _idCodec = Substitute.For<ISecureIdCodec>();
    private readonly IMapper _mapper;

    public FieldGroupMappingRuleTests()
    {
        _idCodec.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var rule = new FieldGroupMappingRule(new SecureIdMapper(_idCodec));
        _mapper = new AstraFlowObjectMapper(new IObjectMappingRule[] { rule });
    }

    [Fact]
    public void Map_SingleElement_ProducesTheExpectedFieldGroupResponse()
    {
        var tenantId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            LabelEn = "Contact Details",
            LabelAr = "تفاصيل الاتصال",
            SortOrder = 3,
        };

        var response = _mapper.Map<FieldGroupResponse>(group);

        response.Id.Should().Be($"enc-{group.Id}");
        response.EntityTypeKey.Should().Be("contacts.person");
        response.LabelEn.Should().Be("Contact Details");
        response.LabelAr.Should().Be("تفاصيل الاتصال");
        response.SortOrder.Should().Be(3);
        response.IsGlobal.Should().BeFalse();
    }

    [Fact]
    public void Map_List_ProducesOneResponsePerElement_InOrder()
    {
        // This is the exact shape GetFieldGroupsQueryHandler calls -- proving the real
        // mapper (not a substitute) resolves a List<FieldGroupResponse> target by mapping
        // each FieldGroup element through the declared single-element rule.
        var globalGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
            LabelEn = "Global",
        };
        var tenantGroup = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
            LabelEn = "Tenant-owned",
        };

        var result = _mapper.Map<List<FieldGroupResponse>>(
            new List<FieldGroup> { globalGroup, tenantGroup }
        );

        result.Should().HaveCount(2);
        result[0].Id.Should().Be($"enc-{globalGroup.Id}");
        result[0].LabelEn.Should().Be("Global");
        result[0].IsGlobal.Should().BeTrue();
        result[1].Id.Should().Be($"enc-{tenantGroup.Id}");
        result[1].LabelEn.Should().Be("Tenant-owned");
        result[1].IsGlobal.Should().BeFalse();
    }

    [Fact]
    public void Map_EmptyList_ProducesAnEmptyList()
    {
        var result = _mapper.Map<List<FieldGroupResponse>>(new List<FieldGroup>());

        result.Should().BeEmpty();
    }
}
