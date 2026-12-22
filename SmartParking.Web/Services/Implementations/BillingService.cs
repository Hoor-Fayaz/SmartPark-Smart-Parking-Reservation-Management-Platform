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

public class BillingService : IBillingService
{
    private readonly ApplicationDbContext _context;
    private readonly IPricingStrategy _pricingStrategy;
    private readonly INotificationService? _notificationService;
    private readonly IAuditService? _auditService;
    private readonly IHubContext<ParkingHub>? _hub;

    public BillingService(
        ApplicationDbContext context,
        IPricingStrategy pricingStrategy,
        INotificationService? notificationService = null,
        IAuditService? auditService = null,
        IHubContext<ParkingHub>? hub = null)
    {
        _context = context;
        _pricingStrategy = pricingStrategy;
        _notificationService = notificationService;
        _auditService = auditService;
        _hub = hub;
    }

    public async Task<PricingRule> GetActivePricingRuleAsync(int facilityId, VehicleType vehicleType, DateTime atTime)
    {
        var rule = await _context.PricingRules
            .AsNoTracking()
            .Where(r =>
                r.FacilityId == facilityId &&
                r.VehicleType == vehicleType &&
                r.IsActive &&
                r.EffectiveFrom <= atTime &&
                (r.EffectiveTo == null || r.EffectiveTo >= atTime))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync();

        if (rule == null)
        {
            // Fallback to most recent active rule for this facility + vehicle type
            rule = await _context.PricingRules
                .AsNoTracking()
                .Where(r => r.FacilityId == facilityId && r.VehicleType == vehicleType && r.IsActive)
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefaultAsync();
        }

        if (rule == null)
        {
            throw new PricingRuleNotFoundException(
                $"No active pricing rule configured for facility #{facilityId} and vehicle type '{vehicleType}'.");
        }

        return rule;
    }

    public async Task<Discount?> ValidateDiscountCodeAsync(string? code, DateTime atTime)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        var normalized = code.Trim().ToUpperInvariant();
        return await _context.Discounts
            .AsNoTracking()
            .FirstOrDefaultAsync(d =>
                d.Code.ToUpper() == normalized &&
                d.IsActive &&
                d.ValidFrom <= atTime &&
                d.ValidTo >= atTime);
    }

    public async Task<BillingCalculationResult> CalculateFeeAsync(
        int facilityId,
        VehicleType vehicleType,
        DateTime startTime,
        DateTime endTime,
        string? discountCode = null)
    {
        if (endTime <= startTime)
        {
            throw new InvalidTimeRangeException("End time must be later than start time for billing.");
        }

        var rule = await GetActivePricingRuleAsync(facilityId, vehicleType, startTime);
        var discount = await ValidateDiscountCodeAsync(discountCode, startTime);
        return _pricingStrategy.Calculate(startTime, endTime, rule, discount);
    }

    public async Task<(Payment Payment, Invoice Invoice)> ProcessSimulatedPaymentAsync(
        int? reservationId,
        int? sessionId,
        BillingCalculationResult calculation,
        PaymentMethod method,
        bool simulateFailure = false)
    {
        var reference = $"PAY-{DateTime.Now:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";

        var payment = new Payment
        {
            ReservationId = reservationId,
            SessionId = sessionId,
            Amount = calculation.TotalAmount,
            Method = method,
            PaymentStatus = simulateFailure ? PaymentStatus.Failed : PaymentStatus.Paid,
            PaidAt = DateTime.Now,
            Reference = reference
        };

        _context.Payments.Add(payment);
        await _context.SaveChangesAsync();

        if (simulateFailure)
        {
            throw new PaymentSimulationException(
                $"Simulated payment failed for reference {reference}. Please retry with another payment method.");
        }

        var invoice = new Invoice
        {
            PaymentId = payment.PaymentId,
            InvoiceNumber = $"INV-{DateTime.Now:yyyyMMdd}-{payment.PaymentId:D5}",
            Subtotal = calculation.Subtotal,
            Discount = calculation.DiscountAmount,
            Tax = calculation.TaxAmount,
            Total = calculation.TotalAmount,
            IssuedAt = DateTime.Now
        };

        _context.Invoices.Add(invoice);
        await _context.SaveChangesAsync();

        return (payment, invoice);
    }

    public async Task<(Payment Payment, Invoice Invoice)> PayReservationByCustomerAsync(
        int reservationId,
        string customerId,
        string customerName,
        PaymentMethod method,
        string? paymentAccountInfo = null,
        bool simulateFailure = false)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Vehicle)
            .Include(r => r.Space).ThenInclude(s => s!.Zone)
            .Include(r => r.Payments)
            .FirstOrDefaultAsync(r => r.ReservationId == reservationId)
            ?? throw new ParkingDomainException("Reservation not found.");

        if (reservation.CustomerId != customerId)
            throw new UnauthorizedAccessException("You can only pay for your own reservations.");

        if (reservation.Status != ReservationStatus.Confirmed && reservation.Status != ReservationStatus.CheckedIn)
            throw new ParkingDomainException($"Cannot pay for a reservation in '{reservation.Status}' status.");

        var alreadyPaid = reservation.Payments
            .Where(p => p.PaymentStatus == PaymentStatus.Paid)
            .Sum(p => p.Amount);

        if (alreadyPaid >= reservation.EstimatedAmount && alreadyPaid > 0)
            throw new ParkingDomainException("This reservation has already been paid.");

        var facilityId = reservation.Space?.Zone?.FacilityId
            ?? throw new ParkingDomainException("Facility information missing for this reservation.");
        var vehicleType = reservation.Vehicle?.VehicleType ?? VehicleType.Car;

        var calculation = await CalculateFeeAsync(
            facilityId, vehicleType, reservation.StartTime, reservation.EndTime, reservation.DiscountCode);

        var useTransaction = _context.Database.IsRelational();
        await using var tx = useTransaction ? await _context.Database.BeginTransactionAsync() : null;

        try
        {
            var (payment, invoice) = await ProcessSimulatedPaymentAsync(
                reservation.ReservationId,
                sessionId: null,
                calculation,
                method,
                simulateFailure);

            if (_notificationService != null)
            {
                await _notificationService.NotifyAsync(
                    customerId,
                    "Online Payment Successful",
                    $"Payment of PKR {invoice.Total:N2} via {method} received for booking {reservation.BookingReference}. Invoice {invoice.InvoiceNumber} is ready.");
            }

            if (_auditService != null)
            {
                var masked = string.IsNullOrWhiteSpace(paymentAccountInfo) ? "" : $", Account={paymentAccountInfo.Trim()}";
                await _auditService.LogAsync(
                    customerId,
                    customerName,
                    "CustomerOnlinePayment",
                    nameof(Payment),
                    payment.PaymentId.ToString(),
                    $"Booking={reservation.BookingReference}, Method={method}, Amount={invoice.Total:N2}{masked}");
            }

            if (tx != null) await tx.CommitAsync();

            if (_hub != null)
            {
                await _hub.Clients.All.SendAsync("ParkingActivity", new
                {
                    Title = "Customer Paid Online",
                    Message = $"{customerName} paid PKR {invoice.Total:N2} ({method}) for booking {reservation.BookingReference}.",
                    Type = "success"
                });
            }

            return (payment, invoice);
        }
        catch
        {
            if (tx != null) await tx.RollbackAsync();
            throw;
        }
    }
}
