using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

public class PricingRule
{
    [Key]
    public int PricingRuleId { get; set; }

    public int FacilityId { get; set; }

    public VehicleType VehicleType { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 100000)]
    public decimal FirstHourRate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 100000)]
    public decimal AdditionalHourRate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 500000)]
    public decimal DailyCap { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    [Range(0, 50)]
    public decimal TaxPercentage { get; set; } = 0m;

    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;

    public ParkingFacility? Facility { get; set; }
}

public class Payment
{
    [Key]
    public int PaymentId { get; set; }

    public int? ReservationId { get; set; }

    public int? SessionId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    public PaymentMethod Method { get; set; }

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;

    public DateTime PaidAt { get; set; } = DateTime.Now;

    [Required, StringLength(64)]
    public string Reference { get; set; } = string.Empty;

    public Reservation? Reservation { get; set; }
    public ParkingSession? Session { get; set; }
    public Invoice? Invoice { get; set; }
}

public class Invoice
{
    [Key]
    public int InvoiceId { get; set; }

    public int PaymentId { get; set; }

    [Required, StringLength(40)]
    public string InvoiceNumber { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Subtotal { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Discount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Tax { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Total { get; set; }

    public DateTime IssuedAt { get; set; } = DateTime.Now;

    public Payment? Payment { get; set; }
}

public class Discount
{
    [Key]
    public int DiscountId { get; set; }

    [Required, StringLength(40)]
    public string Code { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Description { get; set; }

    public DiscountType DiscountType { get; set; } = DiscountType.Percentage;

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 100000)]
    public decimal DiscountValue { get; set; }

    public DateTime ValidFrom { get; set; }

    public DateTime ValidTo { get; set; }

    public bool IsActive { get; set; } = true;
}
