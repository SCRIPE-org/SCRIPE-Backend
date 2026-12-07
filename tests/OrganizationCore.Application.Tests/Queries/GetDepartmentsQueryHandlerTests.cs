using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Queries;

public sealed class GetDepartmentsQueryHandlerTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly GetDepartmentsQueryHandler _handler;

    public GetDepartmentsQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _handler = new GetDepartmentsQueryHandler(
            _repository,
            _ids,
            _idEncryption,
            _l,
            currentUser: _currentUser,
            scopeResolver: _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldForwardBranchIdAndIsActiveFilters_WhenBranchIdIsValid()
    {
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var entities = new List<Department>
        {
            new()
            {
                Id = deptId,
                Name = "Ops",
                BranchId = branchId,
                IsActive = true,
            },
        };

        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _repository
            .GetPagedAsync(2, 10, "ops", branchId, true, Arg.Any<CancellationToken>())
            .Returns((entities, 1));

        var result = await _handler.Handle(
            new GetDepartmentsQuery(2, 10, "ops", "enc-branch", true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle();
        result.Value.Items[0].Id.Should().Be(_ids.Encrypt(deptId));
        result.Value.Items[0].Name.Should().Be("Ops");
        result.Value.TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData("invalid-branch-id")]
    public async Task Handle_ShouldReturnValidationError_AndNotQueryRepository_WhenBranchIdIsMalformed(
        string badBranchId
    )
    {
        _idEncryption.TryDecrypt(badBranchId).Returns((Guid?)null);
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Invalid branch ID");

        var result = await _handler.Handle(
            new GetDepartmentsQuery(1, 20, null, badBranchId, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceiveWithAnyArgs()
            .GetPagedAsync(default, default, default, default, default, default);
    }
}
