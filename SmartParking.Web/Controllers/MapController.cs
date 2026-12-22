using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Controllers;

public class MapController : Controller
{
    private readonly ApplicationDbContext _context;

    public MapController(ApplicationDbContext context)
    {
        _context = context;
    }

    public IActionResult Index() => View();

    [HttpGet("/api/map/facilities")]
    public async Task<IActionResult> GetFacilitiesData(string? search = null, VehicleType? vehicleType = null)
    {
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones)
                .ThenInclude(z => z.Spaces)
            .Include(f => f.PricingRules)
            .Include(f => f.Reviews)
            .Where(f => f.IsActive)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            facilities = facilities.Where(f =>
                f.Name.ToLowerInvariant().Contains(q) ||
                f.Address.ToLowerInvariant().Contains(q) ||
                f.City.ToLowerInvariant().Contains(q)).ToList();
        }

        var now = DateTime.Now;
        var activeOccupiedSpaceIds = (await _context.ParkingSessions
            .AsNoTracking()
            .Where(s => s.SessionStatus == SessionStatus.Active)
            .Select(s => s.SpaceId)
            .ToListAsync()).ToHashSet();

        var currentlyReservedSpaceIds = (await _context.Reservations
            .AsNoTracking()
            .Where(r =>
                (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn) &&
                r.StartTime <= now.AddMinutes(30) &&
                r.EndTime > now)
            .Select(r => r.SpaceId)
            .ToListAsync()).ToHashSet();

        var payload = facilities.Select(f =>
        {
            var allSpaces = f.Zones.Where(z => z.IsActive)
                .SelectMany(z => z.Spaces)
                .Where(s => s.IsActive && s.SpaceStatus == SpaceStatus.Active)
                .ToList();

            var filteredSpaces = vehicleType.HasValue
                ? allSpaces.Where(s => s.VehicleType == vehicleType.Value).ToList()
                : allSpaces;

            int occupiedCount = filteredSpaces.Count(s => activeOccupiedSpaceIds.Contains(s.SpaceId) || currentlyReservedSpaceIds.Contains(s.SpaceId));
            int availableCount = Math.Max(0, filteredSpaces.Count - occupiedCount);

            var rule = vehicleType.HasValue
                ? f.PricingRules.FirstOrDefault(r => r.IsActive && r.VehicleType == vehicleType.Value)
                : f.PricingRules.Where(r => r.IsActive).OrderBy(r => r.FirstHourRate).FirstOrDefault();

            var supportedTypes = allSpaces.Select(s => s.VehicleType.ToString()).Distinct().OrderBy(t => t).ToList();

            return new
            {
                facilityId = f.FacilityId,
                name = f.Name,
                address = f.Address,
                city = f.City,
                operatingHours = f.OperatingHours,
                latitude = f.Latitude,
                longitude = f.Longitude,
                totalSpaces = filteredSpaces.Count,
                occupiedSpaces = occupiedCount,
                availableSpaces = availableCount,
                startingRate = rule?.FirstHourRate ?? 0m,
                dailyCap = rule?.DailyCap ?? 0m,
                supportedTypes,
                zonesCount = f.Zones.Count(z => z.IsActive),
                avgRating = f.Reviews.Any() ? Math.Round(f.Reviews.Average(r => r.Rating), 1) : 0.0,
                reviewCount = f.Reviews.Count
            };
        }).ToList();

        return Json(payload);
    }
}
