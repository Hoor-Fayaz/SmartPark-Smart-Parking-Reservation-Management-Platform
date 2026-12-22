using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Models.Entities;

namespace SmartParking.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<ParkingFacility> ParkingFacilities => Set<ParkingFacility>();
    public DbSet<ParkingZone> ParkingZones => Set<ParkingZone>();
    public DbSet<ParkingSpace> ParkingSpaces => Set<ParkingSpace>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationStatusHistory> ReservationStatusHistories => Set<ReservationStatusHistory>();
    public DbSet<ParkingSession> ParkingSessions => Set<ParkingSession>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Discount> Discounts => Set<Discount>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<VehicleDetectionEvent> VehicleDetectionEvents => Set<VehicleDetectionEvent>();
    public DbSet<GateEvent> GateEvents => Set<GateEvent>();
    public DbSet<ParkingPass> ParkingPasses => Set<ParkingPass>();
    public DbSet<FacilityReview> FacilityReviews => Set<FacilityReview>();
    public DbSet<FavoriteFacility> FavoriteFacilities => Set<FavoriteFacility>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Vehicle
        builder.Entity<Vehicle>(e =>
        {
            e.HasIndex(v => v.RegistrationNumber).IsUnique();
            e.HasOne(v => v.Owner)
                .WithMany(u => u.Vehicles)
                .HasForeignKey(v => v.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ParkingZone -> ParkingFacility
        builder.Entity<ParkingZone>(e =>
        {
            e.HasOne(z => z.Facility)
                .WithMany(f => f.Zones)
                .HasForeignKey(z => z.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ParkingSpace -> ParkingZone
        builder.Entity<ParkingSpace>(e =>
        {
            e.HasIndex(s => new { s.ZoneId, s.SpaceCode }).IsUnique();
            e.HasOne(s => s.Zone)
                .WithMany(z => z.Spaces)
                .HasForeignKey(s => s.ZoneId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Reservation
        builder.Entity<Reservation>(e =>
        {
            e.HasIndex(r => r.BookingReference).IsUnique();
            e.HasIndex(r => new { r.SpaceId, r.StartTime, r.EndTime });

            e.HasOne(r => r.Customer)
                .WithMany(u => u.Reservations)
                .HasForeignKey(r => r.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.Vehicle)
                .WithMany(v => v.Reservations)
                .HasForeignKey(r => r.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.Space)
                .WithMany(s => s.Reservations)
                .HasForeignKey(r => r.SpaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ReservationStatusHistory
        builder.Entity<ReservationStatusHistory>(e =>
        {
            e.HasOne(h => h.Reservation)
                .WithMany(r => r.StatusHistory)
                .HasForeignKey(h => h.ReservationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ParkingSession
        builder.Entity<ParkingSession>(e =>
        {
            e.HasOne(s => s.Reservation)
                .WithOne(r => r.ParkingSession)
                .HasForeignKey<ParkingSession>(s => s.ReservationId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(s => s.Vehicle)
                .WithMany(v => v.ParkingSessions)
                .HasForeignKey(s => s.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(s => s.Space)
                .WithMany(sp => sp.ParkingSessions)
                .HasForeignKey(s => s.SpaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // PricingRule
        builder.Entity<PricingRule>(e =>
        {
            e.HasOne(p => p.Facility)
                .WithMany(f => f.PricingRules)
                .HasForeignKey(p => p.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Payment
        builder.Entity<Payment>(e =>
        {
            e.HasIndex(p => p.Reference).IsUnique();

            e.HasOne(p => p.Reservation)
                .WithMany(r => r.Payments)
                .HasForeignKey(p => p.ReservationId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Session)
                .WithMany(s => s.Payments)
                .HasForeignKey(p => p.SessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Invoice -> Payment (1:1)
        builder.Entity<Invoice>(e =>
        {
            e.HasIndex(i => i.InvoiceNumber).IsUnique();
            e.HasOne(i => i.Payment)
                .WithOne(p => p.Invoice)
                .HasForeignKey<Invoice>(i => i.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Discount
        builder.Entity<Discount>(e =>
        {
            e.HasIndex(d => d.Code).IsUnique();
        });

        // Notification
        builder.Entity<Notification>(e =>
        {
            e.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // MaintenanceRecord
        builder.Entity<MaintenanceRecord>(e =>
        {
            e.HasOne(m => m.Space)
                .WithMany(s => s.MaintenanceRecords)
                .HasForeignKey(m => m.SpaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AuditLog
        builder.Entity<AuditLog>(e =>
        {
            e.HasOne(a => a.User)
                .WithMany(u => u.AuditLogs)
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // VehicleDetectionEvent (ANPR)
        builder.Entity<VehicleDetectionEvent>(e =>
        {
            e.HasIndex(d => d.CapturedAt);
            e.HasOne(d => d.Vehicle)
                .WithMany()
                .HasForeignKey(d => d.VehicleId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(d => d.Reservation)
                .WithMany()
                .HasForeignKey(d => d.ReservationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // GateEvent
        builder.Entity<GateEvent>(e =>
        {
            e.HasIndex(g => g.EventTime);
            e.HasOne(g => g.Facility)
                .WithMany(f => f.GateEvents)
                .HasForeignKey(g => g.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(g => g.Vehicle)
                .WithMany()
                .HasForeignKey(g => g.VehicleId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(g => g.Reservation)
                .WithMany()
                .HasForeignKey(g => g.ReservationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // ParkingPass
        builder.Entity<ParkingPass>(e =>
        {
            e.HasIndex(p => p.PassCode).IsUnique();
            e.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Facility)
                .WithMany(f => f.Passes)
                .HasForeignKey(p => p.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // FacilityReview
        builder.Entity<FacilityReview>(e =>
        {
            e.HasOne(r => r.Facility)
                .WithMany(f => f.Reviews)
                .HasForeignKey(r => r.FacilityId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.Customer)
                .WithMany()
                .HasForeignKey(r => r.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.Reservation)
                .WithMany()
                .HasForeignKey(r => r.ReservationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // FavoriteFacility
        builder.Entity<FavoriteFacility>(e =>
        {
            e.HasIndex(f => new { f.UserId, f.FacilityId }).IsUnique();
            e.HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(f => f.Facility)
                .WithMany()
                .HasForeignKey(f => f.FacilityId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // WaitlistEntry
        builder.Entity<WaitlistEntry>(e =>
        {
            e.HasIndex(w => new { w.FacilityId, w.VehicleType, w.IsNotified });
            e.HasOne(w => w.User)
                .WithMany()
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(w => w.Facility)
                .WithMany()
                .HasForeignKey(w => w.FacilityId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
