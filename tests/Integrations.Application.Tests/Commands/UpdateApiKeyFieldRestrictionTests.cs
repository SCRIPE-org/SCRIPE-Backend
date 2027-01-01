using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Integrations.Application.Tests.Commands;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateApiKeyCommand"/> ("integrations" resource -- the same resource key as
/// <see cref="UpdateIntegrationCommand"/>, since both write through the Integrations controller
/// with no per-command <c>[Resource]</c> override) per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateApiKeyCommandHandler.Handle"/> as the pipeline's
/// <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the handler's own
/// infra dependencies are mocked, so a rejection here means the handler genuinely never ran and
/// the entity's fields genuinely never changed.
///
/// Unlike <see cref="UpdateIntegrationCommand"/>, every restriction candidate here
/// (<c>Name</c>, <c>Description</c>, <c>Scopes</c>, <c>IpWhitelist</c>) is already fully
/// patch-safe -- the handler guards each with <c>!= null</c> -- so this suite also covers the
/// omission-passthrough case per field.
/// </summary>
public sealed class UpdateApiKeyFieldRestrictionTests
{
    private readonly IRepository<ApiKey, Guid> _repository = Substitute.For<
        IRepository<ApiKey, Guid>
    >();
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo = Substitute.For<
        IRepository<ApiKeyScopeChangeLog, Guid>
    >();
    private readonly IIntegrationsUnitOfWork _unitOfWork =
        Substitute.For<IIntegrationsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateApiKeyCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<UpdateApiKeyCommand, Result> _behavior;
    private readonly ApiKey _entity;

    private readonly Guid _keyId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string EncryptedKeyId = "encrypted-api-key-id";
    private const string OriginalName = "Original Key";
    private const string OriginalDescription = "Original description";
    private const string OriginalScopes = "apikeys.view";
    private const string OriginalIpWhitelist = "203.0.113.10";

