using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

public class Reservation
{
    [Key]
    public int ReservationId { get; set; }

    [Required, StringLength(32)]
    public string BookingReference { get; set; } = string.Empty;

    [Required]
    public string CustomerId { get; set; } = string.Empty;

    public int VehicleId { get; set; }

    public int SpaceId { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public ReservationStatus Status { get; private set; } = ReservationStatus.Pending;

    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedAmount { get; set; }

    [StringLength(40)]
    public string? DiscountCode { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Timestamp]
    public byte[]? RowVersion { get; set; }

    public ApplicationUser? Customer { get; set; }
    public Vehicle? Vehicle { get; set; }
    public ParkingSpace? Space { get; set; }
    public ICollection<ReservationStatusHistory> StatusHistory { get; set; } = new List<ReservationStatusHistory>();
    public ParkingSession? ParkingSession { get; set; }
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    /// <summary>
    /// Encapsulated state transition enforcing valid lifecycle rules (State Pattern).
    /// </summary>
    public ReservationStatusHistory TransitionTo(ReservationStatus newStatus, string changedBy, string? notes = null)
    {
        if (!CanTransitionTo(Status, newStatus))
        {
            throw new InvalidOperationException(
                $"Invalid reservation status transition from {Status} to {newStatus}.");
        }

        var oldStatus = Status;
        Status = newStatus;

        var history = new ReservationStatusHistory
        {
            ReservationId = ReservationId,
            OldStatus = oldStatus,
            NewStatus = newStatus,
            ChangedBy = changedBy,
            ChangedAt = DateTime.Now,
            Notes = notes
        };

        StatusHistory.Add(history);
        return history;
    }

    public static bool CanTransitionTo(ReservationStatus current, ReservationStatus next)
    {
        return (current, next) switch
        {
            (ReservationStatus.Pending, ReservationStatus.Confirmed) => true,
            (ReservationStatus.Pending, ReservationStatus.Cancelled) => true,
            (ReservationStatus.Pending, ReservationStatus.Expired) => true,
            (ReservationStatus.Confirmed, ReservationStatus.CheckedIn) => true,
            (ReservationStatus.Confirmed, ReservationStatus.Cancelled) => true,
            (ReservationStatus.Confirmed, ReservationStatus.Expired) => true,
            (ReservationStatus.CheckedIn, ReservationStatus.Completed) => true,
            _ => false
        };
    }

    /// <summary>
    /// Sets initial status for seeding/creation without skipping validation.
    /// </summary>
    public void InitializeStatus(ReservationStatus initialStatus)
    {
        Status = initialStatus;
    }
}

public class ReservationStatusHistory
{
    [Key]
    public int HistoryId { get; set; }

    public int ReservationId { get; set; }

    public ReservationStatus OldStatus { get; set; }

    public ReservationStatus NewStatus { get; set; }

    [Required, StringLength(120)]
    public string ChangedBy { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.Now;

    [StringLength(250)]
    public string? Notes { get; set; }

    public Reservation? Reservation { get; set; }
}

public class ParkingSession
{
    [Key]
    public int SessionId { get; set; }

    public int? ReservationId { get; set; }

    public int VehicleId { get; set; }

    public int SpaceId { get; set; }

    public DateTime EntryTime { get; set; }

    public DateTime? ExitTime { get; set; }

    public SessionStatus SessionStatus { get; private set; } = SessionStatus.Active;

    [StringLength(450)]
    public string? CheckedInByUserId { get; set; }

    [StringLength(450)]
    public string? CheckedOutByUserId { get; set; }

    public Reservation? Reservation { get; set; }
    public Vehicle? Vehicle { get; set; }
    public ParkingSpace? Space { get; set; }
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public void Complete(DateTime exitTime, string operatorUserId)
    {
        if (SessionStatus == SessionStatus.Completed)
            throw new InvalidOperationException("Parking session is already completed.");
        if (exitTime < EntryTime)
            throw new ArgumentException("Exit time cannot be earlier than entry time.");

        ExitTime = exitTime;
        CheckedOutByUserId = operatorUserId;
        SessionStatus = SessionStatus.Completed;
    }
}
