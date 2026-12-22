using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Hubs;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Implementations;

public class ParkingSessionService : IParkingSessionService
{
    private readonly ApplicationDbContext _context;
    private readonly IBillingService _billingService;
    private readonly IAvailabilityService _availabilityService;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;
    private readonly IHubContext<ParkingHub>? _hub;

    public ParkingSessionService(
        ApplicationDbContext context,
        IBillingService billingService,
        INotificationService notificationService,
        IAuditService auditService,
        IAvailabilityService? availabilityService = null,
        IHubContext<ParkingHub>? hub = null)
    {
        _context = context;
        _billingService = billingService;
        _availabilityService = availabilityService ?? new AvailabilityService(context);
        _notificationService = notificationService;
        _auditService = auditService;
        _hub = hub;
    }

    public async Task<ParkingSession> CheckInAsync(int reservationId, string operatorUserId, string operatorUserName)
    {
        var useTransaction = _context.Database.IsRelational();
        await using var tx = useTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var reservation = await _context.Reservations
                .Include(r => r.Space)
                .Include(r => r.Vehicle)
                .Include(r => r.ParkingSession)
                .FirstOrDefaultAsync(r => r.ReservationId == reservationId);

            if (reservation == null)
                throw new ParkingDomainException("Reservation not found.");

            if (reservation.ParkingSession != null)
                throw new ParkingDomainException("A parking session already exists for this reservation.");

            reservation.TransitionTo(
                ReservationStatus.CheckedIn,
                operatorUserName,
                $"Vehicle {reservation.Vehicle?.RegistrationNumber} checked in at space {reservation.Space?.SpaceCode}.");

            var session = new ParkingSession
            {
                ReservationId = reservation.ReservationId,
                VehicleId = reservation.VehicleId,
                SpaceId = reservation.SpaceId,
                EntryTime = DateTime.Now,
                CheckedInByUserId = operatorUserId
            };

            _context.ParkingSessions.Add(session);
            await _context.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                reservation.CustomerId,
                "Vehicle Checked In",
                $"Your vehicle ({reservation.Vehicle?.RegistrationNumber}) checked in for booking {reservation.BookingReference} at space {reservation.Space?.SpaceCode}.");

            await _auditService.LogAsync(
                operatorUserId,
                operatorUserName,
                "VehicleCheckIn",
                nameof(ParkingSession),
                session.SessionId.ToString(),
                $"Reservation={reservation.BookingReference}, Space={reservation.Space?.SpaceCode}");

            if (tx != null) await tx.CommitAsync();

            if (_hub != null)
            {
                await _hub.Clients.All.SendAsync("ParkingActivity", new
                {
                    Title = "Vehicle Checked In",
                    Message = $"Vehicle {reservation.Vehicle?.RegistrationNumber} entered bay {reservation.Space?.SpaceCode}.",
                    Type = "success"
                });
            }

            return session;
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<ParkingSession> WalkInCheckInAsync(
        int facilityId,
        string registrationNumber,
        VehicleType vehicleType,
        string operatorUserId,
        string operatorUserName)
    {
        if (string.IsNullOrWhiteSpace(registrationNumber))
            throw new ParkingDomainException("Vehicle registration plate number is required for walk-in check-in.");

        var plate = registrationNumber.Trim().ToUpperInvariant();
        var now = DateTime.Now;

        var available = await _availabilityService.GetAvailableSpacesAsync(facilityId, vehicleType, now, now.AddHours(2));
        var chosenSpace = available.FirstOrDefault()
            ?? throw new SpaceUnavailableException($"No {vehicleType} bays are currently available for walk-in entry at this facility.");

        var vehicle = await _context.Vehicles.FirstOrDefaultAsync(v => v.RegistrationNumber.ToUpper() == plate);
        if (vehicle == null)
        {
            vehicle = new Vehicle
            {
                OwnerUserId = operatorUserId,
                RegistrationNumber = plate,
                VehicleType = vehicleType,
                Make = "Walk-In",
                Model = vehicleType.ToString(),
                IsActive = true
            };
            _context.Vehicles.Add(vehicle);
            await _context.SaveChangesAsync();
        }

        var session = new ParkingSession
        {
            ReservationId = null,
            VehicleId = vehicle.VehicleId,
            SpaceId = chosenSpace.SpaceId,
            EntryTime = now,
            CheckedInByUserId = operatorUserId
        };

        _context.ParkingSessions.Add(session);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            operatorUserId,
            operatorUserName,
            "WalkInCheckIn",
            nameof(ParkingSession),
            session.SessionId.ToString(),
            $"Plate={plate}, Space={chosenSpace.SpaceCode}, FacilityId={facilityId}");

        if (_hub != null)
        {
            await _hub.Clients.All.SendAsync("ParkingActivity", new
            {
                Title = "Walk-In Vehicle Checked In",
                Message = $"Walk-in {plate} ({vehicleType}) assigned to bay {chosenSpace.SpaceCode}.",
                Type = "success"
            });
        }

