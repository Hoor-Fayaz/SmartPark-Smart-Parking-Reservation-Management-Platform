using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

public class ParkingFacility
{
    [Key]
    public int FacilityId { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string City { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string OperatingHours { get; set; } = "24/7";

    [Range(0, 60)]
    public int TurnaroundMinutes { get; set; } = 0;

    [Range(-90, 90)]
    public double Latitude { get; set; } = 34.1986;

    [Range(-180, 180)]
    public double Longitude { get; set; } = 73.2435;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ICollection<ParkingZone> Zones { get; set; } = new List<ParkingZone>();
    public ICollection<PricingRule> PricingRules { get; set; } = new List<PricingRule>();
    public ICollection<GateEvent> GateEvents { get; set; } = new List<GateEvent>();
    public ICollection<FacilityReview> Reviews { get; set; } = new List<FacilityReview>();
    public ICollection<ParkingPass> Passes { get; set; } = new List<ParkingPass>();
}

public class ParkingZone
{
    [Key]
    public int ZoneId { get; set; }

    public int FacilityId { get; set; }

    [Required, StringLength(80)]
    public string ZoneName { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ParkingFacility? Facility { get; set; }
    public ICollection<ParkingSpace> Spaces { get; set; } = new List<ParkingSpace>();
}

public class ParkingSpace
{
    [Key]
    public int SpaceId { get; set; }

    public int ZoneId { get; set; }

    [Required, StringLength(20)]
    public string SpaceCode { get; set; } = string.Empty;

    public VehicleType VehicleType { get; set; } = VehicleType.Car;

    public SpaceStatus SpaceStatus { get; set; } = SpaceStatus.Active;

    public bool IsActive { get; set; } = true;

    public ParkingZone? Zone { get; set; }
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<ParkingSession> ParkingSessions { get; set; } = new List<ParkingSession>();
    public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; } = new List<MaintenanceRecord>();
}
