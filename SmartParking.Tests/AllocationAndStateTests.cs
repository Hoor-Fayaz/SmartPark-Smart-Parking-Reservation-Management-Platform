using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Tests;

public class AllocationAndStateTests
{
    [Fact]
    public void AutomaticAllocation_SelectsFirstOrderedSpace()
    {
        var spaces = new List<ParkingSpace>
        {
            new() { SpaceId = 3, ZoneId = 2, SpaceCode = "B-201" },
            new() { SpaceId = 1, ZoneId = 1, SpaceCode = "A-102" },
            new() { SpaceId = 2, ZoneId = 1, SpaceCode = "A-101" }
        };

        var strategy = new AutomaticAllocationStrategy();
        var allocated = strategy.AllocateSpace(spaces);

        Assert.Equal("A-101", allocated.SpaceCode);
    }

    [Fact]
    public void ManualAllocation_SelectsPreferredSpace_OrThrowsIfUnavailable()
    {
        var spaces = new List<ParkingSpace>
        {
            new() { SpaceId = 10, ZoneId = 1, SpaceCode = "A-101" },
            new() { SpaceId = 11, ZoneId = 1, SpaceCode = "A-102" }
        };

        var strategy = new ManualAllocationStrategy();

        var chosen = strategy.AllocateSpace(spaces, preferredSpaceId: 11);
        Assert.Equal(11, chosen.SpaceId);

        Assert.Throws<SpaceUnavailableException>(() => strategy.AllocateSpace(spaces, preferredSpaceId: 99));
    }

    [Fact]
    public void ReservationStateMachine_EnforcesValidTransitions()
    {
        var reservation = new Reservation();
        Assert.Equal(ReservationStatus.Pending, reservation.Status);

        reservation.TransitionTo(ReservationStatus.Confirmed, "Customer");
        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);

        reservation.TransitionTo(ReservationStatus.CheckedIn, "Operator");
        Assert.Equal(ReservationStatus.CheckedIn, reservation.Status);

        reservation.TransitionTo(ReservationStatus.Completed, "Operator");
        Assert.Equal(ReservationStatus.Completed, reservation.Status);

        // Completed reservation cannot be cancelled
        Assert.Throws<InvalidOperationException>(() =>
            reservation.TransitionTo(ReservationStatus.Cancelled, "Customer"));

        Assert.Equal(3, reservation.StatusHistory.Count);
    }
}
