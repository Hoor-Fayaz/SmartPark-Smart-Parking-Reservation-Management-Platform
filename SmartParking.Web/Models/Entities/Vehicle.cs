using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.Entities;

public class Vehicle
{
    [Key]
    public int VehicleId { get; set; }

    [Required]
    public string OwnerUserId { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string RegistrationNumber { get; set; } = string.Empty;

    public VehicleType VehicleType { get; set; } = VehicleType.Car;

    [Required, StringLength(60)]
    public string Make { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string Model { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Color { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ApplicationUser? Owner { get; set; }
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<ParkingSession> ParkingSessions { get; set; } = new List<ParkingSession>();
}
