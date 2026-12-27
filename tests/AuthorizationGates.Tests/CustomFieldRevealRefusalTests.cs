using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

public sealed class CustomFieldRevealRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();
    private readonly TwoModuleEntityTypeRegistry _entityTypes = new();
    private readonly TenantScopedEntityExistenceRegistry _existence = new();

    private RevealCustomFieldValueCommandHandler BuildHandler(ICurrentUser caller)
    {
        return new RevealCustomFieldValueCommandHandler(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<ICustomFieldValueRepository>(),
            Substitute.For<IEntityFieldValueRepository>(),
            _entityTypes,
            _existence,
            caller,
            _enc,
            Substitute.For<IFieldEncryptionService>(),
            Substitute.For<IAuditService>(),
            _l,
            new CustomFieldRestrictionResolver(
                caller,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            Substitute.For<IValueTypeHandlerRegistry>(),
            Options.Create(new CustomFieldsCutoverOptions()),
            Substitute.For<IFeatureChecker>(),
            [],
            NullLogger<RevealCustomFieldValueCommandHandler>.Instance
        );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RevealCustomFieldValueCommandHandler),
        "viewing sensitive custom field values requires resource view or custom-fields.view-sensitive permission"
    )]
    public async Task Reveal_ShouldRefuse_WhenCallerHoldsNoPermissionAtAll()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var result = await BuildHandler(caller)
            .Handle(
                new RevealCustomFieldValueCommand(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    "enc-id",
                    "field1"
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Reveal_ShouldReachPastTheGate_WhenCallerHoldsResourceViewPermission()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.view");

        var result = await BuildHandler(caller)
            .Handle(
                new RevealCustomFieldValueCommand(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    "enc-id",
                    "field1"
                ),
                CancellationToken.None
            );

        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Reveal_ShouldReachPastTheGate_WhenCallerHoldsSensitiveViewPermission()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("custom-fields.view-sensitive");

        var result = await BuildHandler(caller)
            .Handle(
                new RevealCustomFieldValueCommand(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    "enc-id",
                    "field1"
                ),
                CancellationToken.None
            );

        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }
}
