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
