using System.Linq.Expressions;
using AstraFlow.Assertions;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using NSubstitute;

namespace Compliance.Application.Tests;

/// <summary>
/// DsrListResponse previously had no field distinguishing which tenant (or "platform-level, no
/// tenant") a row belonged to, even though GetDsrListQueryHandler already supports a genuinely
/// cross-tenant view (null TenantId filter -- Super Admin sees every tenant's rows, see
/// ComplianceDsrController.GetDsrList). Without attribution a cross-tenant list was unusable.
/// TenantName (resolved via ITenantInfoResolver, same pattern as
/// Entitlements.GetInvoicesQueryHandler) closes that gap.
/// </summary>
public sealed class GetDsrListQueryHandlerTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ITenantInfoResolver _tenantInfoResolver =
        Substitute.For<ITenantInfoResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetDsrListQueryHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid TenantScopedDsrId = Guid.NewGuid();
    private static readonly Guid GlobalDsrId = Guid.NewGuid();

    public GetDsrListQueryHandlerTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _handler = new GetDsrListQueryHandler(_dsrRepo, _enc, _tenantInfoResolver, _currentUser);
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc-" + ci.Arg<Guid>());
    }

    [Fact]
    public async Task Handle_ResolvesTenantName_ForTenantScopedRow_AndNull_ForGlobalRow()
    {
        var tenantScoped = new DataSubjectRequest
        {
            Id = TenantScopedDsrId,
            TenantId = TenantId,
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "tenant-subject@example.test",
            RequestType = DsrRequestType.Export,
            Status = DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(20),
            CreatedAt = DateTime.UtcNow.AddDays(-10),
        };
        var global = new DataSubjectRequest
        {
            Id = GlobalDsrId,
            TenantId = null,
            SubjectType = SubjectType.CustomerAccount,
            SubjectEmail = "global-subject@example.test",
            RequestType = DsrRequestType.Erasure,
            Status = DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(20),
            CreatedAt = DateTime.UtcNow.AddDays(-10),
        };

        _dsrRepo
            .FindAsync(
                Arg.Any<Expression<Func<DataSubjectRequest, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<DataSubjectRequest> { tenantScoped, global });

        _tenantInfoResolver
            .GetByIdsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Single() == TenantId),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [TenantId] = new TenantBasicInfo(TenantId, "Acme Corp", "ACME"),
                }
            );

        // Cross-tenant list: no TenantId filter (Super Admin, per ComplianceDsrController.GetDsrList).
        var result = await _handler.Handle(
            new GetDsrListQuery(null, null, null, 1, 20, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var items = result.Value!.Items;
        items.Should().HaveCount(2);

        var tenantScopedResponse = items.Single(i =>
            i.SubjectEmail == "tenant-subject@example.test"
        );
        tenantScopedResponse
            .TenantName.Should()
            .Be("Acme Corp", "the row has a concrete TenantId that resolves to a real tenant");

        var globalResponse = items.Single(i => i.SubjectEmail == "global-subject@example.test");
        globalResponse.TenantName.Should().BeNull();
    }
}
