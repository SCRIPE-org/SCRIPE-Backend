using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Infrastructure.Reporting;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Venue.Application.Tests.Reporting;

public sealed class VenueUtilizationReportDatasetProviderTests
{
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    public VenueUtilizationReportDatasetProviderTests()
    {
        _currentUser.Username.Returns("venue.ops@scripe.test");
        _currentUser.IsSystemProtectedUser.Returns(false);
    }

    [Fact]
    public void Descriptor_ExposesCanonicalVenueUtilizationMetadata()
    {
        var sut = new VenueUtilizationReportDatasetProvider(_sender, _currentUser);

        sut.Descriptor.ReportKey.Should().Be("venue.utilization");
        sut.Descriptor.OwningModule.Should().Be("Venue");
        sut.Descriptor.RequiredFeature.Should().Be("Venue.Enabled");
        sut.Descriptor.RequiredPermission.Should().Be("venue-dashboard.view");
        sut.Descriptor.SupportedFormats.Should()
            .BeEquivalentTo([
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            ]);
    }

    [Theory]
    [InlineData("en", CoreDocumentFormat.Pdf, 4)]
    [InlineData("ar-EG", CoreDocumentFormat.Xlsx, 4)]
    [InlineData("en", CoreDocumentFormat.Csv, 1)]
    public async Task BuildDatasetAsync_MapsOverviewKpisChartsAndSections(
        string locale,
        CoreDocumentFormat format,
        int expectedSections
    )
    {
        var overview = CreateSampleOverview();
        GetVenueOverviewQuery? captured = null;
        _sender
            .Send(Arg.Any<GetVenueOverviewQuery>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                captured = ci.Arg<GetVenueOverviewQuery>();
                return Result.Success(overview);
            });

        var sut = new VenueUtilizationReportDatasetProvider(_sender, _currentUser);
        var ctx = new ReportExecutionContext(
            TenantId: Guid.NewGuid(),
            ActorUserId: Guid.NewGuid(),
            Locale: locale,
            Filters: new Dictionary<string, string>
            {
                ["facilityId"] = "fac-enc-1",
                ["date"] = "2026-12-11",
            },
            RequestedFormat: format
        );

        var result = await sut.BuildDatasetAsync(ctx, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.FacilityId.Should().Be("fac-enc-1");
        captured.Date.Should().Be("2026-12-11");

        var model = result.Value;
        model.ReportKey.Should().Be("venue.utilization");
        model.KpiCards.Should().HaveCount(4);
        model.Charts.Should().HaveCount(2);
        model.Sections.Should().HaveCount(expectedSections);
        model.TimeZoneId.Should().Be("Africa/Cairo");
    }

    [Fact]
    public async Task BuildDatasetAsync_WhenOverviewQueryFails_PropagatesError()
    {
        _sender
            .Send(Arg.Any<GetVenueOverviewQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<VenueOverviewDto>(Error.Forbidden("Venue.Forbidden", "Denied"))
            );

        var sut = new VenueUtilizationReportDatasetProvider(_sender, _currentUser);
        var ctx = new ReportExecutionContext(Guid.NewGuid(), Guid.NewGuid());

        var result = await sut.BuildDatasetAsync(ctx, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Venue.Forbidden");
    }

    private static VenueOverviewDto CreateSampleOverview()
    {
        var now = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);
        return new VenueOverviewDto(
            Stage: "ready",
            FacilityId: "fac-enc-1",
            FacilityName: "Al-Ahly Sports Complex",
            TimeZoneId: "Africa/Cairo",
            AsOfUtc: now,
            LocalDate: "2026-12-11",
            Kpis: new VenueOverviewKpiDto(
                TodayReservationsCount: 14,
                TodayReservationsConfirmedCount: 8,
                TodayReservationsCheckedInCount: 4,
                ActiveHoldsCount: 2,
                NearestHoldExpiryUtc: now.AddMinutes(15),
                CheckedInNowCount: 3,
                ActiveResourcesCount: 6
            ),
            HourlyLoad:
            [
                new VenueOverviewHourlyLoadBucketDto(9, "09:00", 1, 3, 2, 1, 0, 7),
                new VenueOverviewHourlyLoadBucketDto(10, "10:00", 1, 5, 2, 0, 0, 8),
            ],
            AtAGlance:
            [
                new VenueOverviewAtAGlanceItemDto("Confirmed", 8),
                new VenueOverviewAtAGlanceItemDto("CheckedIn", 4),
                new VenueOverviewAtAGlanceItemDto("Held", 2),
            ],
            UpNext:
            [
                new VenueOverviewUpNextItemDto(
                    "res-1",
                    "RES-1001",
                    "pitch-1",
                    "Main Pitch A",
                    "contact-1",
                    "Karim Hassan",
                    "Confirmed",
                    now.AddHours(1),
                    now.AddHours(2),
                    "13:00",
                    "14:00"
                ),
            ],
            ResourceActivity:
            [
                new VenueOverviewResourceActivityItemDto(
                    "pitch-1",
                    "Main Pitch A",
                    "fac-enc-1",
                    "Occupied",
                    now.AddMinutes(45),
                    now.AddMinutes(-15),
                    "res-0",
                    "RES-1000",
                    "Omar Ali"
                ),
            ],
            RecentActivityDeferred: false,
            Error: false
        );
    }
}
