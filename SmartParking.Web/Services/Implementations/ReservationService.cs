using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Hubs;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Web.Services.Implementations;

public class ReservationService : IReservationService
{
    private readonly ApplicationDbContext _context;
    private readonly IAvailabilityService _availabilityService;
    private readonly IBillingService _billingService;
    private readonly IEnumerable<IAllocationStrategy> _allocationStrategies;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;
    private readonly IHubContext<ParkingHub>? _hub;

    public ReservationService(
        ApplicationDbContext context,
        IAvailabilityService availabilityService,
        IBillingService billingService,
        IEnumerable<IAllocationStrategy> allocationStrategies,
        INotificationService notificationService,
        IAuditService auditService,
        IHubContext<ParkingHub>? hub = null)
    {
        _context = context;
        _availabilityService = availabilityService;
        _billingService = billingService;
        _allocationStrategies = allocationStrategies;
        _notificationService = notificationService;
        _auditService = auditService;
        _hub = hub;
    }

    public async Task<Reservation> CreateReservationAsync(
        string customerId,
        string customerName,
        int facilityId,
        int vehicleId,
        DateTime startTime,
        DateTime endTime,
        AllocationMode allocationMode,
        int? preferredSpaceId = null,
        string? discountCode = null)
    {
        if (endTime <= startTime)
        {
            throw new InvalidTimeRangeException("Reservation end time must be later than start time.");
        }

        if (startTime < DateTime.Now.AddMinutes(-5))
        {
            throw new InvalidTimeRangeException("Reservation start time cannot be in the past.");
        }

        var vehicle = await _context.Vehicles
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.VehicleId == vehicleId && v.OwnerUserId == customerId && v.IsActive);

        if (vehicle == null)
        {
            throw new ParkingDomainException("Selected vehicle was not found or does not belong to your account.");
        }

        var strategy = _allocationStrategies.FirstOrDefault(s => s.Mode == allocationMode)
            ?? throw new InvalidOperationException($"No allocation strategy registered for {allocationMode}.");

        // Use a database transaction when backed by a relational provider (e.g. SQL Server)
        var useTransaction = _context.Database.IsRelational();
        await using var tx = useTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var availableSpaces = await _availabilityService.GetAvailableSpacesAsync(
                facilityId, vehicle.VehicleType, startTime, endTime);

            var allocatedSpace = strategy.AllocateSpace(availableSpaces, preferredSpaceId);

            // Re-verify inside transaction to guard against race conditions
            var stillAvailable = await _availabilityService.IsSpaceAvailableAsync(
                allocatedSpace.SpaceId, startTime, endTime);

            if (!stillAvailable)
            {
                throw new SpaceUnavailableException(
                    $"Space {allocatedSpace.SpaceCode} was just booked by another user. Please try again.");
            }

            var feeEstimate = await _billingService.CalculateFeeAsync(
                facilityId, vehicle.VehicleType, startTime, endTime, discountCode);

            var bookingRef = $"PRK-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(10000, 99999)}";

            var reservation = new Reservation
            {
                BookingReference = bookingRef,
                CustomerId = customerId,
                VehicleId = vehicleId,
                SpaceId = allocatedSpace.SpaceId,
                StartTime = startTime,
                EndTime = endTime,
                EstimatedAmount = feeEstimate.TotalAmount,
                DiscountCode = string.IsNullOrWhiteSpace(discountCode) ? null : discountCode.Trim().ToUpperInvariant(),
                CreatedAt = DateTime.Now
            };

            reservation.TransitionTo(
                ReservationStatus.Confirmed,
                customerName,
                $"Confirmed via {allocationMode} allocation for space {allocatedSpace.SpaceCode}.");

            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                customerId,
                "Reservation Confirmed",
                $"Booking {bookingRef} confirmed for space {allocatedSpace.SpaceCode} ({startTime:g} - {endTime:g}). Estimated fee: PKR {feeEstimate.TotalAmount:N2}.");

            await _auditService.LogAsync(
                customerId,
                customerName,
                "CreateReservation",
                nameof(Reservation),
                reservation.ReservationId.ToString(),
                $"Ref={bookingRef}, Space={allocatedSpace.SpaceCode}, Mode={allocationMode}, Est={feeEstimate.TotalAmount:N2}");

            if (tx != null)
            {
                await tx.CommitAsync();
            }

            if (_hub != null)
            {
                await _hub.Clients.All.SendAsync("ParkingActivity", new
                {
                    Title = "New Reservation Confirmed",
                    Message = $"{customerName} booked space {allocatedSpace.SpaceCode} ({bookingRef}).",
                    Type = "info"
                });
            }

            return reservation;
        }
        catch
        {
            if (tx != null)
            {
                await tx.RollbackAsync();
            }
            throw;
        }
    }

    public async Task CancelReservationAsync(
        int reservationId,
        string actingUserId,
        string actingUserName,
        bool isAdminOrManager = false,
        string? reason = null)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Space)
            .FirstOrDefaultAsync(r => r.ReservationId == reservationId);

        if (reservation == null)
        {
            throw new ParkingDomainException("Reservation not found.");
        }

        if (!isAdminOrManager && reservation.CustomerId != actingUserId)
        {
            throw new UnauthorizedAccessException("You are not authorized to cancel this reservation.");
        }

        reservation.TransitionTo(
            ReservationStatus.Cancelled,
            actingUserName,
            reason ?? "Cancelled by user.");

        await _context.SaveChangesAsync();

        await _notificationService.NotifyAsync(
            reservation.CustomerId,
            "Reservation Cancelled",
            $"Booking {reservation.BookingReference} (Space {reservation.Space?.SpaceCode}) has been cancelled.");

        await _auditService.LogAsync(
            actingUserId,
            actingUserName,
            "CancelReservation",
            nameof(Reservation),
            reservation.ReservationId.ToString(),
            $"Ref={reservation.BookingReference}. Reason={reason ?? "None"}");
    }

    public async Task<int> ExpireOverdueReservationsAsync(int graceMinutes = 30)
    {
        var cutoff = DateTime.Now.AddMinutes(-graceMinutes);

        var overdue = await _context.Reservations
            .Where(r => r.Status == ReservationStatus.Confirmed && r.StartTime < cutoff)
            .ToListAsync();

        foreach (var r in overdue)
        {
            r.TransitionTo(ReservationStatus.Expired, "System", $"No check-in within {graceMinutes} minutes of start time.");
        }

        if (overdue.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        return overdue.Count;
    }

    public async Task<Reservation?> GetByReferenceAsync(string bookingReference)
    {
        if (string.IsNullOrWhiteSpace(bookingReference)) return null;
        var normalized = bookingReference.Trim().ToUpperInvariant();

        return await _context.Reservations
            .Include(r => r.Customer)
            .Include(r => r.Vehicle)
            .Include(r => r.Space)
                .ThenInclude(s => s!.Zone)
                    .ThenInclude(z => z!.Facility)
            .Include(r => r.ParkingSession)
            .Include(r => r.StatusHistory)
            .FirstOrDefaultAsync(r => r.BookingReference.ToUpper() == normalized);
    }
}
