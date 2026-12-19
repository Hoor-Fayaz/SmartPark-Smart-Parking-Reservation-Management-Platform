using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

/// <summary>
/// Preserves AI-based ANPR/OCR plate detection results from video frames or images (Section 7.4.2).
/// </summary>
public class VehicleDetectionEvent
{
    [Key]
    public int DetectionId { get; set; }

    [Required, StringLength(40)]
    public string CameraId { get; set; } = "CAM-ENTRY-01";

    public DateTime CapturedAt { get; set; } = DateTime.Now;

    [StringLength(260)]
    public string? ImageReference { get; set; }

    [Required, StringLength(40)]
    public string DetectedPlateText { get; set; } = string.Empty;

    [Range(0.0, 1.0)]
    public double ConfidenceScore { get; set; }

    public PlateMatchStatus MatchStatus { get; set; } = PlateMatchStatus.Unmatched;

    public int? VehicleId { get; set; }

    public int? ReservationId { get; set; }

    [StringLength(120)]
    public string? ReviewedBy { get; set; }

    public DateTime? ReviewedAt { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public Vehicle? Vehicle { get; set; }
    public Reservation? Reservation { get; set; }
}

/// <summary>
/// Records simulated/authorized gate commands and manual operator overrides (Section 7.4.2).
/// </summary>
public class GateEvent
{
    [Key]
    public int GateEventId { get; set; }

    public int FacilityId { get; set; }

    [Required, StringLength(40)]
    public string GateId { get; set; } = "GATE-ENTRY-01";

    public int? VehicleId { get; set; }

    public int? ReservationId { get; set; }

    public GateCommand Command { get; set; } = GateCommand.Open;

    public GateEventResult Result { get; set; } = GateEventResult.Requested;

    public DateTime EventTime { get; set; } = DateTime.Now;

    [StringLength(120)]
    public string? TriggeredBy { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    public ParkingFacility? Facility { get; set; }
    public Vehicle? Vehicle { get; set; }
    public Reservation? Reservation { get; set; }
}
