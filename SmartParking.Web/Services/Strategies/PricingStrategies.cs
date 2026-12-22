using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Services.Strategies;

public sealed record BillingCalculationResult(
    int BillableHours,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    string BreakdownSummary);

public interface IPricingStrategy
{
    BillingCalculationResult Calculate(
        DateTime startTime,
        DateTime endTime,
        PricingRule rule,
        Discount? discount = null);
}

public class StandardHourlyPricingStrategy : IPricingStrategy
{
    public BillingCalculationResult Calculate(
        DateTime startTime,
        DateTime endTime,
        PricingRule rule,
        Discount? discount = null)
    {
        if (endTime <= startTime)
        {
            throw new ArgumentException("End time must be later than start time.");
        }

        var totalMinutes = (endTime - startTime).TotalMinutes;
        var totalHours = Math.Max(1, (int)Math.Ceiling(totalMinutes / 60.0));

        // Calculate per 24-hour day chunk with DailyCap applied per day
        int fullDays = totalHours / 24;
        int remainingHours = totalHours % 24;

        decimal subtotal = 0m;

        if (fullDays > 0)
        {
            decimal uncappedFullDay = rule.FirstHourRate + (23 * rule.AdditionalHourRate);
            decimal cappedDay = rule.DailyCap > 0 ? Math.Min(uncappedFullDay, rule.DailyCap) : uncappedFullDay;
            subtotal += fullDays * cappedDay;
        }

        if (remainingHours > 0)
        {
            decimal partialDay = fullDays == 0
                ? rule.FirstHourRate + Math.Max(0, remainingHours - 1) * rule.AdditionalHourRate
                : remainingHours * rule.AdditionalHourRate;

            if (rule.DailyCap > 0)
            {
                partialDay = Math.Min(partialDay, rule.DailyCap);
            }
            subtotal += partialDay;
        }

        subtotal = Math.Round(subtotal, 2, MidpointRounding.AwayFromZero);

        decimal discountAmount = 0m;
        if (discount != null && discount.IsActive &&
            startTime >= discount.ValidFrom && startTime <= discount.ValidTo)
        {
            discountAmount = discount.DiscountType == DiscountType.Percentage
                ? subtotal * (discount.DiscountValue / 100m)
                : discount.DiscountValue;

            discountAmount = Math.Min(subtotal, Math.Round(discountAmount, 2, MidpointRounding.AwayFromZero));
        }

        decimal taxableAmount = Math.Max(0m, subtotal - discountAmount);
        decimal taxAmount = Math.Round(taxableAmount * (rule.TaxPercentage / 100m), 2, MidpointRounding.AwayFromZero);
        decimal total = Math.Round(taxableAmount + taxAmount, 2, MidpointRounding.AwayFromZero);

        var summary = $"{totalHours} hr(s) | First hr: {rule.FirstHourRate:N2}, Addl: {rule.AdditionalHourRate:N2}, Cap/day: {rule.DailyCap:N2}";
        return new BillingCalculationResult(totalHours, subtotal, discountAmount, taxAmount, total, summary);
    }
}

/// <summary>
/// Dynamic Peak-Hour / Surge Pricing Strategy (Polymorphism over IPricingStrategy).
/// Applies a configurable surge multiplier (default 1.25x) during evening peak hours (17:00-21:00) or weekends.
/// </summary>
public class PeakHourPricingStrategy : IPricingStrategy
{
    private readonly StandardHourlyPricingStrategy _baseStrategy = new();
    private readonly decimal _surgeMultiplier;

    public PeakHourPricingStrategy(decimal surgeMultiplier = 1.25m)
    {
        _surgeMultiplier = surgeMultiplier;
    }

    public static bool IsPeakTime(DateTime startTime)
    {
        bool isWeekend = startTime.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        bool isEveningRush = startTime.Hour >= 17 && startTime.Hour < 21;
        return isWeekend || isEveningRush;
    }

    public BillingCalculationResult Calculate(
        DateTime startTime,
        DateTime endTime,
        PricingRule rule,
        Discount? discount = null)
    {
        if (!IsPeakTime(startTime))
        {
            return _baseStrategy.Calculate(startTime, endTime, rule, discount);
        }

        // Apply surge multiplier to hourly rates & daily cap transparently
        var surgedRule = new PricingRule
        {
            PricingRuleId = rule.PricingRuleId,
            FacilityId = rule.FacilityId,
            VehicleType = rule.VehicleType,
            FirstHourRate = Math.Round(rule.FirstHourRate * _surgeMultiplier, 2, MidpointRounding.AwayFromZero),
            AdditionalHourRate = Math.Round(rule.AdditionalHourRate * _surgeMultiplier, 2, MidpointRounding.AwayFromZero),
            DailyCap = Math.Round(rule.DailyCap * _surgeMultiplier, 2, MidpointRounding.AwayFromZero),
            TaxPercentage = rule.TaxPercentage,
            EffectiveFrom = rule.EffectiveFrom,
            EffectiveTo = rule.EffectiveTo,
            IsActive = rule.IsActive
        };

        var result = _baseStrategy.Calculate(startTime, endTime, surgedRule, discount);
        return result with { BreakdownSummary = $"{result.BreakdownSummary} | Peak Surge ({_surgeMultiplier:0.##}x)" };
    }
}
