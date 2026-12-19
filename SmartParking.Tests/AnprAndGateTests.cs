using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Implementations;

namespace SmartParking.Tests;

public class AnprAndGateTests
{
    private static ApplicationDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(opts);
    }

    private static async Task<(ParkingFacility Facility, Vehicle Vehicle, Reservation Reservation)> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser { Id = "u1", UserName = "u1@test.local", Email = "u1@test.local", FullName = "Driver One" };
        db.Users.Add(user);

        var facility = new ParkingFacility { Name = "Plaza", Address = "Road 1", City = "Abbottabad", Latitude = 34.19, Longitude = 73.24, IsActive = true };
        db.ParkingFacilities.Add(facility);
        await db.SaveChangesAsync();

        var zone = new ParkingZone { FacilityId = facility.FacilityId, ZoneName = "Z1", IsActive = true };
        db.ParkingZones.Add(zone);
        await db.SaveChangesAsync();

        var space = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        db.ParkingSpaces.Add(space);

        var vehicle = new Vehicle { OwnerUserId = user.Id, RegistrationNumber = "ICT-2026", VehicleType = VehicleType.Car, Make = "Honda", Model = "Civic", IsActive = true };
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        var reservation = new Reservation
        {
            BookingReference = "PRK-TEST-001",
            CustomerId = user.Id,
            VehicleId = vehicle.VehicleId,
            SpaceId = space.SpaceId,
            StartTime = DateTime.Now,
            EndTime = DateTime.Now.AddHours(2),
            EstimatedAmount = 160m
        };
        reservation.InitializeStatus(ReservationStatus.Confirmed);
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        return (facility, vehicle, reservation);
    }

    [Fact]
    public async Task Anpr_ExactHighConfidenceMatch_OpensGate()
    {
        using var db = CreateDb();
        var (facility, _, reservation) = await SeedAsync(db);
        var audit = new AuditService(db);
        var gate = new GateControlService(db, audit);
        var anpr = new AnprService(db, gate, audit);

        var outcome = await anpr.ProcessDetectionAsync("CAM-ENTRY-01", " ict-2026 ", 0.95, facilityId: facility.FacilityId);

        Assert.Equal("ICT-2026", outcome.Detection.DetectedPlateText);
        Assert.Equal(PlateMatchStatus.Matched, outcome.Detection.MatchStatus);
        Assert.Equal(reservation.ReservationId, outcome.Detection.ReservationId);
        Assert.NotNull(outcome.TriggeredGateEvent);
        Assert.Equal(GateEventResult.Opened, outcome.TriggeredGateEvent!.Result);
    }

    [Fact]
    public async Task Anpr_LowConfidenceOrFuzzyMatch_QueuesForOperatorReview_AndRejectsAutoGate()
    {
        using var db = CreateDb();
        var (facility, _, _) = await SeedAsync(db);
        var audit = new AuditService(db);
        var gate = new GateControlService(db, audit);
        var anpr = new AnprService(db, gate, audit);

        // Fuzzy typo (ICT-202B instead of ICT-2026) -> NeedsReview
        var outcome = await anpr.ProcessDetectionAsync("CAM-ENTRY-01", "ICT-202B", 0.91, facilityId: facility.FacilityId);

        Assert.Equal(PlateMatchStatus.NeedsReview, outcome.Detection.MatchStatus);
        Assert.Equal(GateEventResult.Rejected, outcome.TriggeredGateEvent!.Result);

        // Operator reviews, corrects plate, and approves -> Opens gate via manual override
        var reviewed = await anpr.ReviewAndOverrideAsync(
            outcome.Detection.DetectionId, "ICT-2026", approveAndOpenGate: true, "op-1", "Gate Operator", "Verified visually");

        Assert.Equal(PlateMatchStatus.Matched, reviewed.Detection.MatchStatus);
        Assert.Equal("ICT-2026", reviewed.Detection.DetectedPlateText);
        Assert.NotNull(reviewed.TriggeredGateEvent);
        Assert.Equal(GateEventResult.Opened, reviewed.TriggeredGateEvent!.Result);
    }

    [Fact]
    public async Task Anpr_UnknownPlate_IsUnmatched_AndGateRejected()
    {
        using var db = CreateDb();
        var (facility, _, _) = await SeedAsync(db);
        var audit = new AuditService(db);
        var gate = new GateControlService(db, audit);
        var anpr = new AnprService(db, gate, audit);

        var outcome = await anpr.ProcessDetectionAsync("CAM-ENTRY-01", "XYZ-9999", 0.96, facilityId: facility.FacilityId);

        Assert.Equal(PlateMatchStatus.Unmatched, outcome.Detection.MatchStatus);
        Assert.Equal(GateEventResult.Rejected, outcome.TriggeredGateEvent!.Result);
    }

    [Fact]
    public async Task GateFailure_FollowedByManualOperatorOverride_Succeeds()
    {
        using var db = CreateDb();
        var (facility, _, reservation) = await SeedAsync(db);
        var audit = new AuditService(db);
        var gate = new GateControlService(db, audit);
        var anpr = new AnprService(db, gate, audit);

        var outcome = await anpr.ProcessDetectionAsync(
            "CAM-ENTRY-01", "ICT-2026", 0.95, facilityId: facility.FacilityId, simulateGateFailure: true);

        Assert.Equal(GateEventResult.Failed, outcome.TriggeredGateEvent!.Result);

        var overrideEv = await gate.ManualOverrideOpenAsync(
            facility.FacilityId, "GATE-ENTRY-01", "op-1", "Gate Operator", "Controller timeout fallback", reservation.ReservationId);

        Assert.Equal(GateEventResult.Opened, overrideEv.Result);
        Assert.Contains("MANUAL OVERRIDE", overrideEv.Notes);
    }
}
