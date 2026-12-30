using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Services;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Tier 1 field-level security, slice 4 (pre-plan ruling R6), the CustomFields side of
/// the cross-module contract. Identity's restriction-mutation paths
/// (AssignPermissionsToRoleCommandHandler, SetGroupRestrictionsCommandHandler) call this
/// to reject a restriction that would collide with a field already marked required.
///
/// A permission resource can in principle back more than one registered entity type, so
/// the multi-entity-type case below is not a hypothetical -- it is the reason this
/// service enumerates the registry rather than resolving one entity type directly.
/// </summary>
public sealed class CustomFieldRequiredFieldsQueryServiceTests
{
    private const string Resource = "person-profiles";

    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();

    private CustomFieldRequiredFieldsQueryService Build() => new(_entityTypes, _repository);

    private static EntityTypeItem ContactPerson(string resource = Resource) =>
        new("contacts.person", "Contacts", "Person", "شخص", resource);

    private static Entity Field(string key, bool required) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
            Key = key,
            LabelEn = key,
            ValueType = CustomFieldValueType.Text,
            IsRequired = required,
            IsActive = true,
        };

    [Fact]
    public async Task GetRequiredFieldKeysAsync_ShouldReturnOnlyTheRequiredKeys()
    {
        _entityTypes.GetAll().Returns(new[] { ContactPerson() });
        _repository
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    Field("salary", required: true),
                    Field("nickname", required: false),
                }
            );

        var result = await Build().GetRequiredFieldKeysAsync(Resource, CancellationToken.None);

        result.Should().BeEquivalentTo(["salary"], options => options.IgnoringCollectionOrder());
    }

    [Fact]
    public async Task GetRequiredFieldKeysAsync_ShouldBeEmpty_WhenNothingIsRequired()
    {
        _entityTypes.GetAll().Returns(new[] { ContactPerson() });
        _repository
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { Field("nickname", required: false) });

        var result = await Build().GetRequiredFieldKeysAsync(Resource, CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GetRequiredFieldKeysAsync_ShouldBeEmpty_WhenTheResourceHasNoRegisteredEntityType()
    {
        _entityTypes.GetAll().Returns(new[] { ContactPerson("users") });

        var result = await Build().GetRequiredFieldKeysAsync(Resource, CancellationToken.None);

        result.Should().BeEmpty();
        await _repository.DidNotReceiveWithAnyArgs().GetActiveByEntityTypeAsync(default!, default);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task GetRequiredFieldKeysAsync_ShouldBeEmpty_ForABlankResource(string? resource)
    {
        var result = await Build().GetRequiredFieldKeysAsync(resource!, CancellationToken.None);

        result.Should().BeEmpty();
        _entityTypes.DidNotReceive().GetAll();
    }

    [Fact]
    public async Task GetRequiredFieldKeysAsync_ShouldMatchTheResourceCaseInsensitively()
    {
        _entityTypes.GetAll().Returns(new[] { ContactPerson("Person-Profiles") });
        _repository
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { Field("salary", required: true) });

        var result = await Build()
            .GetRequiredFieldKeysAsync("person-profiles", CancellationToken.None);

        result.Should().BeEquivalentTo(["salary"], options => options.IgnoringCollectionOrder());
    }

    [Fact]
    public async Task GetRequiredFieldKeysAsync_ShouldUnionAcrossEveryEntityTypeSharingTheResource()
    {
        // Not a hypothetical: PermissionResource is per entity type, not per key, so
        // nothing in IEntityTypeRegistry's own contract forbids two entity types
        // registering under the same resource. If this service resolved only the
        // FIRST match, a required field on the second entity type would be silently
        // missed and the R6 guard it backs would let a real conflict through.
        _entityTypes
            .GetAll()
            .Returns(
                new[]
                {
                    ContactPerson(),
                    new EntityTypeItem(
                        "contact.contact",
                        "Contacts",
                        "Contact",
                        "جهة اتصال",
                        Resource
                    ),
                }
            );
        _repository
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { Field("salary", required: true) });
        _repository
            .GetActiveByEntityTypeAsync("contact.contact", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { Field("taxId", required: true) });

        var result = await Build().GetRequiredFieldKeysAsync(Resource, CancellationToken.None);

        result.Should().BeEquivalentTo("salary", "taxId");
    }
}
