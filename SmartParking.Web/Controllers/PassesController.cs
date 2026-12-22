using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

public class PassesViewModel
{
    public List<ParkingPass> MyPasses { get; set; } = new();
    public List<ParkingFacility> Facilities { get; set; } = new();
}

[Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
public class PassesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;

    public PassesController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        INotificationService notificationService,
        IAuditService auditService)
    {
        _context = context;
        _userManager = userManager;
        _notificationService = notificationService;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var passes = await _context.ParkingPasses
            .AsNoTracking()
            .Include(p => p.Facility)
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .ToListAsync();

        return View(new PassesViewModel { MyPasses = passes, Facilities = facilities });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purchase(int facilityId, string planName, VehicleType vehicleType, PaymentMethod method)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var facility = await _context.ParkingFacilities.FindAsync(facilityId);
        if (facility == null || !facility.IsActive)
        {
            TempData["Error"] = "Selected facility not found.";
            return RedirectToAction(nameof(Index));
        }

        decimal price = planName switch
        {
            "Student Monthly Pass" => 2500m,
            "EV Unlimited Pass" => 4800m,
            _ => 4000m
        };

        var now = DateTime.Today;
        var passCode = $"PASS-{DateTime.Now:yyyyMM}-{Random.Shared.Next(10000, 99999)}";

        var pass = new ParkingPass
        {
            UserId = user.Id,
            FacilityId = facilityId,
            PlanName = planName,
            VehicleType = vehicleType,
            PricePaid = price,
            ValidFrom = now,
            ValidTo = now.AddDays(30),
            PassCode = passCode,
            IsActive = true
        };

        _context.ParkingPasses.Add(pass);
        await _context.SaveChangesAsync();

        await _notificationService.NotifyAsync(
            user.Id,
            "Monthly Pass Activated",
            $"Your {planName} ({passCode}) for {facility.Name} ({vehicleType}) is active until {pass.ValidTo:MMM dd, yyyy}.");

        await _auditService.LogAsync(
            user.Id,
            user.Email,
            "PurchaseParkingPass",
            nameof(ParkingPass),
            pass.PassId.ToString(),
            $"Plan={planName}, Facility={facility.Name}, Price={price:N2}, Method={method}");

        TempData["Success"] = $"{planName} ({passCode}) activated for {facility.Name}! Your bookings there for {vehicleType} are now covered.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var pass = await _context.ParkingPasses.FirstOrDefaultAsync(p => p.PassId == id && p.UserId == userId);
        if (pass == null) return NotFound();

        pass.IsActive = false;
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Pass {pass.PassCode} has been cancelled.";
        return RedirectToAction(nameof(Index));
    }
}
