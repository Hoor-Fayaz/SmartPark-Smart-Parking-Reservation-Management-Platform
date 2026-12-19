using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Tests;

public class PricingStrategyTests
{
    private readonly StandardHourlyPricingStrategy _strategy = new();

    private static PricingRule CreateCarRule() => new()
    {
        FacilityId = 1,
        VehicleType = VehicleType.Car,
        FirstHourRate = 100m,
        AdditionalHourRate = 60m,
        DailyCap = 500m,
        TaxPercentage = 5m,
        EffectiveFrom = new DateTime(2026, 1, 1),
        IsActive = true
    };

    [Fact]
    public void Calculate_SingleHour_ChargesFirstHourPlusTax()
    {
        var start = new DateTime(2026, 12, 19, 10, 0, 0);
        var end = start.AddMinutes(45); // Ceil to 1 hour

        var result = _strategy.Calculate(start, end, CreateCarRule());

        Assert.Equal(1, result.BillableHours);
        Assert.Equal(100m, result.Subtotal);
        Assert.Equal(0m, result.DiscountAmount);
        Assert.Equal(5m, result.TaxAmount);
        Assert.Equal(105m, result.TotalAmount);
    }

    [Fact]
    public void Calculate_ThreeHours_AppliesFirstAndAdditionalRates()
    {
        var start = new DateTime(2026, 12, 19, 10, 0, 0);
        var end = start.AddHours(3); // 100 + 2*60 = 220

        var result = _strategy.Calculate(start, end, CreateCarRule());

        Assert.Equal(3, result.BillableHours);
        Assert.Equal(220m, result.Subtotal);
        Assert.Equal(11m, result.TaxAmount);
        Assert.Equal(231m, result.TotalAmount);
    }

    [Fact]
    public void Calculate_LongDurationWithinDay_EnforcesDailyCap()
    {
        var start = new DateTime(2026, 12, 19, 8, 0, 0);
        var end = start.AddHours(12); // Uncapped: 100 + 11*60 = 760 -> Capped at 500

        var result = _strategy.Calculate(start, end, CreateCarRule());

        Assert.Equal(12, result.BillableHours);
        Assert.Equal(500m, result.Subtotal);
        Assert.Equal(25m, result.TaxAmount);
        Assert.Equal(525m, result.TotalAmount);
    }

    [Fact]
    public void Calculate_WithPercentageDiscount_AppliesDiscountBeforeTax()
    {
        var start = new DateTime(2026, 12, 19, 10, 0, 0);
        var end = start.AddHours(2); // Subtotal = 160
        var discount = new Discount
        {
            Code = "STUDENT15",
            DiscountType = DiscountType.Percentage,
            DiscountValue = 15m,
            ValidFrom = start.AddDays(-1),
            ValidTo = start.AddDays(1),
            IsActive = true
        };

        var result = _strategy.Calculate(start, end, CreateCarRule(), discount);

        Assert.Equal(160m, result.Subtotal);
        Assert.Equal(24m, result.DiscountAmount); // 15% of 160
        Assert.Equal(6.80m, result.TaxAmount);     // 5% of 136
        Assert.Equal(142.80m, result.TotalAmount);
    }

    [Fact]
    public void Calculate_InvalidInterval_ThrowsArgumentException()
    {
        var t = new DateTime(2026, 12, 19, 10, 0, 0);
        Assert.Throws<ArgumentException>(() => _strategy.Calculate(t, t, CreateCarRule()));
    }
}
