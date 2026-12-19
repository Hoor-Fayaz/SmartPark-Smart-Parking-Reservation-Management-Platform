using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Manager},{AppRoles.SuperAdmin}")]
public class FacilitiesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _auditService;

    public FacilitiesController(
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
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones)
                .ThenInclude(z => z.Spaces)
            .Include(f => f.PricingRules)
            .OrderBy(f => f.Name)
            .ToListAsync();

        return View(facilities);
    }

    public async Task<IActionResult> Details(int id)
    {
        var facility = await _context.ParkingFacilities
            .Include(f => f.Zones)
                .ThenInclude(z => z.Spaces)
                    .ThenInclude(s => s.MaintenanceRecords)
            .Include(f => f.PricingRules)
            .FirstOrDefaultAsync(f => f.FacilityId == id);

        if (facility == null) return NotFound();
        return View(facility);
    }

    [HttpGet]
    public IActionResult Create() => View(new ParkingFacility { OperatingHours = "24/7", IsActive = true });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ParkingFacility model)
    {
        if (!ModelState.IsValid) return View(model);

        _context.ParkingFacilities.Add(model);
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "CreateFacility", nameof(ParkingFacility), model.FacilityId.ToString(), $"Name={model.Name}");
        TempData["Success"] = $"Facility '{model.Name}' created.";
        return RedirectToAction(nameof(Details), new { id = model.FacilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddZone(int facilityId, string zoneName, string? description)
    {
        if (string.IsNullOrWhiteSpace(zoneName))
        {
            TempData["Error"] = "Zone name is required.";
            return RedirectToAction(nameof(Details), new { id = facilityId });
        }

        var zone = new ParkingZone
        {
            FacilityId = facilityId,
            ZoneName = zoneName.Trim(),
            Description = description?.Trim(),
            IsActive = true
        };

        _context.ParkingZones.Add(zone);
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "CreateZone", nameof(ParkingZone), zone.ZoneId.ToString(), $"Zone={zone.ZoneName}, FacilityId={facilityId}");
        TempData["Success"] = $"Zone '{zone.ZoneName}' added.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSpace(int facilityId, int zoneId, string spaceCode, VehicleType vehicleType)
    {
        if (string.IsNullOrWhiteSpace(spaceCode))
        {
            TempData["Error"] = "Space code is required.";
            return RedirectToAction(nameof(Details), new { id = facilityId });
        }

        var code = spaceCode.Trim().ToUpperInvariant();
        if (await _context.ParkingSpaces.AnyAsync(s => s.ZoneId == zoneId && s.SpaceCode.ToUpper() == code))
        {
            TempData["Error"] = $"Space code '{code}' already exists in this zone.";
            return RedirectToAction(nameof(Details), new { id = facilityId });
        }

        var space = new ParkingSpace
        {
            ZoneId = zoneId,
            SpaceCode = code,
            VehicleType = vehicleType,
            SpaceStatus = SpaceStatus.Active,
            IsActive = true
        };

        _context.ParkingSpaces.Add(space);
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "CreateSpace", nameof(ParkingSpace), space.SpaceId.ToString(), $"Code={code}, Type={vehicleType}");
        TempData["Success"] = $"Parking space '{code}' created.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSpaceStatus(int facilityId, int spaceId, SpaceStatus status)
    {
        var space = await _context.ParkingSpaces.FindAsync(spaceId);
        if (space == null) return NotFound();

        space.SpaceStatus = status;
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "UpdateSpaceStatus", nameof(ParkingSpace), space.SpaceId.ToString(), $"Code={space.SpaceCode}, Status={status}");
        TempData["Success"] = $"Space '{space.SpaceCode}' status set to {status}.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ScheduleMaintenance(int facilityId, int spaceId, DateTime startTime, DateTime endTime, string reason)
    {
        if (endTime <= startTime || string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Please provide a valid maintenance time range and reason.";
            return RedirectToAction(nameof(Details), new { id = facilityId });
        }

        var user = await _userManager.GetUserAsync(User);
        var record = new MaintenanceRecord
        {
            SpaceId = spaceId,
            StartTime = startTime,
            EndTime = endTime,
            Reason = reason.Trim(),
            Status = MaintenanceStatus.Scheduled,
            CreatedByUserId = user?.Id
        };

        _context.MaintenanceRecords.Add(record);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(user?.Id, user?.Email, "ScheduleMaintenance", nameof(MaintenanceRecord), record.MaintenanceId.ToString(), $"SpaceId={spaceId}, Reason={record.Reason}");
        TempData["Success"] = "Maintenance window scheduled.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMaintenanceStatus(int facilityId, int maintenanceId, MaintenanceStatus status)
    {
        var record = await _context.MaintenanceRecords.FindAsync(maintenanceId);
        if (record == null) return NotFound();

        record.Status = status;
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "UpdateMaintenanceStatus", nameof(MaintenanceRecord), record.MaintenanceId.ToString(), $"Status={status}");
        TempData["Success"] = $"Maintenance record #{maintenanceId} marked as {status}.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPricingRule(
        int facilityId,
        VehicleType vehicleType,
        decimal firstHourRate,
        decimal additionalHourRate,
        decimal dailyCap,
        decimal taxPercentage,
        DateTime effectiveFrom,
        DateTime? effectiveTo)
    {
        var rule = new PricingRule
        {
            FacilityId = facilityId,
            VehicleType = vehicleType,
            FirstHourRate = firstHourRate,
            AdditionalHourRate = additionalHourRate,
            DailyCap = dailyCap,
            TaxPercentage = taxPercentage,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = true
        };

        _context.PricingRules.Add(rule);
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "CreatePricingRule", nameof(PricingRule), rule.PricingRuleId.ToString(), $"FacilityId={facilityId}, Type={vehicleType}, FirstHr={firstHourRate}");
        TempData["Success"] = $"Pricing rule for {vehicleType} saved.";
        return RedirectToAction(nameof(Details), new { id = facilityId });
    }

    public async Task<IActionResult> Discounts()
    {
        var discounts = await _context.Discounts.AsNoTracking().OrderByDescending(d => d.ValidTo).ToListAsync();
        return View(discounts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDiscount(Discount model)
    {
        if (string.IsNullOrWhiteSpace(model.Code) || model.ValidTo <= model.ValidFrom)
        {
            TempData["Error"] = "Please provide a valid discount code and validity period.";
            return RedirectToAction(nameof(Discounts));
        }

        model.Code = model.Code.Trim().ToUpperInvariant();
        if (await _context.Discounts.AnyAsync(d => d.Code.ToUpper() == model.Code))
        {
            TempData["Error"] = $"Discount code '{model.Code}' already exists.";
            return RedirectToAction(nameof(Discounts));
        }

        model.IsActive = true;
        _context.Discounts.Add(model);
        await _context.SaveChangesAsync();

        var user = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(user?.Id, user?.Email, "CreateDiscount", nameof(Discount), model.DiscountId.ToString(), $"Code={model.Code}, Value={model.DiscountValue}");
        TempData["Success"] = $"Discount code '{model.Code}' created.";
        return RedirectToAction(nameof(Discounts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDiscount(int id)
    {
        var discount = await _context.Discounts.FindAsync(id);
        if (discount == null) return NotFound();

        discount.IsActive = !discount.IsActive;
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Discount '{discount.Code}' {(discount.IsActive ? "activated" : "deactivated")}.";
        return RedirectToAction(nameof(Discounts));
    }
}
