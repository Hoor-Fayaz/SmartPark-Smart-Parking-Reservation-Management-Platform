using System.ComponentModel.DataAnnotations;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Models.ViewModels;

public class RegisterViewModel
{
    [Required, StringLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    [Compare("Password", ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class VehicleViewModel
{
    public int VehicleId { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Registration / Plate Number")]
    public string RegistrationNumber { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Vehicle Type")]
    public VehicleType VehicleType { get; set; } = VehicleType.Car;

    [Required, StringLength(60)]
    public string Make { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string Model { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Color { get; set; }

    public bool IsActive { get; set; } = true;
}
