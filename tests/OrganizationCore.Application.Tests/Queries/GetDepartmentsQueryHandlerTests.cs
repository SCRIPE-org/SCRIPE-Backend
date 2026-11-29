using AstraFlow.Mapper;
using AwesomeAssertions;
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
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetDepartmentsQueryHandler _handler;

    public GetDepartmentsQueryHandlerTests()
    {
        _handler = new GetDepartmentsQueryHandler(_repository, _mapper, _idEncryption, _l);
    }

    [Fact]
    public async Task Handle_ShouldForwardBranchIdAndIsActiveFilters_WhenBranchIdIsValid()
    {
        var branchId = Guid.NewGuid();
        var entities = new List<Department> { new() { Id = Guid.NewGuid(), Name = "Ops", BranchId = branchId, IsActive = true } };
        var mapped = new List<DepartmentListResponse> { new("enc-1", "Ops") };

        _idEncryption.TryDecrypt("enc-branch").Returns(branchId);
        _repository.GetPagedAsync(2, 10, "ops", branchId, true, Arg.Any<CancellationToken>())
            .Returns((entities, 1));
        _mapper.Map<List<DepartmentListResponse>>(entities).Returns(mapped);

        var result = await _handler.Handle(new GetDepartmentsQuery(2, 10, "ops", "enc-branch", true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEquivalentTo(mapped);
        result.Value.TotalCount.Should().Be(1);
    }

    [Theory]
    [InlineData("invalid-branch-id")]
    public async Task Handle_ShouldReturnValidationError_AndNotQueryRepository_WhenBranchIdIsMalformed(string badBranchId)
    {
        _idEncryption.TryDecrypt(badBranchId).Returns((Guid?)null);
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Invalid branch ID");

        var result = await _handler.Handle(new GetDepartmentsQuery(1, 20, null, badBranchId, null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceiveWithAnyArgs().GetPagedAsync(default, default, default, default, default, default);
    }
}