    public UpdateApiKeyFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedKeyId).Returns(_keyId);
        // Default both unioned FLS resources to empty so tests only need to specify the active policy.
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase))
            );

        _entity = new ApiKey
        {
            Id = _keyId,
            TenantId = _tenantId,
            Name = OriginalName,
            Description = OriginalDescription,
            Scopes = OriginalScopes,
            IpWhitelist = OriginalIpWhitelist,
            Prefix = "prefix",
            KeyHash = "hash",
        };
        _repository.GetByIdAsync(_keyId, Arg.Any<CancellationToken>()).Returns(_entity);

        _handler = new UpdateApiKeyCommandHandler(
            _repository,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateApiKeyCommand, Result>(
            _restrictedFieldsResolver,
            _localizer
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private static UpdateApiKeyCommand BaseCommand(
        string? name = null,
        string? description = null,
        string? scopes = null,
        string? ipWhitelist = null
    ) =>
        new(
            EncryptedKeyId,
            Guid.Empty, // overwritten per-test where TenantId matters
            name,
            description,
            scopes,
            null,
            null,
            null,
            null,
            null,
            ipWhitelist,
            "user-123",
            "User Name"
        );

    private UpdateApiKeyCommand WithTenant(UpdateApiKeyCommand command) =>
        command with
        {
            TenantId = _tenantId,
        };

    private Task<Result> RunThroughBehavior(UpdateApiKeyCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    [Theory]
    [InlineData("apikeys.view", "apikeys.view,apikeys.create")]
    [InlineData("apikeys.view", "apikeys.delete")]
    [InlineData("apikeys.view,apikeys.create", " APIKEYS.VIEW, apikeys.delete ")]
    [InlineData("apikeys.view", "apikeys.view, *")]
    [InlineData("apikeys.view", "apikeys.*")]
    [InlineData("", "apikeys.view")]
    [InlineData("*", "apikeys.view")]
    public async Task OrdinaryEditsRejectNewScopesBeforeAnyMutation(string stored, string proposed)
    {
        SetRestrictedFields("integrations");
        _entity.Scopes = stored;
        var command = WithTenant(
            BaseCommand(name: "Renamed", scopes: proposed, ipWhitelist: "198.51.100.5")
        );

        var result = await RunThroughBehavior(command);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _entity.Name.Should().Be(OriginalName);
        _entity.IpWhitelist.Should().Be(OriginalIpWhitelist);
        _entity.Scopes.Should().Be(stored);
        _scopeLogRepo.ReceivedCalls().Should().BeEmpty();
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(",")]
    [InlineData(" , , ")]
    public async Task RepeatedEmptyScopeEditsDoNotCreateHistory(string proposed)
    {
        SetRestrictedFields("integrations");
        _entity.Scopes = string.Empty;

        var result = await RunThroughBehavior(WithTenant(BaseCommand(scopes: proposed)));

        result.IsSuccess.Should().BeTrue();
        _entity.Scopes.Should().BeEmpty();
        _scopeLogRepo.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("APIKEYS.VIEW")]
    [InlineData(" apikeys.create, apikeys.view ")]
    public async Task OrdinaryEditsAllowOnlyExistingScopesOrClearAll(string proposed)
    {
        SetRestrictedFields("integrations");
        _entity.Scopes = " apikeys.view,APIKEYS.CREATE ";

        var result = await RunThroughBehavior(WithTenant(BaseCommand(scopes: proposed)));

        result.IsSuccess.Should().BeTrue();
        _entity.Scopes.Should().Be(proposed);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Name/Description/Scopes/IpWhitelist NOT restricted, real values sent -> succeeds.
    [Fact]
    public async Task Handle_NoFieldsRestricted_RealValuesSent_UpdatesAllFields()
    {
        SetRestrictedFields("integrations"); // nothing restricted
        _entity.Scopes = "apikeys.view,apikeys.create";

        var command = WithTenant(
            BaseCommand(
                name: "New Name",
                description: "New description",
                scopes: "apikeys.view",
                ipWhitelist: "198.51.100.5"
            )
        );

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Name.Should().Be("New Name");
        _entity.Description.Should().Be("New description");
        _entity.Scopes.Should().Be("apikeys.view");
        _entity.IpWhitelist.Should().Be("198.51.100.5");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Name restricted, real value sent -> Forbidden, entity fully unchanged, no SaveChanges.
    [Fact]
    public async Task Handle_NameRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("integrations", "Name");

        var command = WithTenant(BaseCommand(name: "Attacker Name"));

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _entity.Name.Should().Be(OriginalName);
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Scopes.Should().Be(OriginalScopes);
        _entity.IpWhitelist.Should().Be(OriginalIpWhitelist);
        await _scopeLogRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<ApiKeyScopeChangeLog>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) Scopes restricted, real value sent -> Forbidden, no scope-change-log write either.
    [Fact]
    public async Task Handle_ScopesRestricted_RealValueSent_ReturnsForbidden_AndDoesNotLogScopeChange()
    {
        SetRestrictedFields("integrations", "Scopes");

        var command = WithTenant(BaseCommand(scopes: "apikeys.view,apikeys.delete"));

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _entity.Scopes.Should().Be(OriginalScopes);
        await _scopeLogRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<ApiKeyScopeChangeLog>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RestrictedScopesRejectExplicitClearAndAllowedRenameTogether()
    {
        SetRestrictedFields("integrations", "Scopes");
        var command = WithTenant(BaseCommand(name: "New Name", scopes: string.Empty));

        var result = await RunThroughBehavior(command);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _entity.Name.Should().Be(OriginalName);
        _entity.Scopes.Should().Be(OriginalScopes);
        _repository.ReceivedCalls().Should().BeEmpty();
        _scopeLogRepo.ReceivedCalls().Should().BeEmpty();
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
    }

    // (a) IpWhitelist restricted, real value sent -> Forbidden, entity unchanged.
    [Fact]
    public async Task Handle_IpWhitelistRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("integrations", "IpWhitelist");

        var command = WithTenant(BaseCommand(ipWhitelist: "198.51.100.5"));

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        _entity.IpWhitelist.Should().Be(OriginalIpWhitelist);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Name restricted, but the resolver's restriction is keyed on a DIFFERENT resource
    // ("facilities", not this handler's "integrations") -> passes through unaffected.
    [Fact]
    public async Task Handle_NameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("facilities", "Name");
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync("integrations", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var command = WithTenant(BaseCommand(name: "New Name"));

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Name.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Name restricted, request OMITS Name (sends null) -> passthrough, no rejection,
    // entity.Name left unchanged because the handler's own `!= null` guard never assigns it --
    // proves the mechanism does not false-positive on ordinary patch-omission.
    [Fact]
    public async Task Handle_NameRestricted_RequestOmitsName_PassesThrough_AndLeavesNameUnchanged()
    {
        SetRestrictedFields("integrations", "Name");

        var command = WithTenant(BaseCommand(description: "New description")); // Name omitted

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Name.Should().Be(OriginalName);
        _entity.Description.Should().Be("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Description restricted, request omits Description -> passthrough, unchanged.
    [Fact]
    public async Task Handle_DescriptionRestricted_RequestOmitsDescription_PassesThrough_AndLeavesDescriptionUnchanged()
    {
        SetRestrictedFields("integrations", "Description");

        var command = WithTenant(BaseCommand(name: "New Name")); // Description omitted

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Description.Should().Be(OriginalDescription);
        _entity.Name.Should().Be("New Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) Scopes restricted, request omits Scopes -> passthrough, unchanged, no scope-change-log
    // write (the handler only logs when Scopes is non-null AND different from the current value).
    [Fact]
    public async Task Handle_ScopesRestricted_RequestOmitsScopes_PassesThrough_AndLeavesScopesUnchanged()
    {
        SetRestrictedFields("integrations", "Scopes");

        var command = WithTenant(BaseCommand(name: "New Name")); // Scopes omitted

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.Name.Should().Be("New Name");
        _entity.Scopes.Should().Be(OriginalScopes);
        await _scopeLogRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<ApiKeyScopeChangeLog>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (d) IpWhitelist restricted, request omits IpWhitelist -> passthrough, unchanged.
    [Fact]
    public async Task Handle_IpWhitelistRestricted_RequestOmitsIpWhitelist_PassesThrough_AndLeavesIpWhitelistUnchanged()
    {
        SetRestrictedFields("integrations", "IpWhitelist");

        var command = WithTenant(BaseCommand(name: "New Name")); // IpWhitelist omitted

        var result = await RunThroughBehavior(command);

        result.IsSuccess.Should().BeTrue();
        _entity.IpWhitelist.Should().Be(OriginalIpWhitelist);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("apikeys")]
    [InlineData("integrations")]
    public async Task RestrictionOnEitherApiKeysOrIntegrationsBlocksDirectWrite(string resource)
    {
        SetRestrictedFields(resource, "IpWhitelist");
        _localizer["field.restrictedWrite", Arg.Any<object>()]
            .Returns(ci =>
            {
                var args = ci.Arg<object>();
                var named = args?.GetType().GetProperty("resource")?.GetValue(args);
                return $"restricted:{named}";
            });

        var result = await RunThroughBehavior(
            WithTenant(BaseCommand(name: "Renamed", ipWhitelist: "198.51.100.5"))
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.FieldRestricted);
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Message.Should().Be($"restricted:{resource}");
        Assert.DoesNotContain("IpWhitelist", result.Error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("198.51.100.5", result.Error.Message, StringComparison.OrdinalIgnoreCase);
        _entity.Name.Should().Be(OriginalName);
        _entity.IpWhitelist.Should().Be(OriginalIpWhitelist);
        _repository.ReceivedCalls().Should().BeEmpty();
        _scopeLogRepo.ReceivedCalls().Should().BeEmpty();
        _unitOfWork.ReceivedCalls().Should().BeEmpty();
    }
}
