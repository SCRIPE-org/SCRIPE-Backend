using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.Certification;

/// <summary>
/// Proves <see cref="FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/> correctly guards
/// <see cref="UpdateCertificationCommand"/> for the "certifications" FLS resource key, per
/// Wave 1 of <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>.
///
/// Every test wires the real behavior in front of the real
/// <see cref="UpdateCertificationCommandHandler.Handle"/> as the pipeline's <c>next</c>
/// delegate. Only <see cref="IRestrictedFieldsResolver"/> and the handler's own infra
/// dependencies are mocked -- so a rejection here means the handler genuinely never ran and
/// the certification's fields genuinely never changed, not merely that some layer returned
/// an error.
/// </summary>
public sealed class UpdateCertificationFieldRestrictionTests
{
    private readonly ICertificationRepository _repository =
        Substitute.For<ICertificationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();

    private readonly UpdateCertificationCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateCertificationCommand,
        Result
    > _behavior;
    private readonly Entity _certification;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffMemberId = Guid.NewGuid();
    private readonly Guid _certificationId = Guid.NewGuid();
    private const string EncryptedId = "enc-id";
    private const string OriginalIssuer = "UEFA";

    public UpdateCertificationFieldRestrictionTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _idEncryption.TryDecrypt(EncryptedId).Returns(_certificationId);
        _idEncryption.TryDecrypt("stf_1").Returns(_staffMemberId);
        _staffRepository
            .GetByIdAsync(_staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffMemberId, TenantId = _tenantId });
        _staffReader
            .GetByIdAsync(_tenantId, _staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(_staffMemberId, _tenantId, "Test Staff", "test@example.com", true)
            );
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _certification = new Entity
        {
            Id = _certificationId,
            TenantId = _tenantId,
            StaffMemberId = "stf_1",
            Name = "UEFA B License",
            Issuer = OriginalIssuer,
            IssuedOn = new DateTime(2022, 9, 10),
            ExpiresOn = new DateTime(2027, 9, 10),
        };
        _repository
            .GetByIdAsync(_certificationId, Arg.Any<CancellationToken>())
            .Returns(_certification);

        _handler = new UpdateCertificationCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateCertificationCommand, Result>(
            _restrictedFieldsResolver,
            _l
        );
    }

    private void SetRestrictedFields(string resource, params string[] fields)
    {
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(resource, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(set));
    }

    private Task<Result> RunThroughBehavior(UpdateCertificationCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateCertificationCommand MakeCommand(string issuer) =>
        new(
            EncryptedId,
            "stf_1",
            "UEFA A License",
            issuer,
            new DateTime(2023, 3, 15),
            new DateTime(2028, 3, 15)
        );

    // (a) Issuer restricted for "certifications", real non-default value sent -> Forbidden,
    // certification left unchanged, nothing saved.
    [Fact]
    public async Task Handle_IssuerRestricted_RealValueSent_ReturnsForbidden_AndLeavesEntityUnchanged()
    {
        SetRestrictedFields("certifications", "Issuer");

        var command = MakeCommand("Attacker Federation");

        var result = await RunThroughBehavior(command);

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("Attacker Federation");
        error.Message.Should().NotContain("Issuer");
        _certification.Issuer.Should().Be(OriginalIssuer);
        _certification.Name.Should().Be("UEFA B License");
        _repository.DidNotReceive().Update(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Issuer NOT restricted, same value sent -> update succeeds normally.
    [Fact]
    public async Task Handle_IssuerNotRestricted_RealValueSent_UpdatesIssuer()
    {
        SetRestrictedFields("certifications"); // nothing restricted for "certifications"

        var command = MakeCommand("New Federation");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _certification.Issuer.Should().Be("New Federation");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Issuer restricted, but only under a DIFFERENT resource key ("qualifications", not
    // "certifications") -> passes through unaffected. Proves the resource-key scoping
    // actually matters, not just "any restriction blocks everything".
    [Fact]
    public async Task Handle_IssuerRestrictedUnderDifferentResource_PassesThrough_AndUpdatesIssuer()
    {
        SetRestrictedFields("certifications"); // nothing restricted for the real resource
        SetRestrictedFields("qualifications", "Issuer"); // restricted only under a different key

        var command = MakeCommand("New Federation");

        var result = await RunThroughBehavior(command);

        result.ShouldBeSuccess();
        _certification.Issuer.Should().Be("New Federation");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
