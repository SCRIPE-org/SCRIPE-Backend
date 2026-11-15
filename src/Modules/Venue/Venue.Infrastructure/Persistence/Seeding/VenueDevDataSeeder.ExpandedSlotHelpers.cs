using Core.Infrastructure.Architecture;
using Core.Domain.Primitives;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static (
        DateTime StartUtc,
        DateTime EndUtc,
        ReservationStatus Status,
        Guid CustomerId,
        Guid BookerId,
        Guid PayerId
    ) ResolveExpandedSlotSpec(
        int resourceIndex,
        int slot,
        bool isLiveInUse,
        Guid tenantId,
        DateTime now,
        DateTime today
    )
    {
                DateTime startUtc;
                DateTime endUtc;
                ReservationStatus status;

                if (slot < 25)
                {
                    int dayOffset = -58 + (slot * 2);
                    int startHour = 8 + ((slot * 3) % 12);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Completed;
                }
                else if (slot >= 25 && slot <= 28)
                {
                    int dayOffset = -20 + ((slot - 25) * 4);
                    int startHour = 10 + (slot % 6);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(1.5);
                    status = ReservationStatus.Cancelled;
                }
                else if (slot == 29 || slot == 30)
                {
                    startUtc = today.AddDays(-4 + (slot - 29)).AddHours(14);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Rejected;
                }
                else if (slot == 31)
                {
                    if (isLiveInUse)
                    {
                        startUtc = now.AddMinutes(-35);
                        endUtc = now.AddMinutes(55);
                        status = ReservationStatus.CheckedIn;
                    }
                    else
                    {
                        startUtc = now.AddMinutes(10);
                        endUtc = now.AddMinutes(100);
                        status = ReservationStatus.Held;
                    }
                }
                else if (slot == 32)
                {
                    startUtc = now.AddMinutes(60);
                    endUtc = now.AddMinutes(150);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 33)
                {
                    startUtc = now.AddMinutes(155);
                    endUtc = now.AddMinutes(245);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 34)
                {
                    startUtc = now.AddMinutes(250);
                    endUtc = now.AddMinutes(340);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot == 35)
                {
                    startUtc = now.AddMinutes(-180);
                    endUtc = now.AddMinutes(-90);
                    status = ReservationStatus.Completed;
                }
                else if (slot == 36)
                {
                    startUtc = now.AddMinutes(-300);
                    endUtc = now.AddMinutes(-200);
                    status = ReservationStatus.Completed;
                }
                else if (slot == 37)
                {
                    startUtc = now.AddMinutes(345);
                    endUtc = now.AddMinutes(435);
                    status = ReservationStatus.Held;
                }
                else if (slot == 38)
                {
                    startUtc = now.AddMinutes(440);
                    endUtc = now.AddMinutes(530);
                    status = ReservationStatus.Confirmed;
                }
                else if (slot >= 39 && slot <= 45)
                {
                    int dayOffset = (slot - 38);
                    int startHour = 9 + ((slot * 2) % 11);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(2);
                    status = ReservationStatus.Confirmed;
                }
                else
                {
                    int dayOffset = (slot - 45 + 7);
                    int startHour = 16 + (slot % 4);
                    startUtc = today.AddDays(dayOffset).AddHours(startHour);
                    endUtc = startUtc.AddHours(1.5);
                    status = ReservationStatus.Requested;
                }

                // Deterministic party contacts
                Guid custId;
                Guid bookerId;
                Guid payerId;

                int partyPattern = (resourceIndex * 7 + slot) % 4;
                if (partyPattern == 0)
                {
                    // Youth Athlete booking (Cust = minor 1..80, Booker/Payer = parent 81..160)
                    int minorIdx = ((resourceIndex + slot) % 80) + 1;
                    int parentIdx = minorIdx + 80;
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", minorIdx);
                    bookerId = DevSeedConstants.CreateDeterministicGuid(
                        tenantId,
                        "person",
                        parentIdx
                    );
                    payerId = bookerId;
                }
                else if (partyPattern == 1)
                {
                    // Adult competitive member (Cust/Booker/Payer = adult 161..240)
                    int adultIdx = 161 + ((resourceIndex + slot) % 80);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", adultIdx);
                    bookerId = custId;
                    payerId = custId;
                }
                else if (partyPattern == 2)
                {
                    // Senior VIP / Corporate (Cust/Booker/Payer = VIP 241..280)
                    int vipIdx = 241 + ((resourceIndex + slot) % 40);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "person", vipIdx);
                    bookerId = custId;
                    payerId = custId;
                }
                else
                {
                    // Corporate / Academy Org (Cust/Booker/Payer = org 1..50)
                    int orgIdx = 1 + ((resourceIndex + slot) % 50);
                    custId = DevSeedConstants.CreateDeterministicGuid(tenantId, "org", orgIdx);
                    bookerId = custId;
                    payerId = custId;
                }

        return (startUtc, endUtc, status, custId, bookerId, payerId);
    }

    private static void ApplyTargetReservationStatus(
        Reservation res,
        ReservationStatus status
    )
    {
                switch (status)
                {
                    case ReservationStatus.Draft:
                        break;
                    case ReservationStatus.Requested:
                        res.TransitionTo(ReservationStatus.Requested);
                        break;
                    case ReservationStatus.Held:
                        res.TransitionTo(ReservationStatus.Held);
                        break;
                    case ReservationStatus.Confirmed:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        break;
                    case ReservationStatus.CheckedIn:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        res.TransitionTo(ReservationStatus.CheckedIn);
                        break;
                    case ReservationStatus.Completed:
                        res.TransitionTo(ReservationStatus.Held);
                        res.TransitionTo(ReservationStatus.Confirmed);
                        res.TransitionTo(ReservationStatus.CheckedIn);
                        res.TransitionTo(ReservationStatus.Completed);
                        break;
                    case ReservationStatus.Cancelled:
                        res.TransitionTo(ReservationStatus.Cancelled);
                        break;
                    case ReservationStatus.Rejected:
                        res.TransitionTo(ReservationStatus.Requested);
                        res.TransitionTo(ReservationStatus.Rejected);
                        break;
                }
    }
}
