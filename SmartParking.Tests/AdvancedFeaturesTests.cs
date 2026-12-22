using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Implementations;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Tests;

public class AdvancedFeaturesTests
{
    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void PeakHourPricingStrategy_AppliesSurgeDuringEveningAndWeekends_NotOffPeak()
    {
        var rule = new PricingRule
        {
            FacilityId = 1,
            VehicleType = VehicleType.Car,
            FirstHourRate = 100m,
            AdditionalHourRate = 60m,
            DailyCap = 500m,
            TaxPercentage = 0m,
            EffectiveFrom = new DateTime(2026, 1, 1),
            IsActive = true
        };

        var strategy = new PeakHourPricingStrategy(1.25m);

        // Tuesday 10:00 AM -> Off-peak
        var offPeakStart = new DateTime(2026, 12, 22, 10, 0, 0);
        var offPeak = strategy.Calculate(offPeakStart, offPeakStart.AddHours(1), rule);
        Assert.Equal(100m, offPeak.TotalAmount);

        // Tuesday 18:00 (6 PM) -> Evening Peak 1.25x
        var peakStart = new DateTime(2026, 12, 22, 18, 0, 0);
        var peak = strategy.Calculate(peakStart, peakStart.AddHours(1), rule);
        Assert.Equal(125m, peak.TotalAmount);
        Assert.Contains("Peak Surge", peak.BreakdownSummary);

        // Saturday 11:00 AM -> Weekend Peak 1.25x
        var weekendStart = new DateTime(2026, 12, 26, 11, 0, 0);
        var weekend = strategy.Calculate(weekendStart, weekendStart.AddHours(1), rule);
        Assert.Equal(125m, weekend.TotalAmount);
    }

    [Fact]
    public async Task ExtendReservation_SucceedsWhenFree_RejectsWhenNextSlotConflicts()
    {
        using var db = CreateDb();
        var user = new ApplicationUser { Id = "u1", UserName = "u1@test.local", Email = "u1@test.local", FullName = "Driver" };
        db.Users.Add(user);
        var facility = new ParkingFacility { Name = "Plaza", Address = "Rd", City = "Abbottabad", IsActive = true };
        db.ParkingFacilities.Add(facility);
        await db.SaveChangesAsync();

        var zone = new ParkingZone { FacilityId = facility.FacilityId, ZoneName = "Z1", IsActive = true };
        db.ParkingZones.Add(zone);
        await db.SaveChangesAsync();

        var space = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        db.ParkingSpaces.Add(space);
        var vehicle = new Vehicle { OwnerUserId = user.Id, RegistrationNumber = "ICT-555", VehicleType = VehicleType.Car, Make = "Toyota", Model = "Yaris", IsActive = true };
        db.Vehicles.Add(vehicle);
        db.PricingRules.Add(new PricingRule
        {
            FacilityId = facility.FacilityId, VehicleType = VehicleType.Car,
            FirstHourRate = 100m, AdditionalHourRate = 50m, DailyCap = 500m, TaxPercentage = 0m,
            EffectiveFrom = DateTime.Today.AddDays(-1), IsActive = true
        });
        await db.SaveChangesAsync();

        var availability = new AvailabilityService(db);
        var billing = new BillingService(db, new StandardHourlyPricingStrategy());
        var resService = new ReservationService(
            db, availability, billing,
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            new NotificationService(db), new AuditService(db));

        var start = DateTime.Now.AddHours(2);
        var r1 = await resService.CreateReservationAsync("u1", "Driver", facility.FacilityId, vehicle.VehicleId, start, start.AddHours(1), AllocationMode.Manual, space.SpaceId);

        // Extend by +1 hour when free -> succeeds
        var extended = await resService.ExtendReservationAsync(r1.ReservationId, 1, "u1", "Driver");
        Assert.Equal(start.AddHours(2), extended.EndTime);
        Assert.Equal(150m, extended.EstimatedAmount);

        // Book adjacent slot [start+2h, start+4h)
        await resService.CreateReservationAsync("u1", "Driver", facility.FacilityId, vehicle.VehicleId, start.AddHours(2), start.AddHours(4), AllocationMode.Manual, space.SpaceId);

        // Trying to extend r1 further must be rejected due to overlap!
        await Assert.ThrowsAsync<SpaceUnavailableException>(() =>
            resService.ExtendReservationAsync(r1.ReservationId, 1, "u1", "Driver"));
    }

