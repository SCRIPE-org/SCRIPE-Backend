using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Hrms.Application.Tests.Queries;

/// <summary>
/// Proves FLS-restricted columns cannot be enumerated or sorted via list search/sort parameters.
/// </summary>
public sealed class HrmsFlsSearchAndSortSuppressionTests
{
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids;
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();

    public HrmsFlsSearchAndSortSuppressionTests()
    {
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
    }

    [Fact]
    public async Task GetStaffMembers_WhenEmailRestricted_ExcludesEmailFromSearchAndSuppressesEmailSort()
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        _restrictedFields
            .GetRestrictedFieldsAsync("staff-members", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["Email"], StringComparer.OrdinalIgnoreCase));

        repo.GetScopedPagedFilteredAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<StaffMember>(), 0));

        var handler = new GetStaffMembersQueryHandler(
            repo,
            _idEncryption,
            _ids,
            restrictedFieldsResolver: _restrictedFields,
            currentUser: CreateOverrideUser(),
            scopeResolver: CreateOverrideScopeResolver()
        );

        var result = await handler.Handle(
            new GetStaffMembersQuery(
                Page: 1,
                PageSize: 20,
                Search: "secret@club.eg",
                SortBy: "email",
                SortDirection: "asc"
            ),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        await repo.Received(1)
            .GetScopedPagedFilteredAsync(
                1,
                20,
                "secret@club.eg",
                null,
                null,
                null,
                null,
                null,
                true,
                true,
                true,
                true,
                false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task GetStaffMembers_WhenAllSearchableFieldsRestricted_FailsClosedOnSearch()
    {
        var repo = Substitute.For<IStaffMemberRepository>();
        _restrictedFields
            .GetRestrictedFieldsAsync("staff-members", Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    ["FullName", "FirstName", "LastName", "EmployeeCode", "Email"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        var handler = new GetStaffMembersQueryHandler(
            repo,
            _idEncryption,
            _ids,
            restrictedFieldsResolver: _restrictedFields,
            currentUser: CreateOverrideUser(),
            scopeResolver: CreateOverrideScopeResolver()
        );

        var result = await handler.Handle(
            new GetStaffMembersQuery(Page: 1, PageSize: 20, Search: "Ahmed"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        await repo.DidNotReceiveWithAnyArgs().GetScopedPagedAsync(default, default);
        await repo.DidNotReceiveWithAnyArgs()
            .GetScopedPagedFilteredAsync(
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default,
                default
            );
    }

    [Fact]
    public async Task GetEmploymentRecords_WhenEmploymentTypeRestricted_FailsClosedOnSearch()
    {
        var repo = Substitute.For<IEmploymentRecordRepository>();
        _restrictedFields
            .GetRestrictedFieldsAsync("employment-records", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["EmploymentType"], StringComparer.OrdinalIgnoreCase));

        var handler = new GetEmploymentRecordsQueryHandler(
            repo,
            _ids,
            restrictedFieldsResolver: _restrictedFields
        );
        // Note: CreateOverrideUser helper for staff scope tests

        var result = await handler.Handle(
            new GetEmploymentRecordsQuery(1, 20, "FullTime"),
            CancellationToken.None
        );

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        await repo.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default);
    }

    private static ICurrentUser CreateOverrideUser()
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(Guid.NewGuid());
        user.HasPermission("branches.scope-override").Returns(true);
        return user;
    }

    private static IOperationalScopeAccessResolver CreateOverrideScopeResolver()
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return resolver;
    }
}
