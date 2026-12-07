using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Security;

/// <summary>
/// Verifies fail-closed branch operational scope enforcement on department queries
/// and confirms SuperAdmin does not bypass <see cref="IOperationalScopeAccessResolver"/>.
/// </summary>
public sealed class DepartmentBranchScopeFailClosedTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedBranchId = Guid.NewGuid();
    private readonly Guid _forbiddenBranchId = Guid.NewGuid();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public DepartmentBranchScopeFailClosedTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                return
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var g)
                    ? g
                    : null;
            });

        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _allowedBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                _tenantId,
                _forbiddenBranchId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
    }

    private ICurrentUser CreateUser(bool isSuperAdmin = false, bool isSystemProtectedAdmin = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSuperAdmin.Returns(isSuperAdmin);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        return user;
    }

    [Fact]
    public async Task GetDepartmentsQueryHandler_WhenScopeResolverIsNull_FailsClosed()
    {
        var repo = Substitute.For<IDepartmentRepository>();
        var superAdmin = CreateUser(isSuperAdmin: true);

        var handler = new GetDepartmentsQueryHandler(
            repo,
            _ids,
            _idEncryption,
            _localizer,
            currentUser: superAdmin,
            scopeResolver: null
        );

        var explicitBranchResult = await handler.Handle(
            new GetDepartmentsQuery(BranchId: $"enc-{_allowedBranchId}"),
            CancellationToken.None
        );
        Assert.False(explicitBranchResult.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, explicitBranchResult.Error.Type);

        var listResult = await handler.Handle(new GetDepartmentsQuery(), CancellationToken.None);
        Assert.True(listResult.IsSuccess);
        Assert.Empty(listResult.Value.Items);
        Assert.Equal(0, listResult.Value.TotalCount);
    }

    [Fact]
    public async Task GetDepartmentsQueryHandler_SuperAdminWithoutOverride_CannotBypassForbiddenBranch()
    {
        var repo = Substitute.For<IDepartmentRepository>();
        var superAdmin = CreateUser(isSuperAdmin: true, isSystemProtectedAdmin: false);

        var handler = new GetDepartmentsQueryHandler(
            repo,
            _ids,
            _idEncryption,
            _localizer,
            currentUser: superAdmin,
            scopeResolver: _scopeResolver
        );

        var result = await handler.Handle(
            new GetDepartmentsQuery(BranchId: $"enc-{_forbiddenBranchId}"),
            CancellationToken.None
        );
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task GetDepartmentByIdQueryHandler_WhenScopeResolverIsNull_FailsClosed()
    {
        var repo = Substitute.For<IDepartmentRepository>();
        var deptId = Guid.NewGuid();
        repo.GetDetailedByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = _tenantId,
                    BranchId = _allowedBranchId,
                    Name = "Engineering",
                }
            );

        var superAdmin = CreateUser(isSuperAdmin: true);
        var handler = new GetDepartmentByIdQueryHandler(
            repo,
            _idEncryption,
            _ids,
            _localizer,
            superAdmin,
            scopeResolver: null
        );

        var result = await handler.Handle(
            new GetDepartmentByIdQuery($"enc-{deptId}"),
            CancellationToken.None
        );
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task GetDepartmentByIdQueryHandler_SuperAdminWithoutOverride_CannotBypassForbiddenBranch()
    {
        var repo = Substitute.For<IDepartmentRepository>();
        var deptId = Guid.NewGuid();
        repo.GetDetailedByIdAsync(deptId, Arg.Any<CancellationToken>())
            .Returns(
                new Department
                {
                    Id = deptId,
                    TenantId = _tenantId,
                    BranchId = _forbiddenBranchId,
                    Name = "Restricted Branch Dept",
                }
            );

        var superAdmin = CreateUser(isSuperAdmin: true, isSystemProtectedAdmin: false);
        var handler = new GetDepartmentByIdQueryHandler(
            repo,
            _idEncryption,
            _ids,
            _localizer,
            superAdmin,
            scopeResolver: _scopeResolver
        );

        var result = await handler.Handle(
            new GetDepartmentByIdQuery($"enc-{deptId}"),
            CancellationToken.None
        );
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }
}