        return session;
    }

    public async Task<(ParkingSession Session, Payment Payment, Invoice Invoice)> CheckOutAsync(
        int sessionId,
        string operatorUserId,
        string operatorUserName,
        PaymentMethod paymentMethod,
        string? discountCode = null,
        bool simulatePaymentFailure = false)
    {
        var useTransaction = _context.Database.IsRelational();
        await using var tx = useTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var session = await _context.ParkingSessions
                .Include(s => s.Reservation)
                .Include(s => s.Vehicle)
                .Include(s => s.Space)
                    .ThenInclude(sp => sp!.Zone)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null)
                throw new ParkingDomainException("Parking session not found.");

            if (session.SessionStatus == SessionStatus.Completed)
                throw new ParkingDomainException("This parking session has already been checked out.");

            var exitTime = DateTime.Now;
            if (exitTime <= session.EntryTime)
            {
                exitTime = session.EntryTime.AddMinutes(1);
            }

            var facilityId = session.Space?.Zone?.FacilityId
                ?? throw new ParkingDomainException("Space facility information is missing.");
            var vehicleType = session.Vehicle?.VehicleType ?? VehicleType.Car;
            var appliedDiscountCode = !string.IsNullOrWhiteSpace(discountCode)
                ? discountCode
                : session.Reservation?.DiscountCode;

            var billing = await _billingService.CalculateFeeAsync(
                facilityId, vehicleType, session.EntryTime, exitTime, appliedDiscountCode);

            // Check if customer already pre-paid online for this reservation
            List<Payment> existingPaid = new();
            if (session.ReservationId.HasValue)
            {
                existingPaid = await _context.Payments
                    .Include(p => p.Invoice)
                    .Where(p => p.ReservationId == session.ReservationId.Value && p.PaymentStatus == PaymentStatus.Paid)
                    .OrderByDescending(p => p.PaidAt)
                    .ToListAsync();
            }

            decimal alreadyPaidTotal = existingPaid.Sum(p => p.Amount);
            Payment payment;
            Invoice invoice;

            if (alreadyPaidTotal >= billing.TotalAmount && existingPaid.Count > 0 && existingPaid[0].Invoice != null)
            {
                // Fully pre-paid by customer — avoid double-charging!
                payment = existingPaid[0];
                if (payment.SessionId == null)
                {
                    payment.SessionId = session.SessionId;
                }
                invoice = payment.Invoice!;
            }
            else if (alreadyPaidTotal > 0)
            {
                // Customer pre-paid partially; charge only remaining overtime balance
                decimal remainingBalance = Math.Round(billing.TotalAmount - alreadyPaidTotal, 2, MidpointRounding.AwayFromZero);
                var balanceCalc = new SmartParking.Web.Services.Strategies.BillingCalculationResult(
                    billing.BillableHours,
                    remainingBalance,
                    0m,
                    0m,
                    remainingBalance,
                    $"Overtime balance after PKR {alreadyPaidTotal:N2} pre-payment");

                (payment, invoice) = await _billingService.ProcessSimulatedPaymentAsync(
                    session.ReservationId,
                    session.SessionId,
                    balanceCalc,
                    paymentMethod,
                    simulatePaymentFailure);
            }
            else
            {
                (payment, invoice) = await _billingService.ProcessSimulatedPaymentAsync(
                    session.ReservationId,
                    session.SessionId,
                    billing,
                    paymentMethod,
                    simulatePaymentFailure);
            }

            session.Complete(exitTime, operatorUserId);

            if (session.Reservation != null)
            {
                session.Reservation.TransitionTo(
                    ReservationStatus.Completed,
                    operatorUserName,
                    $"Checked out. Invoice {invoice.InvoiceNumber}, Total PKR {invoice.Total:N2}.");
            }

            await _context.SaveChangesAsync();

            if (session.Reservation != null)
            {
                await _notificationService.NotifyAsync(
                    session.Reservation.CustomerId,
                    "Check-Out & Invoice Ready",
                    $"Vehicle {session.Vehicle?.RegistrationNumber} checked out. Invoice {invoice.InvoiceNumber} total: PKR {invoice.Total:N2} ({paymentMethod}).");
            }

            await _auditService.LogAsync(
                operatorUserId,
                operatorUserName,
                "VehicleCheckOut",
                nameof(ParkingSession),
                session.SessionId.ToString(),
                $"Invoice={invoice.InvoiceNumber}, Total={invoice.Total:N2}, Method={paymentMethod}");

            if (tx != null) await tx.CommitAsync();

            if (_hub != null)
            {
                await _hub.Clients.All.SendAsync("ParkingActivity", new
                {
                    Title = "Vehicle Checked Out & Billed",
                    Message = $"{session.Vehicle?.RegistrationNumber} exited {session.Space?.SpaceCode} — Invoice {invoice.InvoiceNumber} (PKR {invoice.Total:N2}).",
                    Type = "primary"
                });
            }

            return (session, payment, invoice);
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }
    }
}
