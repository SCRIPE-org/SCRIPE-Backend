using AstraFlow.Mapper;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class GetCustomFieldsQueryHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ICustomFieldScopePolicy _scopePolicy =
        Substitute.For<ICustomFieldScopePolicy>();
    private readonly GetCustomFieldsQueryHandler _handler;

    public GetCustomFieldsQueryHandlerTests()
    {
        _handler = new GetCustomFieldsQueryHandler(_repository, _mapper, _scopePolicy);
    }

    [Fact]
    public async Task Handle_ShouldSurfaceIsGlobal_ForEachMappedItem()
    {
        // A GLOBAL definition (TenantId == null) must round-trip IsGlobal = true through
        // the handler untouched, so the frontend can badge it -- otherwise a tenant admin
        // sees platform-owned rows indistinguishable from their own and only discovers the
        // difference via a confusing NotFound on edit/delete.
        var query = new GetCustomFieldsQuery();
        var globalEntity = new Entity { Id = Guid.NewGuid(), TenantId = null };
        var tenantEntity = new Entity { Id = Guid.NewGuid(), TenantId = Guid.NewGuid() };
        var items = new List<Entity> { globalEntity, tenantEntity };

        _repository
            .GetPagedAsync(1, 20, null, null, Arg.Any<CancellationToken>())
            .Returns((items, 2));

        var mappedResponses = new List<CustomFieldListResponse>
        {
            new(
                "id1",
                "contacts.person",
                "k1",
                "L1",
                null,
                CustomFieldValueType.Text,
                false,
                0,
                true,
                DateTime.UtcNow,
                true
            ),
            new(
                "id2",
                "contacts.person",
                "k2",
                "L2",
                null,
                CustomFieldValueType.Text,
                false,
                0,
                true,
                DateTime.UtcNow,
                false
            ),
        };
        _mapper.Map<List<CustomFieldListResponse>>(items).Returns(mappedResponses);
        _scopePolicy
            .ResolveExistingScope(globalEntity)
            .Returns(
                new CustomFieldScopeDecision(CustomFieldScope.Global, null, true, false, false)
            );
        _scopePolicy
            .ResolveExistingScope(tenantEntity)
            .Returns(
                new CustomFieldScopeDecision(
                    CustomFieldScope.Tenant,
                    tenantEntity.TenantId,
                    false,
                    false,
                    false
                )
            );

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items[0].IsGlobal.Should().BeTrue();
        result.Value.Items[1].IsGlobal.Should().BeFalse();
    }
}
