using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Models.ViewModels;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
public class VehiclesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _auditService;

    public VehiclesController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAuditService auditService)
    {
        _context = context;
        _userManager = userManager;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicles = await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.OwnerUserId == userId && v.IsActive)
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync();

        return View(vehicles);
    }

    [HttpGet]
    public IActionResult Create() => View(new VehicleViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VehicleViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var plate = vm.RegistrationNumber.Trim().ToUpperInvariant();
        if (await _context.Vehicles.AnyAsync(v => v.RegistrationNumber.ToUpper() == plate))
        {
            ModelState.AddModelError(nameof(vm.RegistrationNumber), "A vehicle with this registration number is already registered.");
            return View(vm);
        }

        var vehicle = new Vehicle
        {
            OwnerUserId = user.Id,
            RegistrationNumber = plate,
            VehicleType = vm.VehicleType,
            Make = vm.Make.Trim(),
            Model = vm.Model.Trim(),
            Color = vm.Color?.Trim(),
            IsActive = true
        };

        _context.Vehicles.Add(vehicle);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(user.Id, user.Email, "AddVehicle", nameof(Vehicle), vehicle.VehicleId.ToString(), $"Plate={plate}, Type={vehicle.VehicleType}");
        TempData["Success"] = $"Vehicle {plate} registered successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicle = await _context.Vehicles.FirstOrDefaultAsync(v => v.VehicleId == id && v.OwnerUserId == userId);
        if (vehicle == null) return NotFound();

        return View(new VehicleViewModel
        {
            VehicleId = vehicle.VehicleId,
            RegistrationNumber = vehicle.RegistrationNumber,
            VehicleType = vehicle.VehicleType,
            Make = vehicle.Make,
            Model = vehicle.Model,
            Color = vehicle.Color,
            IsActive = vehicle.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(VehicleViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var vehicle = await _context.Vehicles.FirstOrDefaultAsync(v => v.VehicleId == vm.VehicleId && v.OwnerUserId == user.Id);
        if (vehicle == null) return NotFound();

        var plate = vm.RegistrationNumber.Trim().ToUpperInvariant();
        if (await _context.Vehicles.AnyAsync(v => v.VehicleId != vehicle.VehicleId && v.RegistrationNumber.ToUpper() == plate))
        {
            ModelState.AddModelError(nameof(vm.RegistrationNumber), "Another vehicle already uses this registration number.");
            return View(vm);
        }

        vehicle.RegistrationNumber = plate;
        vehicle.VehicleType = vm.VehicleType;
        vehicle.Make = vm.Make.Trim();
        vehicle.Model = vm.Model.Trim();
        vehicle.Color = vm.Color?.Trim();

        await _context.SaveChangesAsync();
        await _auditService.LogAsync(user.Id, user.Email, "UpdateVehicle", nameof(Vehicle), vehicle.VehicleId.ToString(), $"Plate={plate}");

        TempData["Success"] = $"Vehicle {plate} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var vehicle = await _context.Vehicles.FirstOrDefaultAsync(v => v.VehicleId == id && v.OwnerUserId == user.Id);
        if (vehicle == null) return NotFound();

        vehicle.IsActive = false;
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(user.Id, user.Email, "DeactivateVehicle", nameof(Vehicle), vehicle.VehicleId.ToString(), $"Plate={vehicle.RegistrationNumber}");
        TempData["Success"] = $"Vehicle {vehicle.RegistrationNumber} removed from your active vehicles.";
        return RedirectToAction(nameof(Index));
    }
}
