using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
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

    public BillingService(ApplicationDbContext context, IPricingStrategy pricingStrategy)
    {
        _context = context;
        _pricingStrategy = pricingStrategy;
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
}
