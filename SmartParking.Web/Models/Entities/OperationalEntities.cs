using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

public class Notification
{
    [Key]
    public int NotificationId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsRead { get; set; } = false;

    public ApplicationUser? User { get; set; }
}

public class MaintenanceRecord
{
    [Key]
    public int MaintenanceId { get; set; }

    public int SpaceId { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    [Required, StringLength(250)]
    public string Reason { get; set; } = string.Empty;

    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Scheduled;

    [StringLength(450)]
    public string? CreatedByUserId { get; set; }

    public ParkingSpace? Space { get; set; }
}

public class AuditLog
{
    [Key]
    public int AuditId { get; set; }

    public string? UserId { get; set; }

    [StringLength(120)]
    public string? UserName { get; set; }

    [Required, StringLength(80)]
    public string Action { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string EntityName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string EntityId { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; } = DateTime.Now;

    [StringLength(1000)]
    public string? Details { get; set; }

    public ApplicationUser? User { get; set; }
}
