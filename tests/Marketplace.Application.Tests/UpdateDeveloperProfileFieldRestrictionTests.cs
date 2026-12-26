using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Marketplace.Application.Tests;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateDeveloperProfileCommand"/> ("developerprofile" resource, restriction
/// candidates: <c>DeveloperName</c>, <c>SupportEmail</c>, <c>Bio</c> -- <c>Website</c> is a
/// public URL and not a candidate), per
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 4.
///
/// Every test wires the real <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// in front of the real <see cref="UpdateDeveloperProfileCommandHandler.Handle"/> as the
/// pipeline's <c>next</c> delegate -- only <see cref="IRestrictedFieldsResolver"/> and the
/// handler's own repository/unit-of-work dependencies are mocked, so a rejection here means the
/// handler genuinely never ran and the profile genuinely never changed.
///
/// All three candidates are mandatory (non-nullable) positional fields with no
/// <c>!= null</c> guard in the handler -- there is no patch-safe "omit this field" shape to test
/// here, unlike <c>UpdateAdminCommand.Email</c> or <c>UpdatePartyOrganizationCommand.TaxId</c>
/// elsewhere in this rollout.
/// </summary>
public sealed class UpdateDeveloperProfileFieldRestrictionTests
{
    private readonly IDeveloperProfileRepository _repository =
        Substitute.For<IDeveloperProfileRepository>();
    private readonly IMarketplaceUnitOfWork _unitOfWork = Substitute.For<IMarketplaceUnitOfWork>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateDeveloperProfileCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateDeveloperProfileCommand,
        Result<bool>
    > _behavior;
    private readonly DeveloperProfile _profile;

    private readonly Guid _profileId = Guid.NewGuid();
    private const string OriginalDeveloperName = "Original Developer";
    private const string OriginalWebsite = "https://original.example.test";
    private const string OriginalSupportEmail = "support@original.example.test";
    private const string OriginalBio = "Original bio text.";

    public UpdateDeveloperProfileFieldRestrictionTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _localizer[Arg.Any<string>(), Arg.Any<object>()]
            .Returns("Field is restricted for this resource");

        _profile = new DeveloperProfile
        {
            Id = _profileId,
            TenantId = Guid.NewGuid(),
            DeveloperName = OriginalDeveloperName,
            Website = OriginalWebsite,
            SupportEmail = OriginalSupportEmail,
            Bio = OriginalBio,
        };
        _repository.GetByIdAsync(_profileId, Arg.Any<CancellationToken>()).Returns(_profile);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(_profile.TenantId);
        _handler = new UpdateDeveloperProfileCommandHandler(_repository, currentUser, _unitOfWork);

        _behavior = new FieldRestrictionEnforcementBehavior<
            UpdateDeveloperProfileCommand,
            Result<bool>
        >(_restrictedFieldsResolver, _localizer);
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result<bool>> RunThroughBehavior(UpdateDeveloperProfileCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateDeveloperProfileCommand BuildCommand(
        Guid id,
        string developerName = OriginalDeveloperName,
        string website = OriginalWebsite,
        string supportEmail = OriginalSupportEmail,
        string bio = OriginalBio
    ) => new(id, developerName, website, supportEmail, bio);

    // (b) nothing restricted -> unchanged behavior, all three candidates update.
    [Fact]
    public async Task Handle_NothingRestricted_UpdatesAllCandidateFields()
    {
        SetRestrictedFields("developerprofile"); // nothing restricted

        var command = BuildCommand(
            _profileId,
            developerName: "New Developer",
            supportEmail: "new@example.test",
            bio: "New bio text."
        );

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _profile.DeveloperName.Should().Be("New Developer");
        _profile.SupportEmail.Should().Be("new@example.test");
        _profile.Bio.Should().Be("New bio text.");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (a) DeveloperName restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_DeveloperNameRestricted_RealValueSent_ReturnsForbidden_AndLeavesProfileUnchanged()
    {
        SetRestrictedFields("developerprofile", "DeveloperName");

        var command = BuildCommand(_profileId, developerName: "Attacker Developer");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Developer");
        error.Message.Should().NotContain("DeveloperName");
        _profile.DeveloperName.Should().Be(OriginalDeveloperName);
        _profile.SupportEmail.Should().Be(OriginalSupportEmail);
        _profile.Bio.Should().Be(OriginalBio);
        _repository.DidNotReceive().Update(Arg.Any<DeveloperProfile>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // SupportEmail restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_SupportEmailRestricted_RealValueSent_ReturnsForbidden_AndLeavesProfileUnchanged()
    {
        SetRestrictedFields("developerprofile", "SupportEmail");

        var command = BuildCommand(_profileId, supportEmail: "attacker@example.test");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _profile.SupportEmail.Should().Be(OriginalSupportEmail);
        _repository.DidNotReceive().Update(Arg.Any<DeveloperProfile>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Bio restricted, real value sent -> Forbidden, entity left unchanged.
    [Fact]
    public async Task Handle_BioRestricted_RealValueSent_ReturnsForbidden_AndLeavesProfileUnchanged()
    {
        SetRestrictedFields("developerprofile", "Bio");

        var command = BuildCommand(_profileId, bio: "Attacker bio text.");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        _profile.Bio.Should().Be(OriginalBio);
        _repository.DidNotReceive().Update(Arg.Any<DeveloperProfile>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) DeveloperName restricted, but the resolver's restriction is keyed on a DIFFERENT
    // resource ("admins", not this handler's "developerprofile") -> passes through unaffected,
    // proving the resource-key scoping actually matters.
    [Fact]
    public async Task Handle_DeveloperNameRestrictedForDifferentResource_PassesThrough()
    {
        SetRestrictedFields("users", "DeveloperName");
        SetRestrictedFields("developerprofile"); // nothing restricted for this resource

        var command = BuildCommand(_profileId, developerName: "New Developer");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _profile.DeveloperName.Should().Be("New Developer");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
