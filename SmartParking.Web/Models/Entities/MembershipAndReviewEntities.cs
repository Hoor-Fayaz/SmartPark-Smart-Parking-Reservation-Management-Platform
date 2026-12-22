using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

/// <summary>
/// Monthly / Student Parking Pass subscription covering parking at a specific facility.
/// </summary>
public class ParkingPass
{
    [Key]
    public int PassId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public int FacilityId { get; set; }

    [Required, StringLength(80)]
    public string PlanName { get; set; } = "Monthly Commuter Pass";

    public VehicleType VehicleType { get; set; } = VehicleType.Car;

    [Column(TypeName = "decimal(18,2)")]
    public decimal PricePaid { get; set; }

    public DateTime ValidFrom { get; set; } = DateTime.Today;

    public DateTime ValidTo { get; set; } = DateTime.Today.AddDays(30);

    [Required, StringLength(40)]
    public string PassCode { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ApplicationUser? User { get; set; }
    public ParkingFacility? Facility { get; set; }
}

/// <summary>
/// Customer rating (1-5 stars) and review for a parking facility after a completed visit.
/// </summary>
public class FacilityReview
{
    [Key]
    public int ReviewId { get; set; }

    public int FacilityId { get; set; }

    [Required]
    public string CustomerId { get; set; } = string.Empty;

    public int? ReservationId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; } = 5;

    [StringLength(400)]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ParkingFacility? Facility { get; set; }
    public ApplicationUser? Customer { get; set; }
    public Reservation? Reservation { get; set; }
}

/// <summary>
/// Customer-bookmarked favorite parking facilities for 1-click rebooking.
/// </summary>
public class FavoriteFacility
{
    [Key]
    public int FavoriteId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public int FacilityId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ApplicationUser? User { get; set; }
    public ParkingFacility? Facility { get; set; }
}

/// <summary>
/// Waitlist entry when a facility has no available bays for a requested slot.
/// Automatically notified when a matching reservation is cancelled.
/// </summary>
public class WaitlistEntry
{
    [Key]
    public int WaitlistId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public int FacilityId { get; set; }

    public VehicleType VehicleType { get; set; } = VehicleType.Car;

    public DateTime DesiredStart { get; set; }

    public DateTime DesiredEnd { get; set; }

    public bool IsNotified { get; set; } = false;

    public DateTime? NotifiedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ApplicationUser? User { get; set; }
    public ParkingFacility? Facility { get; set; }
}
