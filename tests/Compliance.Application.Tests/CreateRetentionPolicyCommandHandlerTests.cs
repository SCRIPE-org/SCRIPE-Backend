using AwesomeAssertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Retention;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// RetentionPolicy.TenantId is nullable with an explicit "null means global/system-level
/// template" design (see the doc comment on RetentionPolicy.TenantId). The Create handler used
/// to have its no-tenant case coalesced to a fake Guid.Empty "tenant" at the controller boundary,
/// then checked Compliance.Regulations.MaxPerTenant against THAT fake tenant -- so every
/// no-tenant caller platform-wide shared one fake quota bucket of size 1: the first-ever global
/// create succeeded, every subsequent one from any admin failed. Worse, the persisted row got
/// TenantId = Guid.Empty instead of a genuine null, violating the entity's own "global" contract.
/// The quota now only applies when there IS a real tenant (mirrors CreateCustomFieldCommandHandler),
/// and a null TenantId flows all the way through, unmodified, to the persisted entity.
/// </summary>
public sealed class CreateRetentionPolicyCommandHandlerTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IRetentionPolicyRepository _repository =
        Substitute.For<IRetentionPolicyRepository>();
    private readonly IRegulationProfileRepository _regulationRepo =
        Substitute.For<IRegulationProfileRepository>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateRetentionPolicyCommandHandler _handler;

    public CreateRetentionPolicyCommandHandlerTests()
    {
        _handler = new CreateRetentionPolicyCommandHandler(
            _unitOfWork,
            _repository,
            _regulationRepo,
            _featureChecker
        );
        _regulationRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<RegulationProfile>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        Code = "GDPR",
                        Name = "General Data Protection Regulation",
                    },
                }
            );
    }

    private static CreateRetentionPolicyCommand Command(Guid? tenantId) =>
        new(tenantId, "AuditLogs", "Test Policy", null, 90, "Anonymize", true);

    [Fact]
    public async Task Handle_NoTenantContext_SkipsQuotaCheck_AndCreatesGenuineGlobalPolicy()
    {
        RetentionPolicy? saved = null;
        await _repository.AddAsync(
            Arg.Do<RetentionPolicy>(p => saved = p),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(tenantId: null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!
            .TenantId.Should()
            .BeNull(
                "a no-tenant caller mints a genuine global template, not a Guid.Empty-tenant row"
            );

        // The real bug: previously this coalesced to Guid.Empty and DID call GetLimitAsync,
        // sharing one fake platform-wide quota bucket of size 1 across every no-tenant caller.
        await _featureChecker.DidNotReceiveWithAnyArgs().GetLimitAsync(default, default!, default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithTenantContext_StillEnforcesQuota_RejectsAtLimit()
    {
        // Sanity check that the Pattern-B skip only applies to the no-tenant case -- a real
        // tenant is still subject to the quota exactly as before.
        var tenantId = Guid.NewGuid();
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Compliance.Regulations.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var result = await _handler.Handle(Command(tenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _repository
            .DidNotReceive()
            .AddAsync(Arg.Any<RetentionPolicy>(), Arg.Any<CancellationToken>());
    }
}
