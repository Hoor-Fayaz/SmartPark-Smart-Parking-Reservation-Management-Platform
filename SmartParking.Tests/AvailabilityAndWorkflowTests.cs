using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Implementations;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Tests;

public class AvailabilityAndWorkflowTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<(ParkingFacility Facility, ParkingSpace Space1, ParkingSpace Space2, Vehicle Vehicle)> SeedBasicDataAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser { Id = "cust-1", UserName = "c@test.local", Email = "c@test.local", FullName = "Test Driver" };
        db.Users.Add(user);

        var facility = new ParkingFacility { Name = "Test Plaza", Address = "Main Rd", City = "Abbottabad", TurnaroundMinutes = 0, IsActive = true };
        db.ParkingFacilities.Add(facility);
        await db.SaveChangesAsync();

        var zone = new ParkingZone { FacilityId = facility.FacilityId, ZoneName = "Zone A", IsActive = true };
        db.ParkingZones.Add(zone);
        await db.SaveChangesAsync();

        var s1 = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        var s2 = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-102", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        db.ParkingSpaces.AddRange(s1, s2);

        var vehicle = new Vehicle { OwnerUserId = user.Id, RegistrationNumber = "ICT-100", VehicleType = VehicleType.Car, Make = "Honda", Model = "Civic", IsActive = true };
        db.Vehicles.Add(vehicle);

        db.PricingRules.Add(new PricingRule
        {
            FacilityId = facility.FacilityId,
            VehicleType = VehicleType.Car,
            FirstHourRate = 100m,
            AdditionalHourRate = 50m,
            DailyCap = 400m,
            TaxPercentage = 0m,
            EffectiveFrom = DateTime.Today.AddDays(-1),
            IsActive = true
        });

        await db.SaveChangesAsync();
        return (facility, s1, s2, vehicle);
    }

    [Fact]
    public void HalfOpenIntervalOverlap_AdjacentBookingsDoNotOverlap()
    {
        using var db = CreateInMemoryContext();
        var availability = new AvailabilityService(db);

        var t08 = new DateTime(2026, 12, 20, 8, 0, 0);
        var t10 = new DateTime(2026, 12, 20, 10, 0, 0);
        var t12 = new DateTime(2026, 12, 20, 12, 0, 0);

        // [08:00, 10:00) and [10:00, 12:00) -> NOT overlapping
        Assert.False(availability.IntervalsOverlap(t08, t10, t10, t12));
        // [08:00, 10:00) and [09:30, 11:00) -> OVERLAPPING
        Assert.True(availability.IntervalsOverlap(t08, t10, t08.AddMinutes(90), t10.AddHours(1)));
    }

    [Fact]
    public async Task ReservationService_BlocksOverlappingManualBooking_AllowsCancelledSlot()
    {
        using var db = CreateInMemoryContext();
        var (facility, s1, _, vehicle) = await SeedBasicDataAsync(db);

        var availability = new AvailabilityService(db);
        var billing = new BillingService(db, new StandardHourlyPricingStrategy());
        var reservationService = new ReservationService(
            db, availability, billing,
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            new NotificationService(db),
            new AuditService(db));

        var start = DateTime.Now.AddHours(2);
        var end = start.AddHours(2);

        // First booking succeeds on Space A-101
        var r1 = await reservationService.CreateReservationAsync(
            "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
            start, end, AllocationMode.Manual, preferredSpaceId: s1.SpaceId);

        Assert.Equal(ReservationStatus.Confirmed, r1.Status);

        // Overlapping booking on Space A-101 MUST be rejected
        await Assert.ThrowsAsync<SpaceUnavailableException>(() =>
            reservationService.CreateReservationAsync(
                "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
                start.AddMinutes(30), end.AddMinutes(30), AllocationMode.Manual, preferredSpaceId: s1.SpaceId));

        // Adjacent booking [end, end+2h) on Space A-101 MUST succeed
        var rAdjacent = await reservationService.CreateReservationAsync(
            "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
            end, end.AddHours(2), AllocationMode.Manual, preferredSpaceId: s1.SpaceId);
        Assert.Equal(ReservationStatus.Confirmed, rAdjacent.Status);

        // Cancel first booking -> original slot becomes available again
        await reservationService.CancelReservationAsync(r1.ReservationId, "cust-1", "Test Driver");
        var rRebooked = await reservationService.CreateReservationAsync(
            "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
            start, end, AllocationMode.Manual, preferredSpaceId: s1.SpaceId);
        Assert.Equal(ReservationStatus.Confirmed, rRebooked.Status);
    }

    [Fact]
    public async Task EndToEndWorkflow_ReserveCheckInCheckOutGeneratesInvoice()
    {
        using var db = CreateInMemoryContext();
        var (facility, _, _, vehicle) = await SeedBasicDataAsync(db);

        var availability = new AvailabilityService(db);
        var billing = new BillingService(db, new StandardHourlyPricingStrategy());
        var notifications = new NotificationService(db);
        var audit = new AuditService(db);

        var reservationService = new ReservationService(
            db, availability, billing,
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            notifications, audit);

        var sessionService = new ParkingSessionService(db, billing, notifications, audit);

        var start = DateTime.Now.AddHours(1);
        var reservation = await reservationService.CreateReservationAsync(
            "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
            start, start.AddHours(2), AllocationMode.Automatic);

        var session = await sessionService.CheckInAsync(reservation.ReservationId, "op-1", "Gate Operator");
        Assert.Equal(SessionStatus.Active, session.SessionStatus);

        var (completedSession, payment, invoice) = await sessionService.CheckOutAsync(
            session.SessionId, "op-1", "Gate Operator", PaymentMethod.Card);

        Assert.Equal(SessionStatus.Completed, completedSession.SessionStatus);
        Assert.Equal(PaymentStatus.Paid, payment.PaymentStatus);
        Assert.StartsWith("INV-", invoice.InvoiceNumber);
        Assert.Equal(100m, invoice.Total); // 1st hour minimum
    }

    [Fact]
    public async Task CustomerSelfPay_PreventsDoubleChargeAtOperatorCheckOut()
    {
        using var db = CreateInMemoryContext();
        var (facility, _, _, vehicle) = await SeedBasicDataAsync(db);

        var availability = new AvailabilityService(db);
        var notifications = new NotificationService(db);
        var audit = new AuditService(db);
        var billing = new BillingService(db, new StandardHourlyPricingStrategy(), notifications, audit);

        var reservationService = new ReservationService(
            db, availability, billing,
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            notifications, audit);

        var sessionService = new ParkingSessionService(db, billing, notifications, audit, availability);

        var start = DateTime.Now.AddHours(1);
        var reservation = await reservationService.CreateReservationAsync(
            "cust-1", "Test Driver", facility.FacilityId, vehicle.VehicleId,
            start, start.AddHours(2), AllocationMode.Automatic);

        // Customer pays online before arriving (PKR 150 for 2 hours)
        var (prePayment, preInvoice) = await billing.PayReservationByCustomerAsync(
            reservation.ReservationId, "cust-1", "Test Driver", PaymentMethod.MobileWallet, "0300-1234567");

        Assert.Equal(PaymentStatus.Paid, prePayment.PaymentStatus);
        Assert.Equal(150m, preInvoice.Total);

        // Operator checks in and checks out within the paid window -> should NOT double-charge!
        var session = await sessionService.CheckInAsync(reservation.ReservationId, "op-1", "Gate Operator");
        var (_, checkoutPayment, checkoutInvoice) = await sessionService.CheckOutAsync(
            session.SessionId, "op-1", "Gate Operator", PaymentMethod.Card);

        Assert.Equal(prePayment.PaymentId, checkoutPayment.PaymentId);
        Assert.Equal(preInvoice.InvoiceId, checkoutInvoice.InvoiceId);
        Assert.Equal(1, await db.Payments.CountAsync(p => p.PaymentStatus == PaymentStatus.Paid));
    }
}
