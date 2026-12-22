using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Models.ViewModels;

public class ReservationSearchViewModel
{
    [Display(Name = "Parking Facility")]
    public int FacilityId { get; set; }

    [Display(Name = "Vehicle")]
    public int VehicleId { get; set; }

    [Required]
    [Display(Name = "Start Date & Time")]
    public DateTime StartTime { get; set; } = DateTime.Now.AddHours(1).Date.AddHours(DateTime.Now.Hour + 1);

    [Required]
    [Display(Name = "End Date & Time")]
    public DateTime EndTime { get; set; } = DateTime.Now.AddHours(3).Date.AddHours(DateTime.Now.Hour + 3);

    [Display(Name = "Allocation Mode")]
    public AllocationMode AllocationMode { get; set; } = AllocationMode.Automatic;

    [Display(Name = "Preferred Space (Manual Mode)")]
    public int? PreferredSpaceId { get; set; }

    [Display(Name = "Discount Code (Optional)")]
    [StringLength(40)]
    public string? DiscountCode { get; set; }

    // Search results
    public bool HasSearched { get; set; }
    public List<ParkingFacility> Facilities { get; set; } = new();
    public List<Vehicle> UserVehicles { get; set; } = new();
    public List<ParkingSpace> AvailableSpaces { get; set; } = new();
    public decimal? EstimatedTotal { get; set; }
    public string? PricingBreakdown { get; set; }
}

public class OperatorDashboardViewModel
{
    public string? SearchQuery { get; set; }
    public List<Reservation> VerifiedReservations { get; set; } = new();
    public List<Reservation> TodayConfirmedReservations { get; set; } = new();
    public List<ParkingSession> ActiveSessions { get; set; } = new();
    public List<ParkingSession> RecentCompletedSessions { get; set; } = new();
}

public class CheckOutViewModel
{
    public int SessionId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string VehiclePlate { get; set; } = string.Empty;
    public VehicleType VehicleType { get; set; }
    public string SpaceCode { get; set; } = string.Empty;
    public string FacilityName { get; set; } = string.Empty;
    public DateTime EntryTime { get; set; }
    public DateTime ProposedExitTime { get; set; } = DateTime.Now;

    public int BillableHours { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AlreadyPaidAmount { get; set; }
    public decimal BalanceDue { get; set; }
    public string BreakdownSummary { get; set; } = string.Empty;

    [Display(Name = "Payment Method")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Card;

    [Display(Name = "Discount Code")]
    public string? DiscountCode { get; set; }

    [Display(Name = "Simulate Payment Failure (Demo)")]
    public bool SimulateFailure { get; set; }
}

public class CustomerDashboardViewModel
{
    public string CustomerName { get; set; } = string.Empty;
    public int VehicleCount { get; set; }
    public int ActiveReservationsCount { get; set; }
    public int CompletedBookingsCount { get; set; }
    public int UnreadNotificationsCount { get; set; }
    public List<Reservation> UpcomingReservations { get; set; } = new();
    public List<Invoice> RecentInvoices { get; set; } = new();
    public List<Notification> Notifications { get; set; } = new();
}

public class ManagerDashboardViewModel
{
    public ManagerReportSummary Summary { get; set; } = null!;
    public List<ParkingFacility> Facilities { get; set; } = new();
    public List<MaintenanceRecord> ActiveMaintenance { get; set; } = new();
}

public class AdminUserViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateUserByAdminViewModel
{
    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = AppRoles.Operator;
}
