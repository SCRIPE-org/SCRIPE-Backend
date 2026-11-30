using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;

namespace Academy.Application.Tests.Locations;

public class LocationTests
{
    private readonly IAcademyRepository<ExternalLocation> _locationRepository = Substitute.For<
        IAcademyRepository<ExternalLocation>
    >();
    private readonly IAcademyUnitOfWork _unitOfWork = Substitute.For<IAcademyUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    private readonly CreateExternalLocationCommandHandler _createHandler;

    public LocationTests()
    {
        _createHandler = new CreateExternalLocationCommandHandler(
            _locationRepository,
            _unitOfWork,
            _currentUser,
            _localizer,
            AcademyTestDoubles.AllowAllBranches()
        );
    }

    [Fact]
    public async Task CreateLocation_ValidData_PersistsTruthfulDisclaimer()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.HasPermission("branches.scope-override").Returns(true);

        var command = new CreateExternalLocationCommand(
            BranchId: null,
            NameEn: "Community Sports Dome",
            NameAr: "قبة الرياضة المجتمعية",
            Address: "123 Stadium Way",
            ContactName: "Coach Tariq",
            ContactPhone: "+966500000000",
            Notes: "Independent rental pitch"
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result
            .Value.AvailabilityDisclaimer.Should()
            .Be(
                "Externally managed - availability unverified",
                "External locations must always truthfully disclose unverified availability"
            );
        result.Value.NameEn.Should().Be("Community Sports Dome");

        await _locationRepository
            .Received(1)
            .AddAsync(Arg.Any<ExternalLocation>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLocation_EmptyName_FailsValidation()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.HasPermission("branches.scope-override").Returns(true);

        var command = new CreateExternalLocationCommand(
            BranchId: null,
            NameEn: "",
            NameAr: "اسم تجريبي",
            Address: null,
            ContactName: null,
            ContactPhone: null,
            Notes: null
        );

        // Act
        var result = await _createHandler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }
}