    [Fact]
    public async Task MonthlyPass_CoversBookingFeeAtMatchingFacility()
    {
        using var db = CreateDb();
        var user = new ApplicationUser { Id = "u2", UserName = "u2@test.local", Email = "u2@test.local", FullName = "Student" };
        db.Users.Add(user);
        var facility = new ParkingFacility { Name = "COMSATS", Address = "Rd", City = "Abbottabad", IsActive = true };
        db.ParkingFacilities.Add(facility);
        await db.SaveChangesAsync();

        var zone = new ParkingZone { FacilityId = facility.FacilityId, ZoneName = "Z1", IsActive = true };
        db.ParkingZones.Add(zone);
        await db.SaveChangesAsync();

        var space = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        db.ParkingSpaces.Add(space);
        var vehicle = new Vehicle { OwnerUserId = user.Id, RegistrationNumber = "ABT-999", VehicleType = VehicleType.Car, Make = "Suzuki", Model = "Alto", IsActive = true };
        db.Vehicles.Add(vehicle);
        db.PricingRules.Add(new PricingRule
        {
            FacilityId = facility.FacilityId, VehicleType = VehicleType.Car,
            FirstHourRate = 100m, AdditionalHourRate = 60m, DailyCap = 500m, TaxPercentage = 5m,
            EffectiveFrom = DateTime.Today.AddDays(-1), IsActive = true
        });
        db.ParkingPasses.Add(new ParkingPass
        {
            UserId = user.Id, FacilityId = facility.FacilityId, PlanName = "Student Monthly Pass",
            VehicleType = VehicleType.Car, PricePaid = 2500m, ValidFrom = DateTime.Today.AddDays(-1),
            ValidTo = DateTime.Today.AddDays(29), PassCode = "PASS-TEST-1", IsActive = true
        });
        await db.SaveChangesAsync();

        var resService = new ReservationService(
            db, new AvailabilityService(db), new BillingService(db, new StandardHourlyPricingStrategy()),
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            new NotificationService(db), new AuditService(db));

        var start = DateTime.Now.AddHours(1);
        var res = await resService.CreateReservationAsync("u2", "Student", facility.FacilityId, vehicle.VehicleId, start, start.AddHours(3), AllocationMode.Automatic);

        Assert.Equal(0m, res.EstimatedAmount);
        Assert.Equal("MONTHLY-PASS", res.DiscountCode);
    }

    [Fact]
    public void PdfInvoiceService_GeneratesValidPdfBytes()
    {
        var pdfService = new PdfInvoiceService();
        var invoice = new Invoice
        {
            InvoiceNumber = "INV-20261222-00001",
            Subtotal = 220m,
            Discount = 20m,
            Tax = 10m,
            Total = 210m,
            IssuedAt = DateTime.Now,
            Payment = new Payment
            {
                Reference = "PAY-TEST-1234",
                Method = PaymentMethod.Card,
                Amount = 210m,
                PaymentStatus = PaymentStatus.Paid
            }
        };

        var bytes = pdfService.GenerateInvoicePdf(invoice);

        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 500);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task Waitlist_AutomaticallyNotifiesCustomerWhenOverlappingReservationCancels()
    {
        using var db = CreateDb();
        var u1 = new ApplicationUser { Id = "u1", UserName = "u1@t.local", Email = "u1@t.local", FullName = "User 1" };
        var u2 = new ApplicationUser { Id = "u2", UserName = "u2@t.local", Email = "u2@t.local", FullName = "User 2" };
        db.Users.AddRange(u1, u2);
        var facility = new ParkingFacility { Name = "Lot 1", Address = "Rd", City = "Abbottabad", IsActive = true };
        db.ParkingFacilities.Add(facility);
        await db.SaveChangesAsync();

        var zone = new ParkingZone { FacilityId = facility.FacilityId, ZoneName = "Z1", IsActive = true };
        db.ParkingZones.Add(zone);
        await db.SaveChangesAsync();

        var space = new ParkingSpace { ZoneId = zone.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active, IsActive = true };
        db.ParkingSpaces.Add(space);
        var v1 = new Vehicle { OwnerUserId = u1.Id, RegistrationNumber = "ICT-111", VehicleType = VehicleType.Car, Make = "Honda", Model = "City", IsActive = true };
        db.Vehicles.Add(v1);
        db.PricingRules.Add(new PricingRule
        {
            FacilityId = facility.FacilityId, VehicleType = VehicleType.Car,
            FirstHourRate = 100m, AdditionalHourRate = 50m, DailyCap = 500m, TaxPercentage = 0m,
            EffectiveFrom = DateTime.Today.AddDays(-1), IsActive = true
        });
        await db.SaveChangesAsync();

        var resService = new ReservationService(
            db, new AvailabilityService(db), new BillingService(db, new StandardHourlyPricingStrategy()),
            new IAllocationStrategy[] { new ManualAllocationStrategy(), new AutomaticAllocationStrategy() },
            new NotificationService(db), new AuditService(db));

        var start = DateTime.Now.AddHours(2);
        var end = start.AddHours(2);
        var r1 = await resService.CreateReservationAsync(u1.Id, "User 1", facility.FacilityId, v1.VehicleId, start, end, AllocationMode.Automatic);

        // u2 joins waitlist for the same slot
        var wait = new WaitlistEntry
        {
            UserId = u2.Id, FacilityId = facility.FacilityId, VehicleType = VehicleType.Car,
            DesiredStart = start, DesiredEnd = end, IsNotified = false
        };
        db.WaitlistEntries.Add(wait);
        await db.SaveChangesAsync();

        // u1 cancels -> u2 should automatically be notified!
        await resService.CancelReservationAsync(r1.ReservationId, u1.Id, "User 1");

        var updatedWait = await db.WaitlistEntries.FindAsync(wait.WaitlistId);
        Assert.True(updatedWait!.IsNotified);
        Assert.True(await db.Notifications.AnyAsync(n => n.UserId == u2.Id && n.Title.Contains("Waitlist")));
    }
}
