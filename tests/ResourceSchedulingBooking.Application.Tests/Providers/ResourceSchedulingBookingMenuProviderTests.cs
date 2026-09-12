using FluentAssertions;
using ResourceSchedulingBooking.Infrastructure.Providers;

namespace ResourceSchedulingBooking.Application.Tests.Providers;

public sealed class ResourceSchedulingBookingMenuProviderTests
{
    [Fact]
    public void BookingWorkspace_IsRegisteredInsideTheFeatureGatedVenueWorkspace()
    {
        var provider = new ResourceSchedulingBookingMenuProvider();

        provider.Workspace.Key.Should().Be("venue");
        provider.Workspace.FeatureFlag.Should().Be("Venue.Enabled");
        provider.GetMenuItems().Should().ContainSingle(item =>
            item.Route == "/venue/bookings/new" &&
            item.Resource == "reservations" &&
            item.NameEn == "New Booking" &&
            item.NameAr == "حجز جديد");
    }

    [Fact]
    public void BookingWorkspace_FollowsAvailabilityWithoutReplacingExistingVenueItems()
    {
        var items = new ResourceSchedulingBookingMenuProvider().GetMenuItems();

        items.Should().Contain(item => item.Route == "/venue/resource-builder");
        items.Should().Contain(item => item.Route == "/venue/availability");
        items.Single(item => item.Route == "/venue/bookings/new").SortOrder.Should().Be(6);
    }

    [Fact]
    public void OperationsCalendar_IsRegisteredAsAReservationsReadInsideVenue()
    {
        var provider = new ResourceSchedulingBookingMenuProvider();
        var item = provider.GetMenuItems().Single(item => item.Route == "/venue/calendar");

        provider.Workspace.FeatureFlag.Should().Be("Venue.Enabled");
        item.Resource.Should().Be("reservations");
        item.NameEn.Should().Be("Operations Calendar");
        item.NameAr.Should().Be("تقويم العمليات");
        item.SortOrder.Should().Be(7);
    }
}
